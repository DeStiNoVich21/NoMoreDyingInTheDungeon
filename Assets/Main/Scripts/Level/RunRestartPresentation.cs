using System;
using System.Collections;
using System.Threading;
using Game.Audio;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Game.Level
{
    public sealed class RunRestartPresentation : MonoBehaviour
    {
        #region Variables & Serialized Fields
        private const string HiddenClass = "hidden";
        private const string SkipActionName = "Skip Restart Intro";
        private const int LoadingPresentationFrames = 2;
        private const ushort AudioTrack = 0;
        private const ushort AudioTrackCount = 1;

        [SerializeField] private UIDocument _document;
        [SerializeField] private VideoPlayer _video;
        [SerializeField] private MainMenuConfig _configuration;
        [SerializeField, Min(0f)] private float _defeatSeconds = 2.5f;

        private VisualElement _defeatScreen;
        private VisualElement _introScreen;
        private VisualElement _loadingScreen;
        private Image _introImage;
        private LoadingDieElement _loadingDie;
        private InputAction _skip;
        private bool _introActive;
        private bool _introFinished;
        private bool _frameShown;
        private double _playbackDeadline;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            bool configured = _document != null && _video != null && _configuration != null;
            Debug.Assert(configured, "Assign the run restart document, video and menu configuration.", this);
            if (!configured)
            {
                enabled = false;
                return;
            }

            _skip = new InputAction(SkipActionName, InputActionType.Button, _configuration.IntroSkipBinding);
        }

        private void OnEnable()
        {
            _skip.performed += OnSkip;
            _video.prepareCompleted += OnPrepared;
            _video.frameReady += OnFrame;
            _video.loopPointReached += OnVideoEnded;
            _video.errorReceived += OnVideoError;
        }

        private void OnDisable()
        {
            if (_skip == null) return;
            _skip.performed -= OnSkip;
            StopIntro();
            if (_video != null)
            {
                _video.prepareCompleted -= OnPrepared;
                _video.frameReady -= OnFrame;
                _video.loopPointReached -= OnVideoEnded;
                _video.errorReceived -= OnVideoError;
            }
            HideScreens();
        }

        private void OnDestroy() => _skip?.Dispose();
        #endregion

        #region Public API
        public bool ReloadStarted { get; private set; }

        public IEnumerator Play(int sceneIndex, CancellationToken cancellation)
        {
            ReloadStarted = false;
            if (!CanContinue(cancellation) || !Bind()) yield break;

            try
            {
                _defeatScreen.RemoveFromClassList(HiddenClass);
                double defeatDeadline = Time.realtimeSinceStartupAsDouble + _defeatSeconds;
                while (CanContinue(cancellation) && Time.realtimeSinceStartupAsDouble < defeatDeadline) yield return null;
                if (!CanContinue(cancellation)) yield break;
                _defeatScreen.AddToClassList(HiddenClass);

                yield return PlayIntro(cancellation);
                if (!CanContinue(cancellation)) yield break;

                _loadingScreen.RemoveFromClassList(HiddenClass);
                double loadingStart = Time.realtimeSinceStartupAsDouble;
                int loadFrame = Time.frameCount + LoadingPresentationFrames;
                while (CanContinue(cancellation) && (Time.frameCount < loadFrame ||
                    Time.realtimeSinceStartupAsDouble - loadingStart < _configuration.MinimumLoadingTime))
                {
                    RotateDie(loadingStart);
                    yield return null;
                }
                if (!CanContinue(cancellation)) yield break;

                AsyncOperation load = LoadScene(sceneIndex);
                ReloadStarted = load != null;
                while (CanContinue(cancellation) && load != null && !load.isDone)
                {
                    RotateDie(loadingStart);
                    yield return null;
                }
            }
            finally
            {
                StopIntro();
                HideScreens();
            }
        }
        #endregion

        #region Private Logic Methods
        private bool Bind()
        {
            VisualElement root = _document.rootVisualElement;
            _defeatScreen = root?.Q("defeat-screen");
            _introScreen = root?.Q("intro-screen");
            _loadingScreen = root?.Q("loading-screen");
            _introImage = _introScreen?.Q<Image>("intro-video");
            _loadingDie = _loadingScreen?.Q<LoadingDieElement>("loading-die");
            Label skip = _introScreen?.Q<Label>("intro-skip");
            Label loading = _loadingScreen?.Q<Label>("loading-text");
            bool bound = _defeatScreen != null && _introImage != null && _loadingDie != null && skip != null && loading != null;
            Debug.Assert(bound, "The run restart document is missing required elements.", this);
            if (!bound) return false;
            skip.text = _configuration.Get("intro-skip");
            loading.text = _configuration.Get("loading-text");
            return true;
        }

        private bool CanContinue(CancellationToken cancellation) => this != null && isActiveAndEnabled && !cancellation.IsCancellationRequested;

        private IEnumerator PlayIntro(CancellationToken cancellation)
        {
            if (_video.clip == null) yield break;

            _introActive = true;
            _introFinished = false;
            _frameShown = false;
            _playbackDeadline = Time.realtimeSinceStartupAsDouble + _configuration.IntroStartupTimeout;
            _introScreen.RemoveFromClassList(HiddenClass);
            _skip.Enable();
            try
            {
                _video.renderMode = VideoRenderMode.APIOnly;
                _video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                _video.audioOutputMode = VideoAudioOutputMode.Direct;
                if (_video.clip.audioTrackCount > AudioTrack)
                {
                    _video.controlledAudioTrackCount = AudioTrackCount;
                    _video.EnableAudioTrack(AudioTrack, true);
                    _video.SetDirectAudioVolume(AudioTrack, VolumeSettings.Get(VolumeSettings.Master));
                }
                _video.sendFrameReadyEvents = true;
                _video.Prepare();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                _introFinished = true;
            }

            while (CanContinue(cancellation) && !_introFinished && Time.realtimeSinceStartupAsDouble < _playbackDeadline)
                yield return null;
            if (CanContinue(cancellation) && !_introFinished)
                Debug.LogWarning("Restart intro timed out. Continuing to the level.", this);
            StopIntro();
        }

        private void StopIntro()
        {
            if (!_introActive) return;
            _introActive = false;
            _skip.Disable();
            if (_video != null)
            {
                _video.sendFrameReadyEvents = false;
                _video.Stop();
            }
            if (_introImage != null) _introImage.image = null;
            _introScreen?.AddToClassList(HiddenClass);
        }

        private void HideScreens()
        {
            _defeatScreen?.AddToClassList(HiddenClass);
            _introScreen?.AddToClassList(HiddenClass);
            _loadingScreen?.AddToClassList(HiddenClass);
        }

        private void RotateDie(double start) =>
            _loadingDie.SetAngle((float)(Time.realtimeSinceStartupAsDouble - start) * _configuration.LoadingDieDegreesPerSecond);

        private AsyncOperation LoadScene(int sceneIndex)
        {
            if (sceneIndex < 0) return null;
            try
            {
                return SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return null;
            }
        }
        #endregion

        #region Event Handlers
        private void OnSkip(InputAction.CallbackContext _) => _introFinished = true;

        private void OnPrepared(VideoPlayer player)
        {
            if (_introActive && !_introFinished) player.Play();
        }

        private void OnFrame(VideoPlayer player, long _)
        {
            if (!_introActive || _introFinished || _frameShown) return;
            _frameShown = true;
            _introImage.image = player.texture;
            player.sendFrameReadyEvents = false;
            _playbackDeadline = Time.realtimeSinceStartupAsDouble + player.clip.length + _configuration.IntroStartupTimeout;
        }

        private void OnVideoEnded(VideoPlayer _) => _introFinished = true;

        private void OnVideoError(VideoPlayer _, string message)
        {
            if (!_introActive) return;
            Debug.LogWarning($"Restart intro: {message}", this);
            _introFinished = true;
        }
        #endregion
    }
}
