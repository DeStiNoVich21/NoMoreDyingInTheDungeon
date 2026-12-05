using System.Collections.Generic;
using System.IO;
using Game.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Game.Level
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class LevelFinishMenu : MonoBehaviour
    {
        #region Variables & Serialized Fields
        private const string HiddenClass = "hidden";
        private const string ShownClass = "finish--shown";
        private const float MillisecondsPerSecond = 1000f;
        private const string EndingSkipActionName = "Skip Ending";
        private const string EndingSkipBinding = "<Keyboard>/f";
        private const long EndingProgressIntervalMs = 16;

        [Header("Сцены")]
        [SerializeField, Tooltip("Следующий уровень. Пусто — следующая сцена по Build Settings.")]
        private string _nextScene;
        [SerializeField, Tooltip("Сцена главного меню для «Сохранить и выйти».")]
        private string _menuScene = "MainMenu";

        [Header("Поведение")]
        [SerializeField, Tooltip("Остановить время, пока открыто меню: враги и снаряды замирают.")]
        private bool _freezeWorld = true;
        [SerializeField, Min(0f), Tooltip("Задержка перед появлением меню, сек реального времени.")]
        private float _showDelay = 0.35f;
        [SerializeField, Min(0f), Tooltip("Пауза после появления меню до первого яйца, сек.")]
        private float _eggStartDelay = 0.5f;
        [SerializeField, Min(0.05f), Tooltip("Интервал между заполнением слотов яиц, сек.")]
        private float _eggInterval = 0.35f;
        [SerializeField, Min(1f), Tooltip("Длительность финальной иллюстрации после выхода из результатов.")]
        private float _endingDuration = 8f;
        [SerializeField, Min(0.1f), Tooltip("Сколько секунд удерживать F, чтобы пропустить концовку.")]
        private float _endingSkipHoldDuration = 1.2f;

        private UIDocument _document;
        private VisualElement _panel;
        private VisualElement _ending;
        private IVisualElementScheduledItem _endingTimer;
        private IVisualElementScheduledItem _endingProgressTimer;
        private EndingHoldRing _endingSkipProgress;
        private InputAction _endingSkipAction;
        private string _endingDestination;
        private Label _levelName, _time, _newBest, _score, _bestScore, _best, _rollbacks, _style, _boardEmpty, _status;
        private VisualElement _board, _nameRow, _eggsRow, _eggSlots;
        private Label _eggsCount;
        private readonly List<VisualElement> _eggs = new();
        private int _eggAnimation;
        private TextField _nameField;
        private Button _next, _restart, _exit, _submit;
        private Movement _player;
        private bool _frozeTime;
        private bool _leaving;
        private string _resolvedNext;
        private string _boardKey;
        private LevelResult _result;
        private bool _submitting;
        private int _request;
        #endregion

        #region Public API
        public bool IsOpen { get; private set; }
        public event System.Action EndingShown;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            string interaction = System.FormattableString.Invariant($"hold(duration={_endingSkipHoldDuration})");
            _endingSkipAction = new InputAction(EndingSkipActionName, InputActionType.Button, EndingSkipBinding, interaction);
        }

        private void OnEnable()
        {
            Bind();
            _panel?.AddToClassList(HiddenClass);
            _endingSkipAction.started += OnEndingSkipStarted;
            _endingSkipAction.canceled += OnEndingSkipCanceled;
            _endingSkipAction.performed += OnEndingSkipPerformed;
        }

        private void OnDisable()
        {
            StopEndingControls();
            _endingSkipAction.started -= OnEndingSkipStarted;
            _endingSkipAction.canceled -= OnEndingSkipCanceled;
            _endingSkipAction.performed -= OnEndingSkipPerformed;
            _ending?.AddToClassList(HiddenClass);
            _panel?.AddToClassList(HiddenClass);
            IsOpen = false;
            Unbind();
            ReleaseTime();
        }

        private void OnDestroy()
        {
            _endingSkipAction?.Dispose();
            ReleaseTime();
        }
        #endregion

        #region Public API
        public void Show(LevelResult result, Movement player)
        {
            Bind();
            _player = player;
            _result = result;
            PlayerLock.Lock(_player);
            if (_freezeWorld && !_frozeTime)
            {
                TimeManager.Freeze();
                _frozeTime = true;
            }

            _resolvedNext = ResolveNextScene();
            Fill(result);
            IsOpen = true;
            StartLeaderboard();

            if (_panel == null) return;
            _panel.RemoveFromClassList(HiddenClass);
            _panel.RemoveFromClassList(ShownClass);
            _panel.pickingMode = PickingMode.Position;
            _panel.schedule.Execute(Reveal).StartingIn((long)(_showDelay * 1000f));
        }

        public void SetLeaderboard(IReadOnlyList<LeaderboardEntry> entries, LeaderboardEntry? mine = null)
        {
            if (_board == null) return;
            _board.Clear();
            int count = entries?.Count ?? 0;
            bool mineShown = false;
            for (int i = 0; i < count; i++)
            {
                _board.Add(MakeRow(entries[i]));
                mineShown |= entries[i].IsMine;
            }

            if (mine.HasValue && !mineShown)
            {
                var gap = new Label("· · ·");
                gap.AddToClassList("board__gap");
                _board.Add(gap);
                _board.Add(MakeRow(mine.Value));
                count++;
            }

            _boardEmpty?.EnableInClassList(HiddenClass, count > 0);
        }

        public void Submit()
        {
            if (_submitting || string.IsNullOrEmpty(_boardKey)) return;
            string name = _nameField != null ? _nameField.value : PlayerName.Get();
            if (!PlayerName.TrySet(name))
            {
                SetStatus($"Name must be {PlayerName.MinLength}-{PlayerName.MaxLength} characters");
                _nameField?.Focus();
                return;
            }

            _nameRow?.AddToClassList(HiddenClass);
            Upload();
        }

        public void NextLevel()
        {
            if (!CanLeaveResults()) return;
            if (string.IsNullOrEmpty(_resolvedNext))
            {
                SaveAndExit();
                return;
            }

            LevelProgress.SaveContinue(_resolvedNext);
            ShowEnding(_resolvedNext);
        }

        public void RestartLevel()
        {
            if (!CanLeaveResults()) return;
            Leave(SceneManager.GetActiveScene().name);
        }

        public void SaveAndExit()
        {
            if (!CanLeaveResults()) return;
            LevelProgress.SaveContinue(string.IsNullOrEmpty(_resolvedNext) ? SceneManager.GetActiveScene().name : _resolvedNext);
            ShowEnding(_menuScene);
        }
        #endregion

        #region Private Logic Methods
        private bool CanLeaveResults() => IsOpen && !_leaving && _endingDestination == null;

        private void ShowEnding(string scene)
        {
            if (_ending == null || string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                Leave(scene);
                return;
            }

            _endingDestination = scene;
            _eggAnimation++;
            _panel.AddToClassList(HiddenClass);
            _ending.RemoveFromClassList(HiddenClass);
            EndingShown?.Invoke();
            _endingSkipAction.Enable();
            _endingTimer = _ending.schedule.Execute(OnEndingElapsed)
                .StartingIn((long)(_endingDuration * MillisecondsPerSecond));
        }

        private void StopEndingControls()
        {
            _endingDestination = null;
            _endingTimer?.Pause();
            _endingTimer = null;
            _endingSkipAction.Disable();
            ResetEndingProgress();
        }

        private void ResetEndingProgress()
        {
            _endingProgressTimer?.Pause();
            _endingSkipProgress?.SetProgress(0f);
        }

        private void RefreshEndingProgress() =>
            _endingSkipProgress?.SetProgress(_endingSkipAction.GetTimeoutCompletionPercentage());

        private void StartLeaderboard()
        {
            SetLeaderboard(System.Array.Empty<LeaderboardEntry>());
            LeaderboardConfig config = LeaderboardConfig.Instance;
            _boardKey = config ? config.KeyFor(_result.Scene) : null;
            _nameRow?.AddToClassList(HiddenClass);

            if (string.IsNullOrEmpty(_boardKey))
            {
                SetStatus("No online leaderboard for this level");
                return;
            }

            if (PlayerName.Has)
            {
                Upload();
                return;
            }

            SetStatus("Enter your name to join the leaderboard");
            _nameRow?.RemoveFromClassList(HiddenClass);
            Refresh(null);
        }

        private void Upload()
        {
            _submitting = true;
            int request = ++_request;
            SetStatus($"Submitting as {PlayerName.Get()}...");
            OnlineLeaderboard.Upload(_boardKey, PlayerName.Get(), _result.Score, _result.Time, _result.StyleLetter,
                (success, error) =>
                {
                    if (!this || request != _request) return;
                    _submitting = false;
                    if (success)
                    {
                        Refresh("Submitted");
                        return;
                    }

                    SetStatus($"Upload failed: {error}");
                    _nameRow?.RemoveFromClassList(HiddenClass);
                    if (_nameField != null) _nameField.SetValueWithoutNotify(PlayerName.Get());
                    if (_submit != null) _submit.text = "RETRY";
                });
        }

        private void Refresh(string prefix)
        {
            int request = ++_request;
            int take = LeaderboardConfig.Instance ? LeaderboardConfig.Instance.Take : 10;
            OnlineLeaderboard.Fetch(_boardKey, take, (entries, error) =>
            {
                if (!this || request != _request) return;
                if (entries == null)
                {
                    SetStatus($"Leaderboard unavailable: {error}");
                    return;
                }

                SetLeaderboard(entries);
                if (!PlayerName.Has)
                {
                    if (prefix != null) SetStatus(prefix);
                    return;
                }

                OnlineLeaderboard.FetchMine(_boardKey, (mine, _) =>
                {
                    if (!this || request != _request) return;
                    SetLeaderboard(entries, mine);
                    string place = mine.HasValue ? $"Your place: #{mine.Value.Place}  ·  best {mine.Value.Score}" : null;
                    SetStatus(prefix != null && place != null ? $"{prefix}  ·  {place}" : place ?? prefix ?? string.Empty);
                });
            });
        }

        private VisualElement MakeRow(LeaderboardEntry entry)
        {
            var row = new VisualElement();
            row.AddToClassList("board__row");
            if (entry.IsMine) row.AddToClassList("board__row--mine");
            row.Add(MakeLabel($"{entry.Place}.", "board__place"));
            row.Add(MakeLabel(entry.Name, "board__name"));
            row.Add(MakeLabel(entry.Style, "board__style"));
            row.Add(MakeLabel(entry.Time > 0f ? LevelProgress.FormatTime(entry.Time) : "--:--.--", "board__time"));
            row.Add(MakeLabel(entry.Score.ToString(), "board__score"));
            return row;
        }

        private void SetStatus(string text)
        {
            if (_status == null) return;
            _status.text = text;
            _status.EnableInClassList(HiddenClass, string.IsNullOrEmpty(text));
        }

        private void Reveal()
        {
            if (!CanLeaveResults()) return;
            _panel?.AddToClassList(ShownClass);
            PlayEggs();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (_nameRow != null && !_nameRow.ClassListContains(HiddenClass)) _nameField?.Focus();
            else _next?.Focus();
        }

        private void Fill(LevelResult result)
        {
            if (_levelName != null) _levelName.text = result.Scene;
            if (_time != null) _time.text = LevelProgress.FormatTime(result.Time);
            _newBest?.EnableInClassList(HiddenClass, !result.NewBest);
            if (_score != null) _score.text = result.Score.ToString();
            if (_bestScore != null) _bestScore.text = result.BestScore > 0 ? result.BestScore.ToString() : "-";
            if (_best != null) _best.text = result.BestTime > 0f ? LevelProgress.FormatTime(result.BestTime) : "--:--.--";
            if (_rollbacks != null) _rollbacks.text = result.Rollbacks.ToString();
            if (_style != null) _style.text = result.StyleRank;
            if (_next != null) _next.text = string.IsNullOrEmpty(_resolvedNext) ? "MAIN MENU" : "NEXT LEVEL";
            if (_submit != null) _submit.text = "SUBMIT";
            if (_nameField != null)
            {
                _nameField.maxLength = PlayerName.MaxLength;
                _nameField.SetValueWithoutNotify(PlayerName.Get());
            }

            FillEggs(result);
        }

        private void FillEggs(LevelResult result)
        {
            _eggAnimation++;
            _eggs.Clear();
            _eggSlots?.Clear();
            bool any = result.EggsTotal > 0;
            _eggsRow?.EnableInClassList(HiddenClass, !any);
            if (!any || _eggSlots == null) return;

            for (int i = 0; i < result.EggsTotal; i++)
            {
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AddToClassList("egg");
                _eggSlots.Add(slot);
                _eggs.Add(slot);
            }

            SetEggCount(0, result.EggsTotal, false);
        }

        private void PlayEggs()
        {
            if (_panel == null || _result.EggsTotal <= 0) return;
            int animation = ++_eggAnimation;
            int collected = Mathf.Min(_result.EggsCollected, _eggs.Count);
            for (int i = 0; i < collected; i++)
            {
                int index = i;
                long delay = (long)((_eggStartDelay + _eggInterval * i) * 1000f);
                _panel.schedule.Execute(() => FillEgg(animation, index, collected)).StartingIn(delay);
            }
        }

        private void FillEgg(int animation, int index, int collected)
        {
            if (animation != _eggAnimation || index >= _eggs.Count) return;
            VisualElement slot = _eggs[index];
            slot.AddToClassList("egg--filled");
            slot.AddToClassList("egg--pop");
            slot.schedule.Execute(() => slot.RemoveFromClassList("egg--pop")).StartingIn(130);
            SetEggCount(index + 1, _result.EggsTotal, index + 1 == collected);
            if (_eggsCount == null) return;
            _eggsCount.AddToClassList("eggs__count--pop");
            _eggsCount.schedule.Execute(() => _eggsCount?.RemoveFromClassList("eggs__count--pop")).StartingIn(120);
        }

        private void SetEggCount(int collected, int total, bool final)
        {
            if (_eggsCount == null) return;
            string bonus = final && _result.EggPoints > 0 ? $"   +{_result.EggPoints}" : string.Empty;
            _eggsCount.text = $"{collected} / {total}{bonus}";
        }

        private string ResolveNextScene()
        {
            if (!string.IsNullOrEmpty(_nextScene))
                return Application.CanStreamedLevelBeLoaded(_nextScene) ? _nextScene : null;

            int index = SceneManager.GetActiveScene().buildIndex;
            if (index < 0 || index + 1 >= SceneManager.sceneCountInBuildSettings) return null;
            string next = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(index + 1));
            return next == _menuScene ? null : next;
        }

        private void Leave(string scene)
        {
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"LevelFinishMenu: сцена '{scene}' не добавлена в Build Settings.", this);
                return;
            }

            _leaving = true;
            _request++;
            ReleaseTime();
            SceneManager.LoadScene(scene);
        }

        private void ReleaseTime()
        {
            if (!_frozeTime) return;
            _frozeTime = false;
            TimeManager.Unfreeze();
        }

        private static Label MakeLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        private void Bind()
        {
            if (_panel != null || !_document || _document.rootVisualElement == null) return;
            VisualElement root = _document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q("finish");
            if (_panel == null) return;
            _ending = root.Q("ending");
            _endingSkipProgress = root.Q<EndingHoldRing>("ending-skip-progress");
            if (_endingSkipProgress != null)
            {
                _endingProgressTimer = _endingSkipProgress.schedule.Execute(RefreshEndingProgress).Every(EndingProgressIntervalMs);
                _endingProgressTimer.Pause();
            }
            _levelName = root.Q<Label>("level-name");
            _time = root.Q<Label>("time");
            _newBest = root.Q<Label>("new-best");
            _score = root.Q<Label>("score");
            _bestScore = root.Q<Label>("best-score");
            _best = root.Q<Label>("best");
            _rollbacks = root.Q<Label>("rollbacks");
            _style = root.Q<Label>("style");
            _board = root.Q("leaderboard");
            _boardEmpty = root.Q<Label>("leaderboard-empty");
            _status = root.Q<Label>("board-status");
            _nameRow = root.Q("name-row");
            _eggsRow = root.Q("eggs-row");
            _eggSlots = root.Q("eggs");
            _eggsCount = root.Q<Label>("eggs-count");
            _nameField = root.Q<TextField>("player-name");
            _submit = root.Q<Button>("submit");
            _next = root.Q<Button>("next");
            _restart = root.Q<Button>("restart");
            _exit = root.Q<Button>("exit");
            if (_next != null) _next.clicked += NextLevel;
            if (_restart != null) _restart.clicked += RestartLevel;
            if (_exit != null) _exit.clicked += SaveAndExit;
            if (_submit != null) _submit.clicked += Submit;
            _nameField?.RegisterCallback<KeyDownEvent>(OnNameKey, TrickleDown.TrickleDown);
        }

        private void Unbind()
        {
            if (_next != null) _next.clicked -= NextLevel;
            if (_restart != null) _restart.clicked -= RestartLevel;
            if (_exit != null) _exit.clicked -= SaveAndExit;
            if (_submit != null) _submit.clicked -= Submit;
            _nameField?.UnregisterCallback<KeyDownEvent>(OnNameKey, TrickleDown.TrickleDown);
            _panel = null;
            _ending = null;
            _endingSkipProgress = null;
            _endingProgressTimer = null;
            _eggsRow = null;
            _eggSlots = null;
            _eggsCount = null;
            _eggs.Clear();
            _next = null;
            _restart = null;
            _exit = null;
            _submit = null;
            _nameField = null;
        }
        #endregion

        #region Event Handlers
        private void OnEndingElapsed()
        {
            string scene = _endingDestination;
            if (scene == null) return;
            StopEndingControls();
            Leave(scene);
        }

        private void OnEndingSkipStarted(InputAction.CallbackContext context) => _endingProgressTimer?.Resume();

        private void OnEndingSkipCanceled(InputAction.CallbackContext context) => ResetEndingProgress();

        private void OnEndingSkipPerformed(InputAction.CallbackContext context)
        {
            if (_endingDestination == null || !Application.CanStreamedLevelBeLoaded(_menuScene)) return;
            StopEndingControls();
            Leave(_menuScene);
        }

        private void OnNameKey(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
            Submit();
            evt.StopPropagation();
        }
        #endregion
    }
}
