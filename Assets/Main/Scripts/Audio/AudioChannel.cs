using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>One music layer: the active track fades in while every other track fades out and is destroyed.</summary>
    public sealed class AudioChannel
    {
        public int Index { get; }
        public AudioTrack ActiveTrack { get; private set; }

        private readonly AudioManager _owner;
        private readonly Transform _container;
        private readonly List<AudioTrack> _tracks = new();
        private Coroutine _leveling;
        private float _timeScale = 1f;

        internal AudioChannel(int index, AudioManager owner)
        {
            Index = index;
            _owner = owner;
            _container = new GameObject($"Channel - [{index}]").transform;
            _container.SetParent(owner.transform);
        }

        internal AudioTrack PlayTrack(AudioClip clip, bool loop, float startingVolume, float volumeCap, float pitch,
            AudioMixerGroup group)
        {
            AudioTrack track = _tracks.Find(t => t.Clip == clip);
            if (track == null)
            {
                track = new AudioTrack(clip, loop, startingVolume, volumeCap, pitch, _container, group);
                track.SetTimeScale(_timeScale);
                _tracks.Add(track);
            }

            if (!track.IsPlaying) track.Play();
            ActiveTrack = track;
            StartLeveling();
            return track;
        }

        /// <summary>Fades out the active track, or destroys it right away.</summary>
        public void StopTrack(bool immediate = false)
        {
            if (ActiveTrack == null) return;

            if (immediate) Destroy(ActiveTrack);
            ActiveTrack = null;
            StartLeveling();
        }

        internal void SetTimeScale(float scale)
        {
            _timeScale = scale;
            foreach (AudioTrack track in _tracks)
                track.SetTimeScale(scale);
        }

        private void StartLeveling()
        {
            if (_tracks.Count == 0 || (_tracks.Count == 1 && ActiveTrack != null &&
                Mathf.Approximately(ActiveTrack.Volume, ActiveTrack.VolumeCap))) return;

            _leveling ??= _owner.StartCoroutine(Leveling());
        }

        private IEnumerator Leveling()
        {
            while (_tracks.Count > 1 || (_tracks.Count == 1 &&
                       (ActiveTrack == null || !Mathf.Approximately(ActiveTrack.Volume, ActiveTrack.VolumeCap))))
            {
                // Unscaled so music still fades while the game is frozen.
                float step = AudioManager.TrackTransitionSpeed * Time.unscaledDeltaTime;
                for (int i = _tracks.Count - 1; i >= 0; i--)
                {
                    AudioTrack track = _tracks[i];
                    float target = track == ActiveTrack ? track.VolumeCap : 0f;
                    track.Volume = Mathf.MoveTowards(track.Volume, target, step);

                    if (track != ActiveTrack && track.Volume <= 0f)
                        Destroy(track);
                }

                yield return null;
            }

            _leveling = null;
        }

        private void Destroy(AudioTrack track)
        {
            _tracks.Remove(track);
            track.Dispose();
        }
    }
}
