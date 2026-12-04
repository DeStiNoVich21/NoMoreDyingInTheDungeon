using System;
using System.Collections;
using UnityEngine;

namespace Game.Core
{
    /// <summary>Owns Time.timeScale: hit stop, slow motion and stacked freezes combine here.</summary>
    public static class TimeManager
    {
        /// <summary>Raised with the new effective time scale.</summary>
        public static event Action<float> TimeScaleChanged;

        private static Runner _runner;
        private static Coroutine _hitStop;
        private static float _defaultFixedDelta = -1f;
        private static float _hitStopScale = 1f;
        private static float _slowMotionScale = 1f;
        private static float _dramaScale = 1f;
        private static int _freezeCount;
        private static bool _locked;

        public static float TimeScale => Time.timeScale;
        public static bool IsFrozen => _freezeCount > 0;
        public static bool IsHitStopping => _hitStop != null;
        public static float ScaleWithoutHitStop => _freezeCount > 0 ? 0f : _slowMotionScale * _dramaScale;

        // Static state survives play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TimeScaleChanged = null;
            _runner = null;
            _hitStop = null;
            _hitStopScale = 1f;
            _slowMotionScale = 1f;
            _dramaScale = 1f;
            _freezeCount = 0;
            _locked = false;
            if (_defaultFixedDelta > 0f) Time.fixedDeltaTime = _defaultFixedDelta;
            Time.timeScale = 1f;
        }

        /// <summary>Slows time to <paramref name="scale"/> for <paramref name="duration"/> real seconds, then eases back.</summary>
        /// <remarks>Ignored while a locked hit stop is running; a new hit stop replaces the current one.</remarks>
        public static void HitStop(float duration, float scale = 0.05f, float recoverTime = 0.1f)
        {
            if (!_locked) RunHitStop(duration, scale, recoverTime);
        }

        /// <summary>Hit stop that cannot be interrupted by regular hit stops (deaths, finishers).</summary>
        public static void LockedHitStop(float duration, float scale = 0.05f, float recoverTime = 0.1f)
        {
            _locked = true;
            RunHitStop(duration, scale, recoverTime);
        }

        /// <summary>Cancels a non-locked hit stop immediately.</summary>
        public static void StopHitStop()
        {
            if (_locked) return;
            if (_hitStop != null && _runner) _runner.StopCoroutine(_hitStop);
            _hitStop = null;
            _hitStopScale = 1f;
            Apply();
        }

        /// <summary>Sets a persistent slow-motion factor (1 = normal) that multiplies with hit stop.</summary>
        public static void SetSlowMotion(float scale)
        {
            _slowMotionScale = Mathf.Clamp01(scale);
            Apply();
        }

        /// <summary>Scripted slowdown (death, respawn) that multiplies with hit stop and slow motion; 0 stops time.</summary>
        public static void SetDramaScale(float scale)
        {
            _dramaScale = Mathf.Clamp01(scale);
            Apply();
        }

        /// <summary>Stops time; calls are counted, each Freeze needs a matching Unfreeze.</summary>
        public static void Freeze()
        {
            _freezeCount++;
            Apply();
        }

        public static void Unfreeze()
        {
            _freezeCount = Mathf.Max(0, _freezeCount - 1);
            Apply();
        }

        private static void Apply()
        {
            if (_defaultFixedDelta < 0f) _defaultFixedDelta = Time.fixedDeltaTime;

            float scale = _freezeCount > 0 ? 0f : _hitStopScale * _slowMotionScale * _dramaScale;
            Time.timeScale = scale;
            // Keeps physics stepping smooth during slow motion.
            if (scale > 0f) Time.fixedDeltaTime = _defaultFixedDelta * scale;

            TimeScaleChanged?.Invoke(scale);
        }

        private static void RunHitStop(float duration, float scale, float recoverTime)
        {
            if (!_runner)
            {
                var go = new GameObject("[TimeManager]") { hideFlags = HideFlags.HideInHierarchy };
                UnityEngine.Object.DontDestroyOnLoad(go);
                _runner = go.AddComponent<Runner>();
            }

            if (_hitStop != null) _runner.StopCoroutine(_hitStop);
            _hitStop = _runner.StartCoroutine(HitStopRoutine(duration, Mathf.Clamp01(scale), recoverTime));
        }

        private static IEnumerator HitStopRoutine(float duration, float scale, float recoverTime)
        {
            _hitStopScale = scale;
            Apply();

            yield return new WaitForSecondsRealtime(duration);

            for (float t = 0f; t < 1f && recoverTime > 0f;)
            {
                t += Time.unscaledDeltaTime / recoverTime;
                _hitStopScale = Mathf.Lerp(scale, 1f, t);
                Apply();
                yield return null;
            }

            _hitStopScale = 1f;
            _hitStop = null;
            _locked = false;
            Apply();
        }

        private sealed class Runner : MonoBehaviour { }
    }
}
