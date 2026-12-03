using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Gameplay;
using Game.Gameplay.Rollback;
using Game.Spells;
using UnityEngine;

namespace Game.Style
{
    /// <summary>
    /// Очки стиля = благосклонность ГМ-бога. Он смотрит на отыгрыш наследника героя и за эффектные трюки
    /// поднимает кубик вдохновения: d4 → d6 → d8 → d10 → d12, на максимуме — ещё и преимущество.
    /// Кубик прибавляется к спасброску и тратится на нём (как Inspiration в D&D).
    ///
    /// Слушает события игры через EventBus — сам ничего не вызывает. Против фарма: повтор одного и того же
    /// действия стоит всё меньше; действия подряд складываются в комбо; в движении стиль стекает медленнее,
    /// стоя на месте — быстрее; урон по игроку роняет ранг.
    /// </summary>
    [RequireComponent(typeof(Movement))]
    public sealed class StyleMeter : RollbackParticipant, IInspirationSource
    {
        [Serializable]
        public struct ActionValue
        {
            public StyleAction Action;
            public string Label;
            [Min(0f)] public float Points;

            public ActionValue(StyleAction action, string label, float points)
            {
                Action = action;
                Label = label;
                Points = points;
            }
        }

        [Header("Ранги")]
        [SerializeField, Min(1f), Tooltip("Очков на один ранг.")]
        private float _pointsPerRank = 100f;
        [SerializeField, Tooltip("Кубик вдохновения по рангам (0 — нет). Длина = число рангов.")]
        private int[] _rankDice = { 0, 4, 6, 8, 10, 12, 12 };
        [SerializeField, Tooltip("Реплика ГМ-бога на каждом ранге.")]
        private string[] _rankLines = { "Скучно…", "Неплохо.", "Занятно!", "Эпично!", "Легендарно!", "Достойно героя!", "ВДОХНОВЕНИЕ!" };
        [SerializeField, Tooltip("Преимущество на спасброске (2d20, лучший) только на последнем ранге.")]
        private bool _advantageOnMaxRank = true;

        [Header("Очки за действия")]
        [SerializeField] private ActionValue[] _values =
        {
            new(StyleAction.Kill, "УБИЙСТВО", 25f),
            new(StyleAction.AirKill, "УБИЙСТВО В ВОЗДУХЕ", 40f),
            new(StyleAction.MultiKill, "МУЛЬТИКИЛЛ", 30f),
            new(StyleAction.Ricochet, "РИКОШЕТ", 12f),
            new(StyleAction.BoostedRicochet, "УСИЛЕННЫЙ РИКОШЕТ", 25f),
            new(StyleAction.ChainJump, "ЦЕПЬ", 8f),
            new(StyleAction.TeleportFinisher, "МОЛНИЕНОСНО", 35f),
            new(StyleAction.StoneImpact, "КАМНЕПАД", 20f),
            new(StyleAction.RocketJump, "РОКЕТДЖАМП", 15f),
            new(StyleAction.AirCrystal, "КРИСТАЛЛ В ПОЛЁТЕ", 15f),
            new(StyleAction.WallRun, "ПО СТЕНЕ", 6f),
            new(StyleAction.WallToWall, "СО СТЕНЫ НА СТЕНУ", 14f),
            new(StyleAction.HighSpeed, "НА СКОРОСТИ", 10f),
        };
        [SerializeField, Min(0f), Tooltip("Очков в секунду, пока бежим по стене (без ленты и комбо).")]
        private float _wallRunPerSecond = 4f;
        [Header("Скорость")]
        [SerializeField, Min(0f), Tooltip("С этой горизонтальной скорости ГМ-бог начинает ценить темп. Обычный бег ~7.")]
        private float _speedThreshold = 16f;
        [SerializeField, Min(0f), Tooltip("На этой скорости очки за темп максимальные (x2 от начальных).")]
        private float _speedFull = 26f;
        [SerializeField, Min(0f), Tooltip("Очков в секунду на пороговой скорости (без ленты и комбо).")]
        private float _speedPerSecond = 4f;
        [SerializeField, Min(0.1f), Tooltip("Каждые столько секунд без сброса скорости — «НА СКОРОСТИ» в ленту (с комбо).")]
        private float _speedSustainTime = 3f;

        [SerializeField, Min(0f), Tooltip("Удар камнем засчитывается с этой высоты падения (или если задел врагов).")]
        private float _stoneMinHeight = 3f;
        [SerializeField, Min(0f), Tooltip("Окно мультикилла, сек.")]
        private float _multiKillWindow = 1.5f;

        [Header("Против фарма")]
        [SerializeField, Range(0f, 1f), Tooltip("Каждый повтор одного действия подряд стоит во столько раз меньше.")]
        private float _repeatMultiplier = 0.6f;
        [SerializeField, Min(0.1f), Tooltip("За сколько секунд «забывается» один повтор.")]
        private float _repeatRecovery = 2f;

        [Header("Комбо")]
        [SerializeField, Min(0.1f), Tooltip("Действия с паузой меньше этой — одно комбо.")]
        private float _comboWindow = 2.5f;
        [SerializeField, Min(0f), Tooltip("Прибавка к множителю за каждое действие в комбо.")]
        private float _comboStep = 0.1f;
        [SerializeField, Min(0f), Tooltip("Максимальная прибавка от комбо (1 = x2).")]
        private float _comboMaxBonus = 1f;

        [Header("Стекание")]
        [SerializeField, Min(0f), Tooltip("Сек после действия без стекания.")]
        private float _decayDelay = 1.5f;
        [SerializeField, Min(0f), Tooltip("Очков в секунду на нулевом ранге.")]
        private float _decayBase = 3f;
        [SerializeField, Min(0f), Tooltip("Плюс очков в секунду за каждый ранг.")]
        private float _decayPerRank = 5f;
        [SerializeField, Min(0f), Tooltip("Множитель стекания в воздухе и на стене.")]
        private float _decayInMotion = 0.35f;
        [SerializeField, Min(0f), Tooltip("Множитель стекания, если стоим на месте.")]
        private float _decayStanding = 1.75f;

        [Header("Потери")]
        [SerializeField, Min(0), Tooltip("Сколько рангов теряем от урона (смертельный удар не считается — там спасбросок).")]
        private int _ranksLostOnHit = 1;
        [SerializeField, Min(0), Tooltip("Сколько рангов уходит на спасбросок. Много = вдохновение тратится целиком.")]
        private int _ranksLostOnSpend = 99;

        [Header("Временный HUD")]
        [SerializeField] private bool _debugHud = true;

        public float Points { get; private set; }
        public int Rank { get; private set; }
        public int MaxRank => Mathf.Max(0, _rankDice.Length - 1);
        public int Combo { get; private set; }
        /// <summary>0..1 — заполнение текущего ранга.</summary>
        public float RankProgress => Rank >= MaxRank ? 1f : Mathf.Repeat(Points, _pointsPerRank) / _pointsPerRank;

        public int InspirationDie => _rankDice.Length > 0 ? _rankDice[Mathf.Clamp(Rank, 0, _rankDice.Length - 1)] : 0;
        public bool Advantage => _advantageOnMaxRank && Rank >= MaxRank && MaxRank > 0;

        /// <summary>Оценка ГМ-бога для текущего ранга («Эпично!»).</summary>
        public string CurrentLine => _rankLines.Length > 0 ? _rankLines[Mathf.Clamp(Rank, 0, _rankLines.Length - 1)] : string.Empty;

        /// <summary>Действие засчитано (то же, что идёт в EventBus).</summary>
        public event Action<StyleActionEvent> ActionScored;
        public event Action<StyleRankChangedEvent> RankChanged;

        private readonly Dictionary<StyleAction, ActionValue> _table = new();
        private readonly Dictionary<StyleAction, float> _repeats = new();
        private Movement _movement;
        private HealthComponent _health;
        private float _lastActionTime = float.NegativeInfinity;
        private float _lastKillTime = float.NegativeInfinity;
        private int _killStreak;
        private MovementState _previousState;
        private float _speedTimer;
        private bool _wallChain;

        private void Awake()
        {
            _movement = GetComponent<Movement>();
            _health = GetComponent<HealthComponent>();
            foreach (ActionValue value in _values) _table[value.Action] = value;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<KillEvent>(OnKill);
            EventBus.Subscribe<RicochetEvent>(OnRicochet);
            EventBus.Subscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Subscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Subscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Subscribe<ExplosionEvent>(OnExplosion);
            EventBus.Subscribe<ManaCrystalEvent>(OnCrystal);
            if (_health) _health.Hit += OnPlayerHit;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<KillEvent>(OnKill);
            EventBus.Unsubscribe<RicochetEvent>(OnRicochet);
            EventBus.Unsubscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Unsubscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Unsubscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Unsubscribe<ExplosionEvent>(OnExplosion);
            EventBus.Unsubscribe<ManaCrystalEvent>(OnCrystal);
            if (_health) _health.Hit -= OnPlayerHit;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            TrackMovement(dt);
            TrackSpeed(dt);
            RecoverRepeats(dt);

            if (Time.time - _lastActionTime > _comboWindow) Combo = 0;
            if (Time.time - _lastActionTime > _decayDelay) Decay(dt);
        }

        // ── Источники ───────────────────────────────────────────────────────────

        private bool IsMine(GameObject attacker) => attacker && attacker.transform.IsChildOf(transform);

        private bool Airborne => _movement.IsInAir || _movement.State == MovementState.WallRun;

        private void OnKill(KillEvent e)
        {
            if (!IsMine(e.Hit.Attacker)) return;

            Score(Airborne ? StyleAction.AirKill : StyleAction.Kill);

            _killStreak = Time.time - _lastKillTime <= _multiKillWindow ? _killStreak + 1 : 1;
            _lastKillTime = Time.time;
            if (_killStreak >= 2)
                Score(StyleAction.MultiKill, _killStreak switch { 2 => "ДВОЙНОЕ", 3 => "ТРОЙНОЕ", _ => "МУЛЬТИКИЛЛ x" + _killStreak }, _killStreak - 1);
        }

        private void OnRicochet(RicochetEvent e) => Score(e.Boost > 1f ? StyleAction.BoostedRicochet : StyleAction.Ricochet);

        private void OnChainJump(ChainJumpEvent e)
        {
            if (e.HasTarget) Score(StyleAction.ChainJump, null, 1f, " x" + e.JumpIndex);
        }

        private void OnTeleport(LightningTeleportEvent e)
        {
            if (e.Killed) Score(StyleAction.TeleportFinisher);
        }

        private void OnStoneImpact(StoneImpactEvent e)
        {
            if (e.FallHeight < _stoneMinHeight && e.TargetsHit == 0) return;
            float scale = Mathf.Clamp(e.FallHeight / 6f, 0.5f, 2f) + e.TargetsHit * 0.5f;
            Score(StyleAction.StoneImpact, null, scale);
        }

        private void OnExplosion(ExplosionEvent e)
        {
            if (e.OwnerLaunched) Score(StyleAction.RocketJump);
        }

        private void OnCrystal(ManaCrystalEvent e)
        {
            if (e.InAir) Score(StyleAction.AirCrystal);
        }

        private void OnPlayerHit(HitInfo hit)
        {
            // Смертельный удар не наказываем: дальше спасбросок, и ему нужен ещё целый кубик.
            if (hit.IsLethal || _ranksLostOnHit <= 0) return;
            SetPoints(Points - _ranksLostOnHit * _pointsPerRank);
            Combo = 0;
        }

        /// <summary>Бег по стене: очки за вход (со стены на стену — больше) и понемногу, пока бежим.</summary>
        private void TrackMovement(float dt)
        {
            MovementState state = _movement.State;
            bool wallRun = state == MovementState.WallRun;

            if (wallRun && _previousState != MovementState.WallRun)
            {
                Score(_wallChain ? StyleAction.WallToWall : StyleAction.WallRun);
                _wallChain = true;
            }

            if (state is MovementState.Idle or MovementState.Walking or MovementState.Sliding && !_movement.IsInAir)
                _wallChain = false;

            if (wallRun && _wallRunPerSecond > 0f)
                SetPoints(Points + _wallRunPerSecond * dt);

            _previousState = state;
        }

        /// <summary>Держишь высокую скорость — очки капают, а каждые _speedSustainTime сек — запись в ленту.</summary>
        private void TrackSpeed(float dt)
        {
            float speed = _movement.HorizontalSpeed;
            if (_speedThreshold <= 0f || speed < _speedThreshold)
            {
                _speedTimer = 0f;
                return;
            }

            float t = Mathf.InverseLerp(_speedThreshold, Mathf.Max(_speedThreshold + 0.1f, _speedFull), speed);
            SetPoints(Points + _speedPerSecond * (1f + t) * dt);

            _speedTimer += dt;
            if (_speedTimer < _speedSustainTime) return;
            _speedTimer = 0f;
            Score(StyleAction.HighSpeed);
        }

        private bool Fast => _speedThreshold > 0f && _movement.HorizontalSpeed >= _speedThreshold;

        // ── Подсчёт ─────────────────────────────────────────────────────────────

        /// <summary>Засчитывает действие: база × усталость от повторов × комбо.</summary>
        public void Score(StyleAction action, string labelOverride = null, float scale = 1f, string suffix = null)
        {
            if (!_table.TryGetValue(action, out ActionValue value) || value.Points <= 0f || scale <= 0f) return;

            _repeats.TryGetValue(action, out float repeats);
            float fatigue = Mathf.Pow(_repeatMultiplier, repeats);
            _repeats[action] = repeats + 1f;

            Combo = Time.time - _lastActionTime <= _comboWindow ? Combo + 1 : 1;
            _lastActionTime = Time.time;
            float comboMultiplier = 1f + Mathf.Min((Combo - 1) * _comboStep, _comboMaxBonus);

            float points = value.Points * scale * fatigue * comboMultiplier;
            SetPoints(Points + points);

            string label = (labelOverride ?? value.Label) + suffix;
            var evt = new StyleActionEvent(action, label, points, Combo);
            ActionScored?.Invoke(evt);
            EventBus.Raise(evt);
            PushFeed(label, points);
        }

        private void RecoverRepeats(float dt)
        {
            if (_repeats.Count == 0) return;
            float recovered = dt / _repeatRecovery;
            foreach (StyleAction key in new List<StyleAction>(_repeats.Keys))
            {
                float value = _repeats[key] - recovered;
                if (value <= 0f) _repeats.Remove(key);
                else _repeats[key] = value;
            }
        }

        private void Decay(float dt)
        {
            if (Points <= 0f) return;

            float rate = _decayBase + _decayPerRank * Rank;
            if (Airborne || Fast) rate *= _decayInMotion;
            else if (_movement.HorizontalSpeed < 1f) rate *= _decayStanding;
            SetPoints(Points - rate * dt);
        }

        private void SetPoints(float points)
        {
            float max = (MaxRank + 1) * _pointsPerRank - 0.01f;
            Points = Mathf.Clamp(points, 0f, max);

            int rank = Mathf.Min(MaxRank, Mathf.FloorToInt(Points / _pointsPerRank));
            if (rank == Rank) return;

            int previous = Rank;
            Rank = rank;
            string line = _rankLines.Length > 0 ? _rankLines[Mathf.Clamp(rank, 0, _rankLines.Length - 1)] : string.Empty;
            var evt = new StyleRankChangedEvent(rank, previous, InspirationDie, Advantage, line);
            RankChanged?.Invoke(evt);
            EventBus.Raise(evt);
            _gmLineUntil = Time.unscaledTime + 2f;
        }

        // ── Вдохновение (спасбросок) ────────────────────────────────────────────

        public void SpendInspiration()
        {
            SetPoints((Rank - _ranksLostOnSpend) * _pointsPerRank);
            Combo = 0;
            _repeats.Clear();
        }

        // ── Откат ───────────────────────────────────────────────────────────────

        public override void OnRespawn(DeathContext context)
        {
            Combo = 0;
            _killStreak = 0;
            _wallChain = false;
        }

        public override void OnRunRestart()
        {
            Combo = 0;
            _killStreak = 0;
            _wallChain = false;
            _repeats.Clear();
            SetPoints(0f);
        }

        // ── Временный HUD ───────────────────────────────────────────────────────

        private struct FeedLine
        {
            public string Text;
            public float Until;
        }

        private readonly List<FeedLine> _feed = new();
        private float _gmLineUntil;

        private void PushFeed(string label, float points)
        {
            if (!_debugHud) return;
            _feed.Insert(0, new FeedLine { Text = $"+{label}  {points:0}", Until = Time.unscaledTime + 2f });
            if (_feed.Count > 6) _feed.RemoveAt(_feed.Count - 1);
        }

        private void OnGUI()
        {
            if (!_debugHud) return;

            const float width = 260f, line = 22f;
            float x = Screen.width - width - 20f, y = 20f;

            int die = InspirationDie;
            string dieText = die > 0 ? "d" + die : "—";
            if (Advantage) dieText += " + преимущество";
            GUI.Label(new Rect(x, y, width, line), $"Вдохновение: {dieText}   (ранг {Rank}/{MaxRank})");
            y += line;

            GUI.Box(new Rect(x, y, width, 10f), GUIContent.none);
            GUI.Box(new Rect(x, y, width * RankProgress, 10f), GUIContent.none);
            y += 16f;

            if (Combo > 1)
            {
                GUI.Label(new Rect(x, y, width, line), $"Комбо x{Combo}");
                y += line;
            }

            // Текущая оценка ГМ-бога висит всегда; в момент смены ранга — крупнее.
            string current = CurrentLine;
            if (!string.IsNullOrEmpty(current))
            {
                bool fresh = Time.unscaledTime < _gmLineUntil;
                GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = fresh ? 22 : 16, fontStyle = FontStyle.Bold };
                float height = fresh ? 30f : line;
                GUI.Label(new Rect(x, y, width, height), $"ГМ: «{current}»", style);
                y += height;
            }

            for (int i = _feed.Count - 1; i >= 0; i--)
                if (Time.unscaledTime > _feed[i].Until) _feed.RemoveAt(i);
            foreach (FeedLine feed in _feed)
            {
                GUI.Label(new Rect(x, y, width, line), feed.Text);
                y += line;
            }
        }
    }
}
