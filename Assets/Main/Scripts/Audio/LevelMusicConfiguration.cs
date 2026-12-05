using UnityEngine;

namespace Game.Audio
{
    [CreateAssetMenu(menuName = "Game/Audio/Level Music Configuration")]
    public sealed class LevelMusicConfiguration : ScriptableObject
    {
        #region Variables & Serialized Fields
        [SerializeField] private AudioClip[] _tracks;
        [SerializeField, Range(-20f, 0f)] private float _normalGainDb = -3f;
        [SerializeField, Range(-60f, -1f)] private float _savingThrowDuckDb = -28f;
        [SerializeField, Min(0.01f)] private float _duckInSeconds = 0.22f;
        [SerializeField, Min(0.01f)] private float _duckOutSeconds = 0.55f;
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public float NormalGainDb => _normalGainDb;
        public float SavingThrowDuckDb => _savingThrowDuckDb;
        public float DuckInSeconds => _duckInSeconds;
        public float DuckOutSeconds => _duckOutSeconds;

        public AudioClip ChooseTrack()
        {
            if (_tracks == null || _tracks.Length == 0) return null;
            int start = Random.Range(0, _tracks.Length);
            for (int index = 0; index < _tracks.Length; index++)
            {
                AudioClip clip = _tracks[(start + index) % _tracks.Length];
                if (clip != null) return clip;
            }

            return null;
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
