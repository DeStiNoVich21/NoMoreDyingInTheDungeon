using System;
using Game.Audio;
using Game.Level;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Video;
using Cursor = UnityEngine.Cursor;

namespace Game.UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        #region Variables & Serialized Fields
        private const string SelectedClass = "menu-button--selected";
        private const string RecededClass = "menu-button--receded";
        private const string HiddenClass = "hidden";
        private const float StartPitch = 1f;
        private const float MaximumProgress = 1f;
        private const float SceneReadyProgress = 0.9f;
        private const int LoadingPresentationFrames = 2;
        private const ushort IntroAudioTrack = 0;
        private const ushort IntroAudioTrackCount = 1;
        private const string IntroSkipAction = "Skip Intro";
        [Header("UI Document & Configuration")]
        [SerializeField] private UIDocument _document;
        [SerializeField] private MainMenuConfig _configuration;
        [Header("Scene References")]
        [SerializeField] private Camera _menuCamera;
        [SerializeField] private Transform _flightTarget;
        [SerializeField] private AudioSource _windSource;
        [SerializeField] private VideoPlayer _introPlayer;
        private readonly MenuFlightState _flight = new MenuFlightState();
        private VisualElement _root;
        private Button[] _buttons;
        private MenuLeaderboardPanel _leaderboard;
        private VisualElement _menu;
        private VisualElement _settings;
        private VisualElement _credits;
        private VisualElement _fade;
        private Label _error;
        private Button _settingsBack;
        private Button _creditsBack;
        private Slider _master;
        private Slider _music;
        private Slider _sfx;
        private Toggle _fullscreen;
        private VisualElement _namePanel;
        private TextField _nickname;
        private TextField _settingsNickname;
        private Label _nicknameError;
        private Button _nicknameConfirm;
        private Button _nicknameCancel;
        private Button _returnFocus;
        private Vector3 _cameraStart;
        private Quaternion _cameraRotation;
        private Vector3 _idleCameraPosition;
        private Quaternion _idleCameraRotation;
        private float _idleElapsed;
        private AsyncOperation _loadOperation;
        private VisualElement _introScreen;
        private Image _introVideo;
        private VisualElement _loadingScreen;
        private LoadingDieElement _loadingDie;
        private InputAction _introSkipAction;
        private bool _introActive;
        private bool _introFrameShown;
        private bool _loadingActive;
        private int _loadStartFrame;
        private double _introStartupDeadline;
        private double _loadingStartedAt;
        private bool _bound;
        private CursorLockMode _previousCursorLock;
        private bool _previousCursorVisible;
        public VisualElement Root => _root;
        public bool IsTransitioning => _flight.IsRunning;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            Debug.Assert(_document != null && _configuration != null, "MainMenu requires its document and configuration.", this);
            Debug.Assert(_menuCamera != null && _flightTarget != null && _windSource != null, "MainMenu scene references must be assigned.", this);
            Debug.Assert(_introPlayer != null, "MainMenu requires its intro VideoPlayer.", this);
            if (_configuration != null)
                _introSkipAction = new InputAction(IntroSkipAction, InputActionType.Button, _configuration.IntroSkipBinding);
        }

        private void OnEnable()
        {
            _previousCursorLock = Cursor.lockState;
            _previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (_menuCamera != null)
            {
                _idleCameraPosition = _menuCamera.transform.position;
                _idleCameraRotation = _menuCamera.transform.rotation;
                _idleElapsed = 0f;
            }
            Bind();
            if (_introSkipAction != null) _introSkipAction.performed += OnSkipIntro;
            if (_introPlayer != null)
            {
                _introPlayer.prepareCompleted += OnIntroPrepared;
                _introPlayer.frameReady += OnIntroFrameReady;
                _introPlayer.loopPointReached += OnIntroCompleted;
                _introPlayer.errorReceived += OnIntroError;
            }
        }

        private void Start()
        {
            AudioManager.Instance.StopMusic(AudioManager.LevelMusicChannel, immediate: true);
            // AudioMixer ignores exposed-parameter changes made during Awake/OnEnable.
            ApplyVolumes();
            _buttons[0].Focus();
        }

        private void Update()
        {
            if (_introActive && !_introFrameShown && Time.realtimeSinceStartupAsDouble >= _introStartupDeadline)
            {
                Debug.LogWarning("Intro video did not produce a frame in time.", this);
                BeginLoading();
            }

            if (!_loadingActive) return;
            double elapsed = Time.realtimeSinceStartupAsDouble - _loadingStartedAt;
            _loadingDie.SetAngle((float)elapsed * _configuration.LoadingDieDegreesPerSecond);
            if (_loadOperation == null && Time.frameCount >= _loadStartFrame) LoadDestination();
            if (_loadOperation != null && !_loadOperation.allowSceneActivation &&
                _loadOperation.progress >= SceneReadyProgress && elapsed >= _configuration.MinimumLoadingTime)
                _loadOperation.allowSceneActivation = true;
        }

        private void LateUpdate()
        {
            if (!_flight.IsRunning)
            {
                ApplyIdleCameraMotion();
                return;
            }
            if (_flight.IsComplete) return;
            _flight.Advance(Time.unscaledDeltaTime, _configuration.FlightDuration);
            float progress = _flight.Progress;
            float eased = progress * progress;
            _menuCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(_cameraStart, _flightTarget.position, eased),
                Quaternion.Slerp(_cameraRotation, _flightTarget.rotation, eased));
            float fade = Mathf.InverseLerp(_configuration.FadeStart, MaximumProgress, progress);
            _fade.style.opacity = fade;
            _windSource.volume = Mathf.Lerp(_configuration.WindIdleVolume, _configuration.WindFlightVolume, progress);
            _windSource.pitch = Mathf.Lerp(StartPitch, _configuration.WindFlightPitch, progress);
            if (_flight.IsComplete) BeginIntro();
        }

        private void OnDisable()
        {
            if (_introSkipAction != null) _introSkipAction.performed -= OnSkipIntro;
            if (_introPlayer != null)
            {
                _introPlayer.prepareCompleted -= OnIntroPrepared;
                _introPlayer.frameReady -= OnIntroFrameReady;
                _introPlayer.loopPointReached -= OnIntroCompleted;
                _introPlayer.errorReceived -= OnIntroError;
            }
            StopIntro();
            if (_loadOperation != null) _loadOperation.allowSceneActivation = true;
            _loadingActive = false;
            Unbind();
            if (_flight.IsRunning)
            {
                _menuCamera.transform.SetPositionAndRotation(_cameraStart, _cameraRotation);
                _flight.Reset();
            }
            else if (!_flight.IsRunning && _menuCamera != null)
            {
                RestoreIdleCameraPose();
            }
            if (_windSource != null) _windSource.Stop();
            Cursor.lockState = _previousCursorLock;
            Cursor.visible = _previousCursorVisible;
        }

        private void OnDestroy() => _introSkipAction?.Dispose();
        #endregion

        #region Public API
        [ContextMenu("Menu/Start Game")]
        public void StartGame()
        {
            if (!Application.isPlaying || !_bound || _flight.IsRunning) return;
            if (!PlayerName.Has)
            {
                ShowNamePanel();
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(_configuration.DestinationScene))
            {
                ShowLoadError();
                return;
            }
            if (!_flight.TryBegin()) return;
            RestoreIdleCameraPose();
            _cameraStart = _menuCamera.transform.position;
            _cameraRotation = _menuCamera.transform.rotation;
            _menu.SetEnabled(false);
            _menu.style.opacity = 0f;
            _fade.pickingMode = PickingMode.Position;
            _error.AddToClassList(HiddenClass);
            _windSource.Play();
        }

        [ContextMenu("Menu/Show Settings")]
        public void ShowSettings()
        {
            if (!_bound || _flight.IsRunning) return;
            _returnFocus = _buttons[1];
            _menu.AddToClassList(HiddenClass);
            _settings.RemoveFromClassList(HiddenClass);
            _settingsNickname?.SetValueWithoutNotify(PlayerName.Get());
            _master.Focus();
        }

        [ContextMenu("Menu/Show Credits")]
        public void ShowCredits()
        {
            if (!_bound || _flight.IsRunning) return;
            _returnFocus = _buttons[2];
            _menu.AddToClassList(HiddenClass);
            _credits.RemoveFromClassList(HiddenClass);
            _creditsBack.Focus();
        }

        [ContextMenu("Menu/Show Leaderboard")]
        public void ShowLeaderboard()
        {
            if (!_bound || _flight.IsRunning) return;
            _returnFocus = _buttons[4];
            _menu.AddToClassList(HiddenClass);
            _leaderboard.Open();
        }

        public void ShowNamePanel()
        {
            if (!_bound || _flight.IsRunning || _namePanel == null) return;
            _returnFocus = _buttons[0];
            _menu.AddToClassList(HiddenClass);
            _namePanel.RemoveFromClassList(HiddenClass);
            _nicknameError.AddToClassList(HiddenClass);
            _nickname.SetValueWithoutNotify(PlayerName.Get());
            _nickname.schedule.Execute(() => _nickname.Focus());
        }

        public void ConfirmName()
        {
            if (_nickname == null) return;
            if (!PlayerName.TrySet(_nickname.value))
            {
                _nicknameError.text = $"Никнейм — от {PlayerName.MinLength} до {PlayerName.MaxLength} символов.";
                _nicknameError.RemoveFromClassList(HiddenClass);
                _nickname.Focus();
                return;
            }

            ClosePanel();
            StartGame();
        }

        public void ClosePanel()
        {
            _namePanel?.AddToClassList(HiddenClass);
            _settings.AddToClassList(HiddenClass);
            _credits.AddToClassList(HiddenClass);
            _leaderboard?.Close();
            _menu.RemoveFromClassList(HiddenClass);
            _returnFocus?.Focus();
            PlayerPrefs.Save();
        }

        public void QuitGame()
        {
            if (!_flight.IsRunning) Application.Quit();
        }
        #endregion

        #region Private Logic Methods
        private void ApplyIdleCameraMotion()
        {
            if (!_configuration.IdleMotionEnabled)
            {
                RestoreIdleCameraPose();
                return;
            }
            _idleElapsed += Time.unscaledDeltaTime;
            Vector3 noise = MenuCameraMotion.Sample(_idleElapsed, _configuration.IdleMotionFrequency);
            _menuCamera.transform.SetPositionAndRotation(
                _idleCameraPosition + _idleCameraRotation * (noise * _configuration.IdlePositionAmplitude),
                _idleCameraRotation * Quaternion.Euler(noise * _configuration.IdleRotationAmplitude));
        }

        private void RestoreIdleCameraPose()
        {
            _menuCamera.transform.SetPositionAndRotation(_idleCameraPosition, _idleCameraRotation);
        }

        private void Bind()
        {
            if (_bound || _document == null || _configuration == null) return;
            VisualElement root = _document.rootVisualElement;
            _root = root;
            _menu = root.Q("menu-content");
            _settings = root.Q("settings-panel");
            _credits = root.Q("credits-panel");
            _fade = root.Q("fade");
            _introScreen = root.Q("intro-screen");
            _introVideo = root.Q<Image>("intro-video");
            _loadingScreen = root.Q("loading-screen");
            _loadingDie = root.Q<LoadingDieElement>("loading-die");
            Debug.Assert(_introScreen != null && _introVideo != null && _loadingScreen != null && _loadingDie != null,
                "MainMenu requires its intro and loading elements.", this);
            _introScreen?.AddToClassList(HiddenClass);
            _loadingScreen?.AddToClassList(HiddenClass);
            _error = root.Q<Label>("error");
            _buttons = new[] { root.Q<Button>("start"), root.Q<Button>("settings"), root.Q<Button>("credits"), root.Q<Button>("quit"), root.Q<Button>("leaderboard") };
            _leaderboard = new MenuLeaderboardPanel(root, _configuration);
            _leaderboard.BackRequested += ClosePanel;
            _settingsBack = root.Q<Button>("settings-back");
            _creditsBack = root.Q<Button>("credits-back");
            _master = root.Q<Slider>("master");
            _music = root.Q<Slider>("music");
            _sfx = root.Q<Slider>("sfx");
            _fullscreen = root.Q<Toggle>("fullscreen");
            _namePanel = root.Q("name-panel");
            _nickname = root.Q<TextField>("nickname");
            _settingsNickname = root.Q<TextField>("settings-nickname");
            _nicknameError = root.Q<Label>("nickname-error");
            _nicknameConfirm = root.Q<Button>("nickname-confirm");
            _nicknameCancel = root.Q<Button>("nickname-cancel");
            root.Query<Label>(className: "localized").ForEach(label => label.text = _configuration.Get(label.name));
            _settingsBack.text = _configuration.Get("back");
            _creditsBack.text = _configuration.Get("back");
            _master.label = _configuration.Get("master");
            _music.label = _configuration.Get("music");
            _sfx.label = _configuration.Get("sfx");
            _fullscreen.label = _configuration.Get("fullscreen");
            _master.SetValueWithoutNotify(VolumeSettings.Get(VolumeSettings.Master));
            _music.SetValueWithoutNotify(VolumeSettings.Get(VolumeSettings.Music));
            _sfx.SetValueWithoutNotify(VolumeSettings.Get(VolumeSettings.Sfx));
            _fullscreen.SetValueWithoutNotify(Screen.fullScreen);
            _buttons[0].clicked += StartGame;
            _buttons[1].clicked += ShowSettings;
            _buttons[2].clicked += ShowCredits;
            _buttons[3].clicked += QuitGame;
            _buttons[4].clicked += ShowLeaderboard;
            _settingsBack.clicked += ClosePanel;
            _creditsBack.clicked += ClosePanel;
            if (_nicknameConfirm != null) _nicknameConfirm.clicked += ConfirmName;
            if (_nicknameCancel != null) _nicknameCancel.clicked += ClosePanel;
            _nickname?.RegisterCallback<KeyDownEvent>(OnNicknameKey, TrickleDown.TrickleDown);
            if (_nickname != null) _nickname.maxLength = PlayerName.MaxLength;
            if (_settingsNickname != null)
            {
                _settingsNickname.maxLength = PlayerName.MaxLength;
                _settingsNickname.RegisterValueChangedCallback(OnSettingsNicknameChanged);
            }
            foreach (Button button in _buttons)
            {
                button.RegisterCallback<PointerEnterEvent>(OnPointerEnter);
                button.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
                button.RegisterCallback<FocusInEvent>(OnFocusIn);
                button.RegisterCallback<FocusOutEvent>(OnFocusOut);
            }
            _master.RegisterValueChangedCallback(OnMasterChanged);
            _music.RegisterValueChangedCallback(OnMusicChanged);
            _sfx.RegisterValueChangedCallback(OnSfxChanged);
            _fullscreen.RegisterValueChangedCallback(OnFullscreenChanged);
            root.RegisterCallback<NavigationCancelEvent>(OnCancel);
            _settings.AddToClassList(HiddenClass);
            _credits.AddToClassList(HiddenClass);
            _namePanel?.AddToClassList(HiddenClass);
            _menu.RemoveFromClassList(HiddenClass);
            _menu.SetEnabled(true);
            _menu.style.opacity = MaximumProgress;
            _fade.style.opacity = 0f;
            _fade.pickingMode = PickingMode.Ignore;
            _windSource.volume = _configuration.WindIdleVolume;
            _windSource.pitch = StartPitch;
            _windSource.Play();
            _bound = true;
        }

        private void Unbind()
        {
            if (!_bound) return;
            _buttons[0].clicked -= StartGame;
            _buttons[1].clicked -= ShowSettings;
            _buttons[2].clicked -= ShowCredits;
            _buttons[3].clicked -= QuitGame;
            _buttons[4].clicked -= ShowLeaderboard;
            _leaderboard.BackRequested -= ClosePanel;
            _leaderboard.Unbind();
            _leaderboard = null;
            _settingsBack.clicked -= ClosePanel;
            _creditsBack.clicked -= ClosePanel;
            if (_nicknameConfirm != null) _nicknameConfirm.clicked -= ConfirmName;
            if (_nicknameCancel != null) _nicknameCancel.clicked -= ClosePanel;
            _nickname?.UnregisterCallback<KeyDownEvent>(OnNicknameKey, TrickleDown.TrickleDown);
            _settingsNickname?.UnregisterValueChangedCallback(OnSettingsNicknameChanged);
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
            // UIDocument may release its root before this component receives OnDisable.
            _root.UnregisterCallback<NavigationCancelEvent>(OnCancel);
            _root = null;
            _bound = false;
        }

        private void Select(Button selected)
        {
            foreach (Button button in _buttons)
            {
                button.EnableInClassList(SelectedClass, button == selected);
                button.EnableInClassList(RecededClass, selected != null && button != selected);
            }
        }

        private void ApplyVolumes()
        {
            VolumeSettings.Set(VolumeSettings.Master, _master.value);
            VolumeSettings.Set(VolumeSettings.Music, _music.value);
            VolumeSettings.Set(VolumeSettings.Sfx, _sfx.value);
        }

        private void BeginIntro()
        {
            _windSource.Stop();
            if (_introPlayer == null || _introPlayer.clip == null || _introScreen == null || _introVideo == null)
            {
                BeginLoading();
                return;
            }

            _introActive = true;
            _introFrameShown = false;
            _introStartupDeadline = Time.realtimeSinceStartupAsDouble + _configuration.IntroStartupTimeout;
            _introScreen.RemoveFromClassList(HiddenClass);
            Cursor.visible = false;
            _introSkipAction.Enable();
            _introPlayer.renderMode = VideoRenderMode.APIOnly;
            _introPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _introPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            _introPlayer.controlledAudioTrackCount = IntroAudioTrackCount;
            _introPlayer.EnableAudioTrack(IntroAudioTrack, true);
            _introPlayer.SetDirectAudioVolume(IntroAudioTrack, VolumeSettings.Get(VolumeSettings.Master));
            _introPlayer.sendFrameReadyEvents = true;
            try
            {
                _introPlayer.Prepare();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                BeginLoading();
            }
        }

        private void StopIntro()
        {
            if (!_introActive) return;
            _introActive = false;
            _introSkipAction.Disable();
            if (_introPlayer != null)
            {
                _introPlayer.sendFrameReadyEvents = false;
                _introPlayer.Stop();
            }
            _introVideo.image = null;
            _introScreen.AddToClassList(HiddenClass);
        }

        private void BeginLoading()
        {
            if (_loadingActive) return;
            StopIntro();
            Cursor.visible = false;
            if (_loadingScreen == null || _loadingDie == null)
            {
                LoadDestination();
                return;
            }

            _loadingScreen.RemoveFromClassList(HiddenClass);
            _loadingStartedAt = Time.realtimeSinceStartupAsDouble;
            _loadStartFrame = Time.frameCount + LoadingPresentationFrames;
            _loadingActive = true;
        }

        private void LoadDestination()
        {
            try
            {
                _loadOperation = SceneManager.LoadSceneAsync(_configuration.DestinationScene, LoadSceneMode.Single);
                if (_loadOperation == null) throw new InvalidOperationException("Scene load returned no operation.");
                _loadOperation.allowSceneActivation = !_loadingActive;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                _loadingActive = false;
                _loadingScreen?.AddToClassList(HiddenClass);
                Cursor.visible = true;
                _menuCamera.transform.SetPositionAndRotation(_cameraStart, _cameraRotation);
                _flight.Reset();
                _menu.SetEnabled(true);
                _menu.style.opacity = MaximumProgress;
                _fade.style.opacity = 0f;
                _fade.pickingMode = PickingMode.Ignore;
                _windSource.volume = _configuration.WindIdleVolume;
                _windSource.pitch = StartPitch;
                _windSource.Play();
                _buttons[0].Focus();
                ShowLoadError();
            }
        }

        private void ShowLoadError()
        {
            _error.text = _configuration.Get("load-error");
            _error.RemoveFromClassList(HiddenClass);
        }
        #endregion

        #region Event Handlers
        private void OnSkipIntro(InputAction.CallbackContext context)
        {
            if (_introActive) BeginLoading();
        }

        private void OnIntroPrepared(VideoPlayer player)
        {
            if (_introActive) player.Play();
        }

        private void OnIntroFrameReady(VideoPlayer player, long frame)
        {
            if (!_introActive || player.texture == null) return;
            _introVideo.image = player.texture;
            _introFrameShown = true;
            player.sendFrameReadyEvents = false;
        }

        private void OnIntroCompleted(VideoPlayer player)
        {
            if (_introActive) BeginLoading();
        }

        private void OnIntroError(VideoPlayer player, string message)
        {
            if (!_introActive) return;
            Debug.LogWarning(message, this);
            BeginLoading();
        }
        private void OnPointerEnter(PointerEnterEvent evt) => Select((Button)evt.currentTarget);
        private void OnPointerLeave(PointerLeaveEvent evt) => Select(Root.focusController.focusedElement as Button);
        private void OnFocusIn(FocusInEvent evt) => Select((Button)evt.currentTarget);
        private void OnFocusOut(FocusOutEvent evt) => Select(null);
        private void OnMasterChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Master, evt.newValue);
        private void OnMusicChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Music, evt.newValue);
        private void OnSfxChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Sfx, evt.newValue);
        private void OnFullscreenChanged(ChangeEvent<bool> evt) => Screen.fullScreen = evt.newValue;
        private void OnSettingsNicknameChanged(ChangeEvent<string> evt) => PlayerName.TrySet(evt.newValue);

        private void OnNicknameKey(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
            ConfirmName();
            evt.StopPropagation();
        }
        private void OnCancel(NavigationCancelEvent evt)
        {
            bool nameHidden = _namePanel == null || _namePanel.ClassListContains(HiddenClass);
            if (_flight.IsRunning || (_settings.ClassListContains(HiddenClass) && _credits.ClassListContains(HiddenClass) && nameHidden && !_leaderboard.IsOpen)) return;
            ClosePanel();
            evt.StopPropagation();
        }
        #endregion
    }
}
