using System;
using Game.Audio;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace Game.Core
{
    internal sealed class IntroVideoOutput : IDisposable
    {
        public enum State { Playing, Finished, Stalled }

        private const double StallTimeout = 2.0;
        private readonly VideoPlayer _player;
        private readonly Image _image;
        private RenderTexture _texture;
        private AudioSource _audio;
        private IntroFrameSequence _sequence;
        private IntroPlaybackFrameRate _frameRate;
        private readonly float _startupTimeout;
        private double _lastProgress;
        private long _lastFrame = -1;
        private bool _started;

        public IntroVideoOutput(VideoPlayer player, Image image, float startupTimeout)
        {
            _player = player;
            _image = image;
            _startupTimeout = startupTimeout;
        }

        public void Prepare()
        {
            try
            {
                _sequence = IntroFrameSequence.TryStart(_player.gameObject, _image);
                if (_sequence != null)
                {
                    Debug.Log("Intro: playing the frame archive and standalone soundtrack.", _player);
                    return;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Intro frame archive unavailable. Trying Unity VideoPlayer. {error.Message}", _player);
            }

            PrepareVideoPlayer();
        }

        private void PrepareVideoPlayer()
        {
            _lastProgress = Time.realtimeSinceStartupAsDouble;
            _frameRate = IntroPlaybackFrameRate.Acquire();
            _texture = new RenderTexture((int)_player.clip.width, (int)_player.clip.height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Intro video output",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            bool hasAudio = _player.clip.audioTrackCount > 0;
            if (hasAudio)
            {
                _audio = _player.gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f;
                _audio.ignoreListenerPause = true;
                _audio.mute = true;
                _audio.volume = VolumeSettings.Get(VolumeSettings.Master);
            }

            if (!_texture.Create()) throw new InvalidOperationException("Could not allocate the intro video surface.");

            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.targetTexture = _texture;
            _player.timeUpdateMode = _audio ? VideoTimeUpdateMode.DSPTime : VideoTimeUpdateMode.UnscaledGameTime;
            _player.isLooping = false;
            _player.audioOutputMode = _audio ? VideoAudioOutputMode.AudioSource : VideoAudioOutputMode.None;
            if (_audio)
            {
                _player.controlledAudioTrackCount = 1;
                _player.EnableAudioTrack(0, true);
                _player.SetTargetAudioSource(0, _audio);
            }

            _player.Prepare();
        }

        public State Update()
        {
            if (_sequence != null)
            {
                try
                {
                    return _sequence.UpdateAndCheckFinished() ? State.Finished : State.Playing;
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"Intro frame playback failed. Trying Unity VideoPlayer. {error.Message}", _player);
                    _sequence.Dispose();
                    _sequence = null;
                    try
                    {
                        PrepareVideoPlayer();
                    }
                    catch (Exception fallbackError)
                    {
                        Debug.LogException(fallbackError, _player);
                        return State.Stalled;
                    }
                }
            }

            double now = Time.realtimeSinceStartupAsDouble;
            long frame = _player.frame;
            if (frame > _lastFrame)
            {
                _lastFrame = frame;
                _lastProgress = now;
                if (!_started && frame > 0)
                {
                    _started = true;
                    _image.image = _texture;
                    if (_audio) _audio.mute = false;
                }
            }

            return now - _lastProgress >= (_started ? StallTimeout : _startupTimeout) ? State.Stalled : State.Playing;
        }

        public void Dispose()
        {
            _sequence?.Dispose();
            _sequence = null;
            try
            {
                if (_audio) _audio.mute = true;
                if (_player && _texture)
                {
                    _player.Stop();
                    if (_audio) _player.SetTargetAudioSource(0, null);
                    _player.targetTexture = null;
                }
            }
            finally
            {
                _frameRate?.Dispose();
                _frameRate = null;
                _image.image = null;
                if (_audio) Object.Destroy(_audio);
                if (_texture) Object.Destroy(_texture);
            }
        }
    }
}
