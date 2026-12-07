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
        [SerializeField] private LevelCountdown _countdown;
        [SerializeField] private RollbackService _rollback;
        private AudioTrack _track;
        private bool _savingThrowActive;
        private float _gainDb;
        private float _targetGainDb;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            bool configured = _configuration != null && _countdown != null && _rollback != null;
            Debug.Assert(configured, "Level music requires its configuration and Level Kit references.", this);
            if (!configured) enabled = false;
        }

        private void OnEnable()
        {
            _countdown.Go += BeginLevel;
            _rollback.RunRestarted += OnRunRestarted;
            _rollback.DeathInterceptorChanged += OnDeathInterceptorChanged;

            _track = AudioManager.Instance.GetChannel(AudioManager.LevelMusicChannel, false)?.ActiveTrack;
            if (_track != null) ResetGain();
        }

        private void Update()
        {
            if (_track == null || Mathf.Approximately(_gainDb, _targetGainDb)) return;
            float seconds = _savingThrowActive ? _configuration.DuckInSeconds : _configuration.DuckOutSeconds;
            float step = -_configuration.SavingThrowDuckDb * Time.unscaledDeltaTime / seconds;
            ApplyGain(Mathf.MoveTowards(_gainDb, _targetGainDb, step));
        }

        private void OnDisable()
        {
            if (_countdown != null) _countdown.Go -= BeginLevel;
            if (_rollback != null)
            {
                _rollback.RunRestarted -= OnRunRestarted;
                _rollback.DeathInterceptorChanged -= OnDeathInterceptorChanged;
            }
            if (_track != null) ResetGain();
        }
        #endregion

        #region Public API
        [ContextMenu("Music/Start Level Music")]
        public void BeginLevel()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _track != null) return;
            AudioClip clip = _configuration.ChooseTrack();
            if (clip == null)
            {
                Debug.LogWarning("Level music has no playable track.", this);
                return;
            }

            float volume = DbToVolume(_configuration.NormalGainDb);
            _track = AudioManager.Instance.PlayMusic(clip, AudioManager.LevelMusicChannel,
                startingVolume: volume, volumeCap: volume);
            ResetGain();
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
            _track.Volume = DbToVolume(gainDb);
        }

        private static float DbToVolume(float gainDb) => Mathf.Pow(10f, gainDb / DecibelsPerAmplitudeDecade);
        #endregion

        #region Event Handlers
        private void OnDeathInterceptorChanged(IDeathInterceptor interceptor, bool active)
        {
            if (interceptor is not SavingThrow) return;
            _savingThrowActive = active;
            _targetGainDb = _configuration.NormalGainDb + (active ? _configuration.SavingThrowDuckDb : 0f);
        }

        private void OnRunRestarted()
        {
            if (_track != null) ResetGain();
        }
        #endregion
    }
}
