using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>A looping music source owned by an <see cref="AudioChannel"/>.</summary>
    public sealed class AudioTrack
    {
        private readonly AudioSource _source;
        private readonly float _basePitch;

        public AudioClip Clip { get; }
        public float VolumeCap { get; }
        public bool IsPlaying => _source && _source.isPlaying;

        public float Volume
        {
            get => _source ? _source.volume : 0f;
            set { if (_source) _source.volume = value; }
        }

        internal AudioTrack(AudioClip clip, bool loop, float startingVolume, float volumeCap, float pitch,
            Transform parent, AudioMixerGroup group)
        {
            Clip = clip;
            VolumeCap = volumeCap;
            _basePitch = pitch;

            var go = new GameObject($"Track - [{clip.name}]");
            go.transform.SetParent(parent);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.ignoreListenerPause = true;
            _source.clip = clip;
            _source.loop = loop;
            _source.volume = startingVolume;
            _source.pitch = pitch;
            _source.outputAudioMixerGroup = group;
        }

        public void Play() => _source.Play();
        public void Pause() => _source.Pause();
        public void UnPause() => _source.UnPause();

        internal void SetTimeScale(float scale)
        {
            if (_source) _source.pitch = _basePitch * scale;
        }

        internal void Dispose()
        {
            if (_source) Object.Destroy(_source.gameObject);
        }
    }
}
