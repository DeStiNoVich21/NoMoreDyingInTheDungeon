using System;
using System.IO;
using Game.Audio;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Game.Core
{
    internal sealed class IntroFrameSequence : IDisposable
    {
        private const uint ArchiveMagic = 0x31524649; // IFR1
        private const int MaxFrameBytes = 512 * 1024;
        private readonly BinaryReader _reader;
        private readonly Image _image;
        private readonly AudioSource _audio;
        private readonly Texture2D _texture;
        private readonly uint[] _offsets;
        private readonly int[] _lengths;
        private readonly int _frameRate;
        private readonly double _startTime;
        private int _frameIndex = -1;

        public static IntroFrameSequence TryStart(GameObject owner, Image image)
        {
            RuntimePlatform platform = Application.platform;
            if (platform != RuntimePlatform.WindowsPlayer && platform != RuntimePlatform.WindowsEditor)
                return null;

            string path = Path.Combine(Application.streamingAssetsPath, "Intro", "FantasyIntro.frames");
            if (!File.Exists(path)) return null;

            AudioClip clip = Resources.Load<AudioClip>("Audio/FantasyIntroAudio");
            if (!clip) throw new InvalidDataException("The intro soundtrack is missing.");

            return new IntroFrameSequence(owner, image, path, clip);
        }

        private IntroFrameSequence(GameObject owner, Image image, string path, AudioClip clip)
        {
            _image = image;
            _reader = new BinaryReader(File.OpenRead(path));
            try
            {
                if (_reader.ReadUInt32() != ArchiveMagic) throw new InvalidDataException("Unrecognized intro archive.");
                _frameRate = _reader.ReadInt32();
                int count = _reader.ReadInt32();
                _reader.ReadInt32(); // Reserved.
                if (_frameRate is < 1 or > 60 || count is < 1 or > 10000)
                    throw new InvalidDataException("Invalid intro timing.");

                _offsets = new uint[count];
                _lengths = new int[count];
                long end = 16L + count * 8L;
                for (int index = 0; index < count; index++)
                {
                    uint offset = _reader.ReadUInt32();
                    int length = _reader.ReadInt32();
                    if (offset != end || length is < 1 or > MaxFrameBytes)
                        throw new InvalidDataException("Invalid intro frame address.");

                    _offsets[index] = offset;
                    _lengths[index] = length;
                    end += length;
                }

                if (end != _reader.BaseStream.Length)
                    throw new InvalidDataException("The intro frame archive is incomplete.");

                _texture = new Texture2D(2, 2, TextureFormat.RGB24, false)
                {
                    name = "Intro frame sequence",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                ShowFrame(0);
                _image.image = _texture;

                _audio = owner.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f;
                _audio.ignoreListenerPause = true;
                _audio.volume = VolumeSettings.Get(VolumeSettings.Master);
                _audio.clip = clip;
                const double audioLeadIn = 0.12;
                _startTime = Time.realtimeSinceStartupAsDouble + audioLeadIn;
                _audio.PlayScheduled(AudioSettings.dspTime + audioLeadIn);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public bool UpdateAndCheckFinished()
        {
            double elapsed = Math.Max(0.0, Time.realtimeSinceStartupAsDouble - _startTime);
            int index = (int)(elapsed * _frameRate);
            if (index >= _offsets.Length) return true;
            if (index != _frameIndex) ShowFrame(index);
            return false;
        }

        private void ShowFrame(int index)
        {
            _reader.BaseStream.Position = _offsets[index];
            byte[] bytes = _reader.ReadBytes(_lengths[index]);
            if (bytes.Length != _lengths[index] || !_texture.LoadImage(bytes))
                throw new InvalidDataException($"Could not decode intro frame {index}.");

            _frameIndex = index;
        }

        public void Dispose()
        {
            _reader.Dispose();
            if (_audio)
            {
                _audio.Stop();
                Object.Destroy(_audio);
            }
            if (_texture)
            {
                if (_image.image == _texture) _image.image = null;
                Object.Destroy(_texture);
            }
        }
    }
}
