using System;

namespace Game.UI
{
    public sealed class MenuFlightState
    {
        #region Variables & Serialized Fields
        private const float CompleteProgress = 1f;
        private float _elapsed;
        public bool IsRunning { get; private set; }
        public float Progress { get; private set; }
        public bool IsComplete => IsRunning && Progress >= CompleteProgress;
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public bool TryBegin()
        {
            if (IsRunning) return false;
            IsRunning = true;
            return true;
        }

        public void Advance(float deltaTime, float duration)
        {
            if (!IsRunning || IsComplete) return;
            _elapsed += Math.Max(0f, deltaTime);
            Progress = duration > 0f ? Math.Min(CompleteProgress, _elapsed / duration) : CompleteProgress;
        }

        public void Reset()
        {
            _elapsed = 0f;
            Progress = 0f;
            IsRunning = false;
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
