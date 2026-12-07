using System.Collections.Generic;
using Game.Audio;
using Game.Core;
using Game.Gameplay.Rollback;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Game.Level
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseMenu : MonoBehaviour
    {
        private const string HiddenClass = "hidden";
        private const string ShownClass = "pause--shown";
        private const string SelectedClass = "menu-button--selected";
        private const string RecededClass = "menu-button--receded";

        [Header("Связи")]
        [SerializeField, Tooltip("Игрок. Пусто — найдётся на сцене.")]
        private Movement _player;
        [SerializeField, Tooltip("Сервис отката со списком чекпоинтов. Пусто — найдётся на сцене.")]
        private RollbackService _rollback;

        [Header("Поведение")]
        [SerializeField, Tooltip("Сцена главного меню.")]
        private string _menuScene = "MainMenu";
        [SerializeField, Tooltip("Ставить звук на паузу вместе с игрой.")]
        private bool _pauseAudio = true;
        [SerializeField, Tooltip("Клавиши паузы.")]
        private InputAction _pauseKey = new("Pause", InputActionType.Button);

        private readonly Dictionary<SectionCheckpoint, float> _reached = new();
        private UIDocument _document;
        private LevelTimer _timer;
        private VisualElement _root, _panel, _menu, _settings;
        private ScrollView _list;
        private Label _levelName, _totalTime;
        private Button[] _buttons;
        private Button _settingsBack;
        private Slider _master, _music, _sfx;
        private Toggle _fullscreen;
        private bool _bound;
        private bool _leaving;

        public bool IsPaused { get; private set; }

        private void Reset()
        {
            _pauseKey = new InputAction("Pause", InputActionType.Button);
            _pauseKey.AddBinding("<Keyboard>/escape");
            _pauseKey.AddBinding("<Gamepad>/start");
        }

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            if (_pauseKey.bindings.Count == 0)
            {
                _pauseKey.AddBinding("<Keyboard>/escape");
                _pauseKey.AddBinding("<Gamepad>/start");
            }
        }

        private void OnEnable()
        {
            Bind();
            HideInstant();
            _pauseKey.performed += OnPauseKey;
            _pauseKey.Enable();
        }

        private void Start()
        {
            _player = PlayerLock.Find(_player);
            if (_player) _timer = _player.GetComponent<LevelTimer>();
            if (!_rollback) _rollback = FindAnyObjectByType<RollbackService>();
            if (!_rollback) return;
            _rollback.CheckpointReached += OnCheckpointReached;
            _rollback.RunRestarted += OnRunRestarted;
            if (_rollback.ActiveSection) OnCheckpointReached(_rollback.ActiveSection);
        }

        private void OnDisable()
        {
            _pauseKey.performed -= OnPauseKey;
            _pauseKey.Disable();
            if (IsPaused) ReleasePause();
            Unbind();
        }

        private void OnDestroy()
        {
            if (_rollback)
            {
                _rollback.CheckpointReached -= OnCheckpointReached;
                _rollback.RunRestarted -= OnRunRestarted;
            }
            _pauseKey.Dispose();
        }

        public void Pause()
        {
            if (IsPaused || _leaving || !_bound) return;
            _player = PlayerLock.Find(_player);
            if (_player && _player.Frozen) return;

            IsPaused = true;
            AudioManager.SetMusicPaused(true);
            TimeManager.Freeze();
            PlayerLock.Lock(_player);
            if (_pauseAudio) AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            FillCheckpoints();
            ShowMenu();
            _panel.RemoveFromClassList(HiddenClass);
            _panel.schedule.Execute(() => _panel.AddToClassList(ShownClass)).StartingIn(16);
            _buttons[0].Focus();
        }

        public void Resume()
        {
            if (!IsPaused) return;
            ReleasePause();
            HideInstant();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void RestartLevel() => Leave(SceneManager.GetActiveScene().name);

        public void ExitToMenu()
        {
            LevelProgress.SaveContinue(SceneManager.GetActiveScene().name);
            Leave(_menuScene);
        }

        public void ShowSettings()
        {
            if (!IsPaused) return;
            _menu.AddToClassList(HiddenClass);
            _settings.RemoveFromClassList(HiddenClass);
            _master.Focus();
        }

        public void ShowMenu()
        {
            _settings.AddToClassList(HiddenClass);
            _menu.RemoveFromClassList(HiddenClass);
            PlayerPrefs.Save();
            Select(null);
        }

        private void OnPauseKey(InputAction.CallbackContext context)
        {
            if (!IsPaused) Pause();
            else if (!_settings.ClassListContains(HiddenClass))
            {
                ShowMenu();
                _buttons[2].Focus();
            }
            else Resume();
        }

        private void ReleasePause()
        {
            IsPaused = false;
            TimeManager.Unfreeze();
            AudioManager.SetMusicPaused(false);
            if (_pauseAudio) AudioListener.pause = false;
            PlayerLock.Unlock(_player);
        }

        private void Leave(string scene)
        {
            if (_leaving || string.IsNullOrEmpty(scene)) return;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"PauseMenu: сцена '{scene}' не добавлена в Build Settings.", this);
                return;
            }

            _leaving = true;
            if (IsPaused)
            {
                IsPaused = false;
                TimeManager.Unfreeze();
                AudioManager.SetMusicPaused(false);
                AudioListener.pause = false;
            }
            SceneManager.LoadScene(scene);
        }

        private void HideInstant()
        {
            if (_panel == null) return;
            _panel.RemoveFromClassList(ShownClass);
            _panel.AddToClassList(HiddenClass);
        }

        private void OnCheckpointReached(SectionCheckpoint section)
        {
            if (section && !_reached.ContainsKey(section))
                _reached[section] = _timer ? _timer.Elapsed : 0f;
        }

        private void OnRunRestarted()
        {
            _reached.Clear();
            if (_rollback && _rollback.ActiveSection) _reached[_rollback.ActiveSection] = 0f;
        }

        private void FillCheckpoints()
        {
            if (_levelName != null) _levelName.text = SceneManager.GetActiveScene().name;
            if (_totalTime != null) _totalTime.text = LevelProgress.FormatTime(_timer ? _timer.Elapsed : 0f);
            if (_list == null) return;
            _list.Clear();
            if (!_rollback) return;

            SectionCheckpoint active = _rollback.ActiveSection;
            float previous = 0f;
            int number = 0;
            foreach (SectionCheckpoint section in _rollback.Sections)
            {
                if (!section) continue;
                bool reached = _reached.TryGetValue(section, out float time);
                bool current = section == active;
                bool skipped = !reached && active && section.Index < active.Index;

                var row = new VisualElement();
                row.AddToClassList("cp");
                row.AddToClassList(current ? "cp--current" : reached ? "cp--reached" : skipped ? "cp--skipped" : "cp--locked");

                var marker = new VisualElement();
                marker.AddToClassList("cp__marker");
                row.Add(marker);
                row.Add(MakeLabel((number++).ToString("00"), "cp__index"));
                row.Add(MakeLabel(section.DisplayName, "cp__name"));

                var times = new VisualElement();
                times.AddToClassList("cp__times");
                if (reached)
                {
                    times.Add(MakeLabel(LevelProgress.FormatTime(time), "cp__time"));
                    times.Add(MakeLabel(section.Index == 0 ? "start" : "+" + LevelProgress.FormatTime(time - previous), "cp__split"));
                    previous = time;
                }
                else times.Add(MakeLabel(skipped ? "skipped" : "--:--.--", "cp__time"));
                row.Add(times);
                _list.Add(row);
            }
        }

        private static Label MakeLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        private void Select(Button selected)
        {
            if (_buttons == null) return;
            foreach (Button button in _buttons)
            {
                button.EnableInClassList(SelectedClass, button == selected);
                button.EnableInClassList(RecededClass, selected != null && button != selected);
            }
        }

        private void Bind()
        {
            if (_bound || !_document || _document.rootVisualElement == null) return;
            _root = _document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _panel = _root.Q("pause");
            if (_panel == null) return;
            _menu = _root.Q("menu-content");
            _settings = _root.Q("settings-panel");
            _list = _root.Q<ScrollView>("checkpoint-list");
            _levelName = _root.Q<Label>("level-name");
            _totalTime = _root.Q<Label>("total-time");
            _buttons = new[] { _root.Q<Button>("resume"), _root.Q<Button>("restart"), _root.Q<Button>("settings"), _root.Q<Button>("exit") };
            _settingsBack = _root.Q<Button>("settings-back");
            _master = _root.Q<Slider>("master");
            _music = _root.Q<Slider>("music");
            _sfx = _root.Q<Slider>("sfx");
            _fullscreen = _root.Q<Toggle>("fullscreen");

            _buttons[0].clicked += Resume;
            _buttons[1].clicked += RestartLevel;
            _buttons[2].clicked += ShowSettings;
            _buttons[3].clicked += ExitToMenu;
            _settingsBack.clicked += OnSettingsBack;
            foreach (Button button in _buttons)
            {
                button.RegisterCallback<PointerEnterEvent>(OnPointerEnter);
                button.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
                button.RegisterCallback<FocusInEvent>(OnFocusIn);
                button.RegisterCallback<FocusOutEvent>(OnFocusOut);
            }

            _master.SetValueWithoutNotify(VolumeSettings.Get(VolumeSettings.Master));
            _music.SetValueWithoutNotify(VolumeSettings.Get(VolumeSettings.Music));
            _sfx.SetValueWithoutNotify(VolumeSettings.Get(VolumeSettings.Sfx));
            _fullscreen.SetValueWithoutNotify(Screen.fullScreen);
            _master.RegisterValueChangedCallback(OnMasterChanged);
            _music.RegisterValueChangedCallback(OnMusicChanged);
            _sfx.RegisterValueChangedCallback(OnSfxChanged);
            _fullscreen.RegisterValueChangedCallback(OnFullscreenChanged);
            _bound = true;
        }

        private void Unbind()
        {
            if (!_bound) return;
            _buttons[0].clicked -= Resume;
            _buttons[1].clicked -= RestartLevel;
            _buttons[2].clicked -= ShowSettings;
            _buttons[3].clicked -= ExitToMenu;
            _settingsBack.clicked -= OnSettingsBack;
            foreach (Button button in _buttons)
            {
                button.UnregisterCallback<PointerEnterEvent>(OnPointerEnter);
                button.UnregisterCallback<PointerLeaveEvent>(OnPointerLeave);
                button.UnregisterCallback<FocusInEvent>(OnFocusIn);
                button.UnregisterCallback<FocusOutEvent>(OnFocusOut);
            }
            _master.UnregisterValueChangedCallback(OnMasterChanged);
            _music.UnregisterValueChangedCallback(OnMusicChanged);
            _sfx.UnregisterValueChangedCallback(OnSfxChanged);
            _fullscreen.UnregisterValueChangedCallback(OnFullscreenChanged);
            _panel = null;
            _root = null;
            _bound = false;
        }

        private void OnSettingsBack()
        {
            ShowMenu();
            _buttons[2].Focus();
        }

        private void OnPointerEnter(PointerEnterEvent evt) => Select((Button)evt.currentTarget);
        private void OnPointerLeave(PointerLeaveEvent evt) => Select(_root?.focusController?.focusedElement as Button);
        private void OnFocusIn(FocusInEvent evt) => Select((Button)evt.currentTarget);
        private void OnFocusOut(FocusOutEvent evt) => Select(null);
        private void OnMasterChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Master, evt.newValue);
        private void OnMusicChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Music, evt.newValue);
        private void OnSfxChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Sfx, evt.newValue);
        private void OnFullscreenChanged(ChangeEvent<bool> evt) => Screen.fullScreen = evt.newValue;
    }
}
