using System;
using UnityEngine;

namespace Game.Core
{
    internal sealed class IntroPlaybackFrameRate : IDisposable
    {
        private const int SafeFrameRate = 60;
        private static int _activeScopes;
        private static int _previousTarget;
        private static int _previousVSync;
        private bool _disposed;

        private IntroPlaybackFrameRate() { }

        public static IntroPlaybackFrameRate Acquire()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) return null;

            // UUM-146047: VideoPlayer can stall on its first frame at high FPS in Unity 6000.3.16f1.
            if (_activeScopes++ == 0)
            {
                _previousTarget = Application.targetFrameRate;
                _previousVSync = QualitySettings.vSyncCount;
                int target = _previousVSync == 0 && _previousTarget > 0
                    ? Mathf.Min(_previousTarget, SafeFrameRate)
                    : SafeFrameRate;
                Application.targetFrameRate = target;
                QualitySettings.vSyncCount = 0;
            }

            return new IntroPlaybackFrameRate();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (--_activeScopes != 0) return;

            Application.targetFrameRate = _previousTarget;
            QualitySettings.vSyncCount = _previousVSync;
        }
    }
}
