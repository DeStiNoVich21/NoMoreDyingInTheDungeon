using UnityEngine;

namespace Game.UI
{
    public static class MenuCameraMotion
    {
        #region Variables & Serialized Fields
        private const float SeedX = 13.7f;
        private const float SeedY = 73.1f;
        private const float SeedZ = 119.3f;
        private const float SignedRange = 2f;
        private const float Center = 1f;
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static Vector3 Sample(float elapsed, float frequency)
        {
            float time = elapsed * frequency;
            return new Vector3(
                Mathf.PerlinNoise(time, SeedX) * SignedRange - Center,
                Mathf.PerlinNoise(time, SeedY) * SignedRange - Center,
                Mathf.PerlinNoise(time, SeedZ) * SignedRange - Center);
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
