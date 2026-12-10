// The dev console exists only in the editor and in Development Build
// (Build Settings > Development Build). It is not compiled into a release build at all.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Game.Core;
using Game.Gameplay.Rollback;
using Game.Level;
using Game.Spells;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Dev
{
    /// <summary>
    /// Dev console. Open/close: ` (the Ё key) or F1.
    /// Any cheat marks the run in DevCheats, and that run is not submitted to the leaderboard.
    /// </summary>
    public sealed class DevConsole : MonoBehaviour
    {
        private const int MaxLines = 300;
        private const float NoclipBaseSpeed = 12f;

        private static DevConsole _instance;

        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _history = new List<string>();
        private readonly Dictionary<string, Command> _commands = new Dictionary<string, Command>();

        private bool _open;
        private string _input = string.Empty;
        private int _historyIndex;
        private Vector2 _scroll;
        private bool _focusInput;
        private bool _scrollToBottom;

        private CursorLockMode _savedLock;
        private bool _savedVisible;
        private Movement _lockedPlayer;

        // toggles
        private bool _noclip;
        private float _noclipSpeed = NoclipBaseSpeed;
        private bool _god;
        private bool _infiniteMana;
        private bool _noCooldowns;
        private bool _showFps;
        private bool _mirrorLog = true;
        private float _fps;

        private bool AnyToggleActive => _noclip || _god || _infiniteMana || _noCooldowns;

        private sealed class Command
        {
            public string Name;
            public string Usage;
            public string Help;
            public bool IsCheat;
            public Action<string[]> Run;
        }

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance)
                return;
            var go = new GameObject("[DevConsole]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<DevConsole>();
        }

        private void Awake()
        {
            RegisterCommands();
            Application.logMessageReceived += OnLog;
            Print("Dev console. Type 'help'. Cheats disable leaderboard submit for the current run.");
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            if (_instance == this)
                _instance = null;
        }

        // ------------------------------------------------------------------ commands

        private void RegisterCommands()
        {
            Add("help", "help [command]", "List commands", false, Help);
            Add("clear", "clear", "Clear the console", false, _ => _lines.Clear());
            Add("log", "log [on|off]", "Show Unity Debug.Log in the console", false,
                a => { _mirrorLog = Toggle(a, _mirrorLog); Print("log: " + OnOff(_mirrorLog)); });
            Add("fps", "fps", "Show FPS", false, _ => { _showFps = !_showFps; Print("fps: " + OnOff(_showFps)); });
            Add("pos", "pos", "Player position", false, _ => WithPlayer(p => Print(Vec(p.transform.position))));
            Add("cp", "cp", "List checkpoints", false, _ => ListCheckpoints());
            Add("status", "status", "Cheat and run status", false, _ => Status());
            Add("splits", "splits [factor]", "Checkpoint times of this run + a ready config line for Leaderboard.js", false, Splits);

            Add("noclip", "noclip [speed]", "Fly through walls. WASD, Space up, Ctrl down, Shift faster", true, Noclip);
            Add("god", "god [on|off]", "No damage", true, a => { _god = Toggle(a, _god); ApplyGod(); Print("god: " + OnOff(_god)); });
            Add("mana", "mana [on|off]", "Infinite mana", true,
                a => { _infiniteMana = Toggle(a, _infiniteMana); Print("infinite mana: " + OnOff(_infiniteMana)); });
            Add("nocd", "nocd [on|off]", "No spell cooldowns", true,
                a => { _noCooldowns = Toggle(a, _noCooldowns); Print("no cooldowns: " + OnOff(_noCooldowns)); });
            Add("spells", "spells all|none", "Unlock / lock all spells", true, Spells);
            Add("hp", "hp [value]", "Set health (no argument = full)", true, Health);
            Add("slowmo", "slowmo <0.05..1>", "Slow motion (1 = normal)", true, SlowMo);
            Add("tp", "tp <checkpoint> | tp <x> <y> <z>", "Teleport", true, Teleport);
            Add("finish", "finish", "Finish the level now (tests the finish screen)", true, Finish);
        }

        private void Add(string name, string usage, string help, bool cheat, Action<string[]> run)
        {
            _commands[name] = new Command { Name = name, Usage = usage, Help = help, IsCheat = cheat, Run = run };
        }

        private void Execute(string line)
        {
            line = line.Trim();
            if (line.Length == 0)
                return;
            _history.Remove(line);
            _history.Add(line);
            _historyIndex = _history.Count;
            Print("> " + line);

            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (!_commands.TryGetValue(parts[0].ToLowerInvariant(), out var cmd))
            {
                Print("Unknown command. 'help' lists commands.");
                return;
            }
            try
            {
                if (cmd.IsCheat)
                    DevCheats.Taint(cmd.Name);
                cmd.Run(parts.Skip(1).ToArray());
            }
            catch (Exception e)
            {
                Print($"<color=#ff6060>{cmd.Name}: {e.Message}</color>");
                Debug.LogException(e);
            }
        }

        private void Help(string[] a)
        {
            if (a.Length > 0 && _commands.TryGetValue(a[0].ToLowerInvariant(), out var c))
            {
                Print($"{c.Usage} — {c.Help}{(c.IsCheat ? "  [cheat]" : "")}");
                return;
            }
            foreach (var cmd in _commands.Values.OrderBy(x => x.IsCheat).ThenBy(x => x.Name))
                Print($"  {cmd.Usage,-34} {cmd.Help}{(cmd.IsCheat ? "  <color=#ffb040>[cheat]</color>" : "")}");
        }

        private void Status()
        {
            Print($"noclip {OnOff(_noclip)}, god {OnOff(_god)}, mana {OnOff(_infiniteMana)}, nocd {OnOff(_noCooldowns)}");
            Print(DevCheats.RunTainted
                ? $"<color=#ffb040>Run is marked ({DevCheats.Reason}) — leaderboard submit is off until restart</color>"
                : "Run is clean — the result will be submitted");
            Print("Version: " + Application.version);
        }

        // Prints the splits of the current pass and, after the finish, a ready line for LEVELS in
        // Services/CloudCode/Leaderboard.js: segment minimums = your segment times × factor (0.85 by default).
        private void Splits(string[] a)
        {
            var player = Player();
            var timer = player ? player.GetComponent<LevelTimer>() : null;
            if (!timer) { Print("No LevelTimer on the player"); return; }
            float factor = 0.85f;
            if (a.Length > 0 && (!TryFloat(a[0], out factor) || factor <= 0f || factor > 1f)) { Print("splits [factor 0..1]"); return; }

            float prevTime = timer.PassStart;
            int prevIndex = 0;
            var segments = new List<float>();
            Print($"  pass start  {timer.PassStart,8:0.00}s");
            foreach (var (index, time) in timer.Splits)
            {
                Print($"  cp {index,-3}      {time,8:0.00}s   segment {time - prevTime,6:0.00}s");
                AddSegment(segments, prevIndex, index, time - prevTime, factor);
                prevIndex = index;
                prevTime = time;
            }
            if (timer.FinishTime is float finish)
            {
                Print($"  finish      {finish,8:0.00}s   segment {finish - prevTime,6:0.00}s");
                AddSegment(segments, prevIndex, prevIndex + 1, finish - prevTime, factor);
                var config = LeaderboardConfig.Instance;
                string board = config ? config.KeyFor(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) : null;
                string list = string.Join(", ", segments.Select(x => x.ToString("0.0", CultureInfo.InvariantCulture)));
                float minTime = Mathf.Floor(finish * factor * 10f) / 10f;
                Print($"Line for LEVELS in Services/CloudCode/Leaderboard.js (×{factor:0.##}; pass through ALL checkpoints for it to be right):");
                Print($"<color=#9fe870>{board ?? "<board>"}: {{ ...DEFAULT_RULES, minTime: {minTime.ToString("0.0", CultureInfo.InvariantCulture)}, segments: [{list}] }},</color>");
                GUIUtility.systemCopyBuffer = $"{board ?? "<board>"}: {{ ...DEFAULT_RULES, minTime: {minTime.ToString("0.0", CultureInfo.InvariantCulture)}, segments: [{list}] }},";
                Print("(copied to the clipboard)");
            }
            else
            {
                Print("Finish the level, then 'splits' again: there will be a ready config line.");
            }

            // segments[k] = minimum from checkpoint k to the next one. Gaps in indices (skipped or
            // non-checkpoint siblings) get 0, so the sum over a skipped stretch stays the same.
            static void AddSegment(List<float> list, int from, int to, float duration, float f)
            {
                while (list.Count < to) list.Add(0f);
                list[from] = Mathf.Floor(duration * f * 10f) / 10f;
            }
        }

        private void Noclip(string[] a)
        {
            if (a.Length > 0 && TryFloat(a[0], out float speed))
            {
                _noclipSpeed = Mathf.Max(1f, speed);
                if (!_noclip)
                    SetNoclip(true);
            }
            else
            {
                SetNoclip(!_noclip);
            }
            Print($"noclip: {OnOff(_noclip)} (speed {_noclipSpeed:0.#})");
        }

        private void SetNoclip(bool on)
        {
            var player = Player();
            if (!player)
            {
                Print("No player in the scene");
                return;
            }
            _noclip = on;
            var cc = player.GetComponent<CharacterController>();
            if (on)
            {
                player.SetVelocity(Vector3.zero);
                player.enabled = false;
                if (cc) cc.enabled = false;
            }
            else
            {
                if (cc) cc.enabled = true;
                player.enabled = true;
                // Teleport resets the movement state (velocity, wall run, jumps) at the current point.
                player.Teleport(player.transform.position, player.transform.rotation);
            }
        }

        private void Spells(string[] a)
        {
            var spells = FindAnyObjectByType<SpellSystem>();
            if (!spells) { Print("No SpellSystem in the scene"); return; }
            string mode = a.Length > 0 ? a[0].ToLowerInvariant() : "all";
            if (mode == "all") spells.UnlockAll();
            else if (mode == "none") spells.LockAll();
            else { Print("spells all|none"); return; }
            Print("spells: " + mode);
        }

        private void Health(string[] a)
        {
            var hp = PlayerHealth();
            if (!hp) { Print("No health on the player"); return; }
            float value = hp.maxHealth;
            if (a.Length > 0 && !TryFloat(a[0], out value)) { Print("hp [value]"); return; }
            hp.SetHealth(Mathf.Clamp(value, 1f, hp.maxHealth));
            Print($"hp: {hp.currentHealth:0.#}/{hp.maxHealth:0.#}");
        }

        private void SlowMo(string[] a)
        {
            if (a.Length == 0 || !TryFloat(a[0], out float s)) { Print("slowmo <0.05..1>"); return; }
            s = Mathf.Clamp(s, 0.05f, 1f);
            TimeManager.SetSlowMotion(s);
            Print($"slowmo: {s:0.##}");
        }

        private void Teleport(string[] a)
        {
            var player = Player();
            if (!player) { Print("No player in the scene"); return; }

            if (a.Length == 3 && TryFloat(a[0], out float x) && TryFloat(a[1], out float y) && TryFloat(a[2], out float z))
            {
                MoveTo(player, new Vector3(x, y, z), player.transform.rotation);
                return;
            }
            if (a.Length == 1 && int.TryParse(a[0], out int index))
            {
                var section = Sections().FirstOrDefault(s => s && s.Index == index);
                if (!section) { Print("No such checkpoint. 'cp' lists them."); return; }
                MoveTo(player, section.SpawnPosition, section.SpawnRotation);
                return;
            }
            Print("tp <checkpoint> | tp <x> <y> <z>");
        }

        private void MoveTo(Movement player, Vector3 position, Quaternion rotation)
        {
            if (_noclip)
                player.transform.SetPositionAndRotation(position, rotation);
            else
                player.Teleport(position, rotation);
            Print("tp → " + Vec(position));
        }

        private void ListCheckpoints()
        {
            var list = Sections().Where(s => s).ToList();
            if (list.Count == 0) { Print("No checkpoints"); return; }
            foreach (var s in list)
                Print($"  {s.Index,3}  {s.DisplayName}  {Vec(s.SpawnPosition)}");
        }

        private void Finish(string[] a)
        {
            var finish = FindAnyObjectByType<LevelFinish>();
            var player = Player();
            if (!finish || !player) { Print("No LevelFinish or player in the scene"); return; }
            if (_open) Close();
            finish.Finish(player);
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.backquoteKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame))
            {
                if (_open) Close(); else Open();
            }

            if (_showFps)
                _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.1f);

            // A cheat that stays on keeps marking the run, including one started after it was enabled.
            if (AnyToggleActive)
                DevCheats.Taint(_noclip ? "noclip" : _god ? "god" : _infiniteMana ? "mana" : "nocd");

            if (_god) ApplyGod();
            if (_infiniteMana || _noCooldowns)
            {
                var spells = FindSpells();
                if (spells)
                {
                    if (_infiniteMana && spells.Mana && spells.Mana.Slots < spells.Mana.MaxSlots)
                        spells.Mana.Refill();
                    if (_noCooldowns)
                        spells.ResetCooldowns();
                }
            }
            if (_noclip && !_open)
                FlyNoclip(kb);
        }

        private void FlyNoclip(Keyboard kb)
        {
            var player = Player();
            if (!player) { _noclip = false; return; }
            if (kb == null) return;
            var cam = Camera.main ? Camera.main.transform : player.transform;

            Vector3 dir = Vector3.zero;
            if (kb.wKey.isPressed) dir += cam.forward;
            if (kb.sKey.isPressed) dir -= cam.forward;
            if (kb.dKey.isPressed) dir += cam.right;
            if (kb.aKey.isPressed) dir -= cam.right;
            if (kb.spaceKey.isPressed) dir += Vector3.up;
            if (kb.leftCtrlKey.isPressed || kb.cKey.isPressed) dir -= Vector3.up;
            if (dir.sqrMagnitude < 1e-4f) return;

            float speed = _noclipSpeed * (kb.leftShiftKey.isPressed ? 3f : 1f);
            player.transform.position += dir.normalized * (speed * Time.unscaledDeltaTime);
        }

        private void ApplyGod()
        {
            var hp = PlayerHealth();
            if (!hp) return;
            hp.Invulnerable = _god;
            if (_god && hp.currentHealth < hp.maxHealth)
                hp.SetHealth(hp.maxHealth);
        }

        // ------------------------------------------------------------------ open / close

        private void Open()
        {
            _open = true;
            _focusInput = true;
            _scrollToBottom = true;
            _savedLock = Cursor.lockState;
            _savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Lock the player only if nobody else locked it (finish menu, pause).
            var player = Player();
            if (player && !player.Frozen)
            {
                PlayerLock.Lock(player);
                _lockedPlayer = player;
            }
        }

        private void Close()
        {
            _open = false;
            _input = string.Empty;
            Cursor.lockState = _savedLock;
            Cursor.visible = _savedVisible;
            if (_lockedPlayer)
                PlayerLock.Unlock(_lockedPlayer);
            _lockedPlayer = null;
        }

        // ------------------------------------------------------------------ GUI

        private void OnGUI()
        {
            if (_showFps)
                GUI.Label(new Rect(Screen.width - 110, 8, 100, 22), $"{_fps:0} fps");
            if (DevCheats.RunTainted)
                GUI.Label(new Rect(Screen.width - 260, 28, 250, 22), "<color=#ffb040>CHEATS — no leaderboard</color>",
                    new GUIStyle(GUI.skin.label) { richText = true, alignment = TextAnchor.UpperRight });

            if (!_open)
                return;

            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                // The open/close key must not end up in the input field.
                if (e.character == '`' || e.character == 'ё' || e.character == 'Ё' || e.character == '~')
                {
                    e.Use();
                    return;
                }
                switch (e.keyCode)
                {
                    case KeyCode.Return:
                    case KeyCode.KeypadEnter:
                        Execute(_input);
                        _input = string.Empty;
                        _scrollToBottom = true;
                        e.Use();
                        break;
                    case KeyCode.UpArrow:
                        if (_history.Count > 0)
                        {
                            _historyIndex = Mathf.Max(0, _historyIndex - 1);
                            _input = _history[_historyIndex];
                        }
                        e.Use();
                        break;
                    case KeyCode.DownArrow:
                        if (_history.Count > 0)
                        {
                            _historyIndex = Mathf.Min(_history.Count, _historyIndex + 1);
                            _input = _historyIndex < _history.Count ? _history[_historyIndex] : string.Empty;
                        }
                        e.Use();
                        break;
                    case KeyCode.Tab:
                        Complete();
                        e.Use();
                        break;
                    case KeyCode.Escape:
                        Close();
                        e.Use();
                        return;
                }
            }

            float h = Screen.height * 0.45f;
            // Two boxes on top of each other: the default skin is too transparent for text over the game.
            GUI.Box(new Rect(0, 0, Screen.width, h), GUIContent.none);
            GUI.Box(new Rect(0, 0, Screen.width, h), GUIContent.none);

            var lineStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true, fontSize = 14 };
            var area = new Rect(8, 6, Screen.width - 16, h - 40);
            GUILayout.BeginArea(area);
            if (_scrollToBottom && e.type == EventType.Repaint)
            {
                _scroll.y = float.MaxValue;
                _scrollToBottom = false;
            }
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var line in _lines)
                GUILayout.Label(line, lineStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            GUI.SetNextControlName("DevConsoleInput");
            _input = GUI.TextField(new Rect(8, h - 30, Screen.width - 16, 24), _input,
                new GUIStyle(GUI.skin.textField) { fontSize = 14 });
            if (_focusInput)
            {
                GUI.FocusControl("DevConsoleInput");
                _focusInput = false;
            }
        }

        private void Complete()
        {
            string prefix = _input.Trim().ToLowerInvariant();
            if (prefix.Length == 0 || prefix.Contains(" "))
                return;
            var matches = _commands.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(k => k).ToList();
            if (matches.Count == 1)
                _input = matches[0] + " ";
            else if (matches.Count > 1)
                Print(string.Join("  ", matches));
        }

        // ------------------------------------------------------------------ output

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (!_mirrorLog)
                return;
            switch (type)
            {
                case LogType.Error:
                case LogType.Exception:
                case LogType.Assert:
                    Print($"<color=#ff6060>{Escape(message)}</color>");
                    break;
                case LogType.Warning:
                    Print($"<color=#ffd060>{Escape(message)}</color>");
                    break;
                default:
                    Print("<color=#a0a0a0>" + Escape(message) + "</color>");
                    break;
            }
        }

        private void Print(string line)
        {
            _lines.Add(line);
            if (_lines.Count > MaxLines)
                _lines.RemoveRange(0, _lines.Count - MaxLines);
            _scrollToBottom = true;
        }

        // ------------------------------------------------------------------ helpers

        private static Movement Player() => PlayerLock.Find(null);

        private static SpellSystem FindSpells() => FindAnyObjectByType<SpellSystem>();

        private static HealthComponent PlayerHealth()
        {
            var spells = FindSpells();
            if (spells && spells.Health)
                return spells.Health;
            var player = Player();
            return player ? player.GetComponent<HealthComponent>() : null;
        }

        private static IEnumerable<SectionCheckpoint> Sections()
        {
            var rollback = FindAnyObjectByType<RollbackService>();
            return rollback && rollback.Sections != null ? rollback.Sections : Enumerable.Empty<SectionCheckpoint>();
        }

        private void WithPlayer(Action<Movement> action)
        {
            var p = Player();
            if (p) action(p); else Print("No player in the scene");
        }

        private static bool Toggle(string[] a, bool current)
        {
            if (a.Length == 0) return !current;
            switch (a[0].ToLowerInvariant())
            {
                case "on": case "1": case "true": return true;
                case "off": case "0": case "false": return false;
                default: return !current;
            }
        }

        private static bool TryFloat(string s, out float v) =>
            float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        private static string OnOff(bool v) => v ? "on" : "off";

        private static string Vec(Vector3 v) =>
            string.Format(CultureInfo.InvariantCulture, "{0:0.##} {1:0.##} {2:0.##}", v.x, v.y, v.z);

        private static string Escape(string s)
        {
            // Unity rich text has no escaping; break the tags with a zero-width space.
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                sb.Append(c);
                if (c == '<') sb.Append('​');
            }
            return sb.ToString();
        }
    }
}
#endif
