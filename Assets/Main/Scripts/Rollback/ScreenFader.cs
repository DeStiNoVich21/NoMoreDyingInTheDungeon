using System.Collections;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Animates rollback overlay opacity using unscaled time.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ScreenFader : MonoBehaviour
    {
        private CanvasGroup _group;

        private void Awake() => _group = GetComponent<CanvasGroup>();

        internal void Clear() => _group.alpha = 0f;

        internal float Alpha
        {
            get => _group.alpha;
            set => _group.alpha = value;
        }

        internal IEnumerator Fade(float target, float duration)
        {
            float start = _group.alpha;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                _group.alpha = Mathf.Lerp(start, target, elapsed / duration);
                yield return null;
            }
            _group.alpha = target;
        }
    }
}
