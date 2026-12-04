using System;
using UnityEngine;

namespace Game.Audio
{
    [CreateAssetMenu(fileName = "StyleRankAudio", menuName = "Game/Audio/Style Rank Audio")]
    public sealed class StyleRankAudioSettings : ScriptableObject
    {
        #region Variables & Serialized Fields
        private const float MinimumDecibels = -80f;
        private const float MaximumDecibels = 0f;
        private const float DecibelsToGain = 0.05f;

        private enum StyleRank
        {
            Dull, Cunning, Bold, Arcane, Spectacular, Spellbound, SungByBards
        }

        [Header("Rank Voices")]
        [SerializeField] private AudioClip _dull;
        [SerializeField] private AudioClip _cunning;
        [SerializeField] private AudioClip _bold;
        [SerializeField] private AudioClip _arcane;
        [SerializeField] private AudioClip _spectacular;
        [SerializeField] private AudioClip _spellbound;
        [SerializeField] private AudioClip _sungByBards;

        [Header("Common Volume")]
        [SerializeField, Range(MinimumDecibels, MaximumDecibels), Tooltip("Общая громкость всех рангов. -80 dB выключает озвучку.")]
        private float _volumeDecibels = -6f;

        [Header("Playback")]
        [SerializeField, Tooltip("Озвучивать также понижения ранга, включая возврат к Dull.")]
        private bool _announceRankDrops = true;

        public event Action Changed;
        #endregion

        #region Unity Lifecycle
        private void OnValidate()
        {
            _volumeDecibels = Mathf.Clamp(_volumeDecibels, MinimumDecibels, MaximumDecibels);
            Changed?.Invoke();
        }
        #endregion

        #region Public API
        public float Gain => _volumeDecibels <= MinimumDecibels ? 0f : Mathf.Pow(10f, _volumeDecibels * DecibelsToGain);

        public AudioClip GetClip(int rank) => (StyleRank)rank switch
        {
            StyleRank.Dull => _dull,
            StyleRank.Cunning => _cunning,
            StyleRank.Bold => _bold,
            StyleRank.Arcane => _arcane,
            StyleRank.Spectacular => _spectacular,
            StyleRank.Spellbound => _spellbound,
            StyleRank.SungByBards => _sungByBards,
            _ => null
        };

        public bool ShouldAnnounce(int rank, int previous) =>
            rank != previous && (rank > previous || _announceRankDrops) && GetClip(rank) != null;

        public void SetVolumeDecibels(float decibels)
        {
            _volumeDecibels = Mathf.Clamp(decibels, MinimumDecibels, MaximumDecibels);
            Changed?.Invoke();
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
