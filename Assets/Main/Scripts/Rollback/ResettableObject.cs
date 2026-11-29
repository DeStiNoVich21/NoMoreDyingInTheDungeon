using UnityEngine;
using UnityEngine.Events;

namespace Game.Gameplay.Rollback
{
    /// <summary>Restores an authored object's transform, activity and optional health.</summary>
    public sealed class ResettableObject : MonoBehaviour, IResettable
    {
        [SerializeField, Tooltip("Дополнительная логика после восстановления объекта.")]
        private UnityEvent _onReset;

        private Vector3 _position;
        private Quaternion _rotation;
        private Vector3 _scale;
        private bool _active;
        private Rigidbody _body;
        private HealthComponent _health;
        private float _initialHealth;

        public int ResetOrder => -100;

        public void CaptureInitialState()
        {
            _position = transform.localPosition;
            _rotation = transform.localRotation;
            _scale = transform.localScale;
            _active = gameObject.activeSelf;
            TryGetComponent(out _body);
            TryGetComponent(out _health);
            if (_health) _initialHealth = _health.maxHealth;
        }

        public void ResetState()
        {
            transform.SetLocalPositionAndRotation(_position, _rotation);
            transform.localScale = _scale;
            if (_body && !_body.isKinematic)
            {
                _body.position = transform.position;
                _body.rotation = transform.rotation;
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            if (_health) _health.ApplyHealthValue(_initialHealth, Vector3.zero);
            gameObject.SetActive(_active);
            if (_active) _onReset?.Invoke();
        }
    }
}
