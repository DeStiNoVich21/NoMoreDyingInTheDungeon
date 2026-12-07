using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>Saves linear 0..1 volumes to PlayerPrefs and applies them to the mixer's exposed parameters.</summary>
    public static class VolumeSettings
    {
        // Exposed parameter names in Resources/Audio/Main.mixer.
        public const string Master = "Master", Music = "Music", Sfx = "SFX";

        public static float Get(string parameter) =>
            PlayerPrefs.GetFloat(parameter, parameter == Master ? 1f : 0.5f);

        public static void Set(string parameter, float volume)
        {
            volume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(parameter, volume);
            AudioManager audio = AudioManager.Instance;
            Apply(audio.Mixer, parameter, volume, parameter == Music ? audio.MusicDuckDb : 0f);
        }

        internal static void ApplySaved(AudioMixer mixer, float musicDuckDb)
        {
            if (!mixer) return;
            Apply(mixer, Master, Get(Master));
            ApplyMusic(mixer, musicDuckDb);
            Apply(mixer, Sfx, Get(Sfx));
        }

        internal static void ApplyMusic(AudioMixer mixer, float duckDb) => Apply(mixer, Music, Get(Music), duckDb);

        private static void Apply(AudioMixer mixer, string parameter, float volume, float offsetDb = 0f)
        {
            if (!mixer) return;
            // Below -30 dB is inaudible in practice, so snap to silence.
            float db = volume > 0.0001f ? Mathf.Log10(volume) * 20f : -80f;
            mixer.SetFloat(parameter, db < -30f ? -80f : db + offsetDb);
        }
    }
}
