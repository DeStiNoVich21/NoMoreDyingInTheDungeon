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
        [Header("Bounce")]
        [SerializeField, Min(1f), Tooltip("Множитель скорости падения.")]
        private float _bounceMultiplier = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("Минимальная скорость отскока, ед./с.")]
        private float _minBounceSpeed = 12f;
        [SerializeField, Min(0.1f), Tooltip("Максимальная скорость отскока, ед./с.")]
        private float _maxBounceSpeed = 22f;
        [SerializeField, Min(1f), Tooltip("Множитель текущей горизонтальной скорости.")]
        private float _horizontalMultiplier = 1.05f;

        private BoxCollider _surface;

        private void Awake()
        {
            _surface = GetComponent<BoxCollider>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other is CharacterController controller &&
                controller.bounds.min.y >= _surface.bounds.max.y - controller.skinWidth &&
                controller.TryGetComponent(out Movement movement))
            {
                Bounce(movement);
            }
        }

        /// <summary>Applies this pad's bounce settings to the player.</summary>
        internal void Bounce(Movement movement)
        {
            movement.TryBounce(
                _bounceMultiplier,
                _minBounceSpeed,
                Mathf.Max(_minBounceSpeed, _maxBounceSpeed),
                _horizontalMultiplier);
            EventBus.Raise(new TrampolineBounceEvent(movement.transform.position));
        }
    }
}
