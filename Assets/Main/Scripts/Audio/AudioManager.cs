using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>Pooled sound effects, EventSound playback and cross-faded music channels.</summary>
    /// <remarks>Created on first access; routes through Resources/Audio/Main.mixer when present.</remarks>
    public sealed class AudioManager : MonoBehaviour
    {
        public const int LevelMusicChannel = 1;
        public const float TrackTransitionSpeed = 1f;
        private const float PauseMusicDuckDb = -5f;
        private const float MusicDuckSpeed = 25f;
        private const string MixerPath = "Audio/Main";

        private sealed class ActiveSound
        {
            public AudioSource Source;
            public float BasePitch;
            public bool FollowTime;
        }

        private static AudioManager _instance;

        public static AudioManager Instance
        {
            get
            {
                if (!_instance) Create();
                return _instance;
            }
        }

        [SerializeField, Min(1)] private int _initialPoolSize = 16;
        [SerializeField, Tooltip("Замедлять музыку вместе со временем (хитстоп, слоумо).")]
        private bool _pitchMusicWithTime;

        public AudioMixer Mixer { get; private set; }
        public AudioMixerGroup MusicGroup { get; private set; }
        public AudioMixerGroup SfxGroup { get; private set; }
        public AudioMixerGroup VoicesGroup { get; private set; }

        private readonly Dictionary<int, AudioChannel> _channels = new();
        private readonly Queue<AudioSource> _pool = new();
        private readonly List<ActiveSound> _active = new();
        private Transform _sfxRoot;
        private int _musicPauseCount;
        internal float MusicDuckDb { get; private set; }
        private float _timeScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private static void Create()
        {
            var go = new GameObject("[AudioManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (_instance && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            Mixer = Resources.Load<AudioMixer>(MixerPath);
            if (Mixer)
            {
                MusicGroup = FindGroup("Music");
                SfxGroup = FindGroup("SFX");
                VoicesGroup = FindGroup("Voices");
            }

            _sfxRoot = new GameObject("SFX").transform;
            _sfxRoot.SetParent(transform);
            for (int i = 0; i < _initialPoolSize; i++)
                _pool.Enqueue(CreateSource());

            _timeScale = TimeManager.ScaleWithoutHitStop;
            TimeManager.TimeScaleChanged += OnTimeScaleChanged;
        }

        // AudioMixer.SetFloat is ignored in Awake, so saved volumes are applied here.
        private void Start() => VolumeSettings.ApplySaved(Mixer, MusicDuckDb);

        private void OnDestroy()
        {
            TimeManager.TimeScaleChanged -= OnTimeScaleChanged;
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            float target = _musicPauseCount > 0 ? PauseMusicDuckDb : 0f;
            if (!Mathf.Approximately(MusicDuckDb, target))
            {
                MusicDuckDb = Mathf.MoveTowards(MusicDuckDb, target, MusicDuckSpeed * Time.unscaledDeltaTime);
                VolumeSettings.ApplyMusic(Mixer, MusicDuckDb);
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                AudioSource source = _active[i].Source;
                // Sources at pitch 0 (frozen time) still report isPlaying.
                if (!source || (!source.loop && !source.isPlaying))
                    Release(i);
            }
        }

        #region Sound effects

        /// <summary>Plays an EventSound as 2D (UI, player's own sounds).</summary>
        public AudioSource Play(EventSound sound, params ISoundData[] data) =>
            sound ? Play(new EventSoundInstance(sound, data), null) : null;

        /// <summary>Plays an EventSound at a world position using its spatial settings.</summary>
        public AudioSource PlayAt(EventSound sound, Vector3 position, params ISoundData[] data) =>
            sound ? Play(new EventSoundInstance(sound, data), position) : null;

        /// <summary>Plays a prepared instance; null position forces 2D playback.</summary>
        public AudioSource Play(EventSoundInstance sound, Vector3? position)
        {
            if (sound.Init() == null)
                return null;

            AudioSource source = Acquire(sound.mixer ? sound.mixer : SfxGroup, sound.pitch, !sound.ignoreTimeScale);
            source.clip = sound.clip;
            source.volume = sound.volume;
            source.loop = false;

            if (position.HasValue)
            {
                source.transform.position = position.Value;
                source.spatialBlend = sound.spatialBlend;
                source.minDistance = sound.minDistance;
                source.maxDistance = sound.maxDistance;
                source.rolloffMode = sound.rolloffMode;
            }

            source.Play();
            return source;
        }

        /// <summary>Plays a raw clip as 2D.</summary>
        public AudioSource PlaySfx(AudioClip clip, float volume = 1f, float pitch = 1f, bool loop = false,
            AudioMixerGroup group = null)
        {
            if (!clip) return null;

            AudioSource source = Acquire(group ? group : SfxGroup, pitch, true);
            source.clip = clip;
            source.volume = volume;
            source.loop = loop;
            source.Play();
            return source;
        }

        /// <summary>Plays a raw clip as fully 3D at a world position.</summary>
        public AudioSource PlaySfxAt(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f,
            float maxDistance = 30f)
        {
            AudioSource source = PlaySfx(clip, volume, pitch);
            if (!source) return null;

            source.transform.position = position;
            source.spatialBlend = 1f;
            source.maxDistance = maxDistance;
            return source;
        }

        /// <summary>Stops a source returned by one of the play methods.</summary>
        public void Stop(AudioSource source)
        {
            int index = _active.FindIndex(a => a.Source == source);
            if (index >= 0) Release(index);
        }

        public void StopAllSfx()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                Release(i);
        }

        private AudioSource Acquire(AudioMixerGroup group, float pitch, bool followTime)
        {
            AudioSource source = _pool.Count > 0 ? _pool.Dequeue() : CreateSource();
            source.gameObject.SetActive(true);
            source.transform.localPosition = Vector3.zero;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = 0f;
            source.pitch = pitch * (followTime ? _timeScale : 1f);

            _active.Add(new ActiveSound { Source = source, BasePitch = pitch, FollowTime = followTime });
            return source;
        }

        private void Release(int index)
        {
            AudioSource source = _active[index].Source;
            _active.RemoveAt(index);
            if (!source) return;

            source.Stop();
            source.clip = null;
            source.loop = false;
            source.gameObject.SetActive(false);
            _pool.Enqueue(source);
        }

        private AudioSource CreateSource()
        {
            var go = new GameObject("SFX_Pooled");
            go.transform.SetParent(_sfxRoot);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            go.SetActive(false);
            return source;
        }

        #endregion

        #region Music

        /// <summary>Cross-fades the channel to this clip; replaying the active clip keeps it running.</summary>
        public AudioTrack PlayMusic(AudioClip clip, int channel = 0, bool loop = true, float startingVolume = 0f,
            float volumeCap = 1f, float pitch = 1f)
        {
            if (!clip) return null;
            return GetChannel(channel, true).PlayTrack(clip, loop, startingVolume, volumeCap, pitch, MusicGroup);
        }

        /// <summary>Fades out the channel's active track.</summary>
        public void StopMusic(int channel = 0, bool immediate = false) =>
            GetChannel(channel, false)?.StopTrack(immediate);

        internal static void SetMusicPaused(bool paused)
        {
            AudioManager manager = paused ? Instance : _instance;
            if (!manager) return;

            manager._musicPauseCount = Mathf.Max(0, manager._musicPauseCount + (paused ? 1 : -1));
            manager.UpdateMusicPitch();
        }

        public AudioChannel GetChannel(int index, bool create)
        {
            if (_channels.TryGetValue(index, out AudioChannel channel) || !create)
                return channel;

            channel = new AudioChannel(index, this);
            if (_pitchMusicWithTime) channel.SetTimeScale(MusicTimeScale);
            _channels.Add(index, channel);
            return channel;
        }

        #endregion

        private void OnTimeScaleChanged(float _)
        {
            float scale = TimeManager.ScaleWithoutHitStop;
            _timeScale = scale;
            foreach (ActiveSound sound in _active)
                if (sound.Source && sound.FollowTime)
                    sound.Source.pitch = sound.BasePitch * scale;

            UpdateMusicPitch();
        }

        private float MusicTimeScale => _musicPauseCount > 0 ? 1f : _timeScale;

        private void UpdateMusicPitch()
        {
            if (!_pitchMusicWithTime) return;
            foreach (AudioChannel channel in _channels.Values)
                channel.SetTimeScale(MusicTimeScale);
        }

        private AudioMixerGroup FindGroup(string groupName)
        {
            AudioMixerGroup[] groups = Mixer.FindMatchingGroups(groupName);
            return groups.Length > 0 ? groups[0] : null;
        }
    }
}
