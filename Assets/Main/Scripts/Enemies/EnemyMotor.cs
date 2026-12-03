using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class EnemyMotor : MonoBehaviour, IKnockbackReceiver
    {
        [SerializeField, Min(0f)] private float _speed = 3.5f;
        [SerializeField, Min(0f), Tooltip("Как быстро набирает и гасит скорость, ед./с за секунду.")]
        private float _acceleration = 20f;
        [SerializeField, Min(0f), Tooltip("Скорость поворота, град./с.")]
        private float _turnSpeed = 540f;
        [SerializeField, Tooltip("Летает: без гравитации, двигается и по вертикали.")]
        private bool _flying;
        [SerializeField, Min(0f)] private float _gravity = 25f;
        [SerializeField, Range(0f, 1f), Tooltip("Насколько тяжёлый: 0 — отлетает целиком, 1 — не двигается.")]
        private float _knockbackResistance;
        [SerializeField, Min(0f), Tooltip("Как быстро гаснет отбрасывание, ед./с за секунду.")]
        private float _knockbackFriction = 14f;

        private CharacterController _controller;
        private Vector3 _velocity;
        private Vector3 _knockback;
        private float _vertical;
        private Vector3 _desired;
        private float _speedScale = 1f;
        private Vector3 _lookPoint;
        private bool _hasLookPoint;

        public bool Flying => _flying;
        public float Speed => _speed;
        public Vector3 Velocity => _velocity + _knockback + Vector3.up * _vertical;
        public bool IsGrounded => _controller && _controller.isGrounded;

        private void Awake() => _controller = GetComponent<CharacterController>();

        public void Move(Vector3 direction, float speedScale = 1f)
        {
            if (!_flying) direction.y = 0f;
            _desired = Vector3.ClampMagnitude(direction, 1f);
            _speedScale = Mathf.Max(0f, speedScale);
        }

        public void Stop() => _desired = Vector3.zero;

        public void LookAt(Vector3 point)
        {
            _lookPoint = point;
            _hasLookPoint = true;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _controller.enabled = wasEnabled;
            _velocity = Vector3.zero;
            _knockback = Vector3.zero;
            _vertical = 0f;
            _desired = Vector3.zero;
        }

        public void ApplyKnockback(Vector3 velocity)
        {
            velocity *= 1f - _knockbackResistance;
            if (!_flying)
            {
                if (velocity.y > 0f) _vertical = Mathf.Max(_vertical, 0f) + velocity.y;
                velocity.y = 0f;
            }

            _knockback += velocity;
        }

        private void Update()
        {
            if (!_controller.enabled) return;
            float dt = Time.deltaTime;

            Vector3 target = _desired * (_speed * _speedScale);
            _velocity = Vector3.MoveTowards(_velocity, target, _acceleration * dt);

            if (_flying) _vertical = 0f;
            else if (_controller.isGrounded && _vertical < 0f) _vertical = -2f;
            else _vertical -= _gravity * dt;

            _controller.Move((_velocity + _knockback + Vector3.up * _vertical) * dt);
            _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, _knockbackFriction * dt);

            Turn(dt);
        }

        private void Turn(float dt)
        {
            Vector3 face = _hasLookPoint ? _lookPoint - transform.position : _velocity;
            _hasLookPoint = false;
            face.y = 0f;
            if (face.sqrMagnitude < 0.0001f) return;

            Quaternion goal = Quaternion.LookRotation(face);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, _turnSpeed * dt);
        }
    }
}
