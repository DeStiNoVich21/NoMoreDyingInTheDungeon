using Game.Style;
using UnityEngine;

namespace Game.Audio
{
    public sealed class StyleRankAnnouncer : MonoBehaviour
    {
        #region Variables & Serialized Fields
        [Header("Rank Audio")]
        [SerializeField] private StyleRankAudioSettings _settings;
        [SerializeField] private AudioSource _source;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            Debug.Assert(_settings != null, "Style rank announcer requires audio settings.", this);
            Debug.Assert(_source != null, "Style rank announcer requires an authored AudioSource.", this);
            ApplyVolume();
        }

        private void OnEnable()
        {
            if (_settings != null)
                _settings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable()
        {
            if (_settings != null)
                _settings.Changed -= ApplyVolume;
            if (_source != null)
                _source.Stop();
        }
        #endregion

        #region Public API
        public bool Announce(StyleRankChangedEvent change)
        {
            if (_settings == null || _source == null || !isActiveAndEnabled ||
                !_settings.ShouldAnnounce(change.Rank, change.Previous))
                return false;

            _source.Stop();
            _source.clip = _settings.GetClip(change.Rank);
            ApplyVolume();
            _source.Play();
            return true;
        }
        #endregion

        #region Private Logic Methods
        private void ApplyVolume()
        {
            if (_source != null && _settings != null)
                _source.volume = _settings.Gain;
        }
        #endregion

        #region Event Handlers
        #endregion
    }
}
