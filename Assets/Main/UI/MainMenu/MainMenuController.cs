using System;
using Game.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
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
        [Header("UI Document & Configuration")]
        [SerializeField] private UIDocument _document;
        [SerializeField] private MainMenuConfig _configuration;
        [Header("Scene References")]
        [SerializeField] private Camera _menuCamera;
        [SerializeField] private Transform _flightTarget;
        [SerializeField] private AudioSource _windSource;
        private readonly MenuFlightState _flight = new MenuFlightState();
        private VisualElement _root;
        private Button[] _buttons;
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
        private Button _returnFocus;
        private Vector3 _cameraStart;
        private Quaternion _cameraRotation;
        private Vector3 _idleCameraPosition;
        private Quaternion _idleCameraRotation;
        private float _idleElapsed;
        private AsyncOperation _loadOperation;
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
        }

        private void Start()
        {
            // AudioMixer ignores exposed-parameter changes made during Awake/OnEnable.
            ApplyVolumes();
            _buttons[0].Focus();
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
            if (_flight.IsComplete) LoadDestination();
        }

        private void OnDisable()
        {
            Unbind();
            if (_flight.IsRunning && !_flight.IsComplete)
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
        #endregion

        #region Public API
        [ContextMenu("Menu/Start Game")]
        public void StartGame()
        {
            if (!Application.isPlaying || !_bound || _flight.IsRunning) return;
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

        public void ClosePanel()
        {
            _settings.AddToClassList(HiddenClass);
            _credits.AddToClassList(HiddenClass);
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
            _error = root.Q<Label>("error");
            _buttons = new[] { root.Q<Button>("start"), root.Q<Button>("settings"), root.Q<Button>("credits"), root.Q<Button>("quit") };
            _settingsBack = root.Q<Button>("settings-back");
            _creditsBack = root.Q<Button>("credits-back");
            _master = root.Q<Slider>("master");
            _music = root.Q<Slider>("music");
            _sfx = root.Q<Slider>("sfx");
            _fullscreen = root.Q<Toggle>("fullscreen");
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
            _settingsBack.clicked += ClosePanel;
            _creditsBack.clicked += ClosePanel;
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
            _settingsBack.clicked -= ClosePanel;
            _creditsBack.clicked -= ClosePanel;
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

        private void LoadDestination()
        {
            try
            {
                _loadOperation = SceneManager.LoadSceneAsync(_configuration.DestinationScene, LoadSceneMode.Single);
                if (_loadOperation == null) throw new InvalidOperationException("Scene load returned no operation.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                _menuCamera.transform.SetPositionAndRotation(_cameraStart, _cameraRotation);
                _flight.Reset();
                _menu.SetEnabled(true);
                _menu.style.opacity = MaximumProgress;
                _fade.style.opacity = 0f;
                _fade.pickingMode = PickingMode.Ignore;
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
        private void OnPointerEnter(PointerEnterEvent evt) => Select((Button)evt.currentTarget);
        private void OnPointerLeave(PointerLeaveEvent evt) => Select(Root.focusController.focusedElement as Button);
        private void OnFocusIn(FocusInEvent evt) => Select((Button)evt.currentTarget);
        private void OnFocusOut(FocusOutEvent evt) => Select(null);
        private void OnMasterChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Master, evt.newValue);
        private void OnMusicChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Music, evt.newValue);
        private void OnSfxChanged(ChangeEvent<float> evt) => VolumeSettings.Set(VolumeSettings.Sfx, evt.newValue);
        private void OnFullscreenChanged(ChangeEvent<bool> evt) => Screen.fullScreen = evt.newValue;
        private void OnCancel(NavigationCancelEvent evt)
        {
            if (_flight.IsRunning || (_settings.ClassListContains(HiddenClass) && _credits.ClassListContains(HiddenClass))) return;
            ClosePanel();
            evt.StopPropagation();
        }
        #endregion
    }
}
