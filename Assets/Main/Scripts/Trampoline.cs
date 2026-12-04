using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    public readonly struct TrampolineBounceEvent
    {
        public readonly Vector3 Point;
        public TrampolineBounceEvent(Vector3 point) => Point = point;
    }

    /// <summary>Launches the parkour controller when it reaches the top of the pad.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Trampoline : MonoBehaviour
    {
        #region Variables & Serialized Fields
        private const string BounceTriggerName = "Bounce";

        [Header("Bounce")]
        [SerializeField, Min(1f), Tooltip("Множитель скорости падения.")]
        private float _bounceMultiplier = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("Минимальная скорость отскока, ед./с.")]
        private float _minBounceSpeed = 12f;
        [SerializeField, Min(0.1f), Tooltip("Максимальная скорость отскока, ед./с.")]
        private float _maxBounceSpeed = 22f;
        [SerializeField, Min(1f), Tooltip("Множитель текущей горизонтальной скорости.")]
        private float _horizontalMultiplier = 1.05f;

        [Header("Animation")]
        [SerializeField, Tooltip("Необязательный Animator модели. У обычного батута можно оставить пустым.")]
        private Animator _animator;

        private BoxCollider _surface;
        private int _bounceTriggerId;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            _surface = GetComponent<BoxCollider>();
            _bounceTriggerId = Animator.StringToHash(BounceTriggerName);
            Debug.Assert(_surface != null, "Trampoline requires a surface collider.", this);
            if (_animator != null)
                Debug.Assert(_animator.runtimeAnimatorController != null, "Trampoline Animator requires a controller.", this);
        }
        #endregion

        #region Public API
        internal void Bounce(Movement movement)
        {
            if (movement == null || !movement.TryBounce(
                    _bounceMultiplier,
                    _minBounceSpeed,
                    Mathf.Max(_minBounceSpeed, _maxBounceSpeed),
                    _horizontalMultiplier))
                return;

            PlayBounceAnimation();
            EventBus.Raise(new TrampolineBounceEvent(movement.transform.position));
        }

        public void PlayBounceAnimation()
        {
            if (_animator == null || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
                return;

            _animator.ResetTrigger(_bounceTriggerId);
            _animator.SetTrigger(_bounceTriggerId);
        }
        #endregion

        #region Private Logic Methods
        [ContextMenu("Preview Bounce Animation (Play Mode)")]
        private void PreviewBounceAnimation()
        {
            if (Application.isPlaying)
                PlayBounceAnimation();
        }
        #endregion

        #region Event Handlers
        private void OnTriggerEnter(Collider other)
        {
            if (other is CharacterController controller &&
                controller.bounds.min.y >= _surface.bounds.max.y - controller.skinWidth &&
                controller.TryGetComponent(out Movement movement))
            {
                Bounce(movement);
            }
        }
        #endregion
    }
}
