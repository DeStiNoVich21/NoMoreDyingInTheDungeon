using Game.Gameplay.Rollback;
using Game.Level;
using UnityEngine;

namespace Game.Audio
{
    public sealed class LevelMusicController : MonoBehaviour
    {
        #region Variables & Serialized Fields
        private const float DecibelsPerAmplitudeDecade = 20f;
        [SerializeField] private LevelMusicConfiguration _configuration;
        [SerializeField] private AudioSource _source;
        [SerializeField] private LevelCountdown _countdown;
        [SerializeField] private RollbackService _rollback;
        [SerializeField] private LevelFinishMenu _finishMenu;
        private AudioClip _selectedTrack;
        private bool _savingThrowActive;
        private bool _endingShown;
        private bool _runDefeated;
        private float _gainDb;
        private float _targetGainDb;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            bool configured = _configuration != null && _source != null && _countdown != null &&
                _rollback != null && _finishMenu != null;
            Debug.Assert(configured, "Level music requires its configuration and Level Kit references.", this);
            if (!configured) enabled = false;
        }

        private void OnEnable()
        {
            _countdown.Go += BeginLevel;
            _rollback.RunDefeated += OnRunDefeated;
            _rollback.RunRestarted += OnRunRestarted;
            _rollback.DeathInterceptorChanged += OnDeathInterceptorChanged;
            _finishMenu.EndingShown += OnEndingShown;
        }

        private void Start()
        {
            AudioManager audio = AudioManager.Instance;
            if (_source.outputAudioMixerGroup == null) _source.outputAudioMixerGroup = audio.MusicGroup;
        }

        private void Update()
        {
            if (_selectedTrack == null || _endingShown || _runDefeated || Mathf.Approximately(_gainDb, _targetGainDb)) return;
            float seconds = _savingThrowActive ? _configuration.DuckInSeconds : _configuration.DuckOutSeconds;
            float step = -_configuration.SavingThrowDuckDb * Time.unscaledDeltaTime / seconds;
            ApplyGain(Mathf.MoveTowards(_gainDb, _targetGainDb, step));
        }

        private void OnDisable()
        {
            if (_countdown != null) _countdown.Go -= BeginLevel;
            if (_rollback != null)
            {
                _rollback.RunDefeated -= OnRunDefeated;
                _rollback.RunRestarted -= OnRunRestarted;
                _rollback.DeathInterceptorChanged -= OnDeathInterceptorChanged;
            }
            if (_finishMenu != null) _finishMenu.EndingShown -= OnEndingShown;
            if (_source != null) _source.Stop();
        }
        #endregion

        #region Public API
        [ContextMenu("Music/Start Level Music")]
        public void BeginLevel()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _endingShown || _runDefeated || _selectedTrack != null) return;
            _selectedTrack = _configuration.ChooseTrack();
            if (_selectedTrack == null)
            {
                Debug.LogWarning("Level music has no playable track.", this);
                return;
            }

            _source.clip = _selectedTrack;
            _source.loop = true;
            ResetGain();
            _source.Play();
        }
        #endregion

        #region Private Logic Methods
        private void ResetGain()
        {
            _savingThrowActive = false;
            _targetGainDb = _configuration.NormalGainDb;
            ApplyGain(_targetGainDb);
        }

        private void ApplyGain(float gainDb)
        {
            _gainDb = gainDb;
            _source.volume = Mathf.Pow(10f, gainDb / DecibelsPerAmplitudeDecade);
        }
        #endregion

        #region Event Handlers
        private void OnDeathInterceptorChanged(IDeathInterceptor interceptor, bool active)
        {
            if (_endingShown || interceptor is not SavingThrow) return;
            _savingThrowActive = active;
            _targetGainDb = _configuration.NormalGainDb + (active ? _configuration.SavingThrowDuckDb : 0f);
        }

        private void OnRunDefeated()
        {
            _runDefeated = true;
            _source.Stop();
        }

        private void OnRunRestarted()
        {
            _runDefeated = false;
            if (_endingShown || _selectedTrack == null) return;
            _source.Stop();
            ResetGain();
            _source.Play();
        }

        private void OnEndingShown()
        {
            _endingShown = true;
            _source.Stop();
        }
        #endregion
    }
}
