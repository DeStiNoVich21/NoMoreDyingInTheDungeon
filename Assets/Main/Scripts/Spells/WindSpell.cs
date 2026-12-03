using Game.Gameplay;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>
    /// Ветер. Заговор — быстрые порывы, рикошетят от стен. Заклинание — мгновенный дэш по взгляду.
    /// Пока дэш идёт, скорость держится, гравитации нет. Врезался в стену на скорости — Ricochet отбивает и дэш заканчивается.
    /// </summary>
    public sealed class WindSpell : BasicSpell
    {
        [Header("Дэш")]
        [SerializeField, Min(0f), Tooltip("Скорость дэша, ед./с. Горизонталь всё равно ограничена Movement.maxHorizontalSpeed.")]
        private float _dashSpeed = 24f;
        [SerializeField, Min(0.01f), Tooltip("Сколько держим скорость дэша, сек.")]
        private float _dashTime = 0.16f;
        [SerializeField, Range(0f, 89f), Tooltip("Максимальный наклон дэша вверх/вниз от горизонта.")]
        private float _maxPitch = 35f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля скорости дэша, что остаётся после него.")]
        private float _exitSpeed = 0.75f;
        [SerializeField, Tooltip("Дэш по направлению ввода (WASD), если он есть; иначе по взгляду.")]
        private bool _useMoveInput = false;

        [Header("Заряд рикошета")]
        [SerializeField, Min(1f), Tooltip("Во сколько раз сильнее рикошет, если дэш врежется в стену. 1 — без заряда.")]
        private float _ricochetBoost = 1.5f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после начала дэша заряд живёт. Не врезался — сгорел.")]
        private float _ricochetBoostTime = 0.4f;
        [SerializeField, Min(0f), Tooltip("Доп. скорость вверх при отскоке от стены после дэша, ед./с: отскок уходит назад и вверх, набираем высоту.")]
        private float _ricochetLift = 8f;

        private Vector3 _direction;
        private float _timeLeft;
        private Ricochet _ricochet;

        public bool IsDashing => _timeLeft > 0f;

        private void Start()
        {
            _ricochet = System ? System.Ricochet : null;
            if (_ricochet) _ricochet.Ricocheted += OnRicochet;
        }

        private void OnDestroy()
        {
            if (_ricochet) _ricochet.Ricocheted -= OnRicochet;
        }

        protected override void CastSpell()
        {
            _direction = GetDirection();
            _timeLeft = _dashTime;
            System.Movement.SetVelocity(_direction * _dashSpeed);
            if (_ricochet) _ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime, lift: _ricochetLift);
        }

        private void LateUpdate()
        {
            if (!IsDashing) return;
            if (System.Movement.Frozen)
            {
                Interrupt();
                return;
            }

            _timeLeft -= Time.deltaTime;
            if (_timeLeft > 0f)
            {
                System.Movement.SetVelocity(_direction * _dashSpeed);
                return;
            }

            _timeLeft = 0f;
            System.Movement.SetVelocity(_direction * (_dashSpeed * _exitSpeed));
        }

        public override void Interrupt() => _timeLeft = 0f;

        // Рикошет уже выставил новую скорость — не перебиваем её дэшем.
        private void OnRicochet(RicochetEvent _) => _timeLeft = 0f;

        private Vector3 GetDirection()
        {
            Transform aim = System.Aim;
            Vector3 direction = aim.forward;

            Vector3 input = System.Movement.Input.Direction;
            if (_useMoveInput && input.sqrMagnitude > 0.01f)
                direction = System.Movement.transform.TransformDirection(input.normalized);

            // Ограничиваем наклон, чтобы дэш не превращался в прыжок/вбивание в пол.
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = System.Movement.transform.forward;
            flat.Normalize();
            float pitch = Mathf.Clamp(Vector3.SignedAngle(flat, direction, Vector3.Cross(flat, Vector3.up)), -_maxPitch, _maxPitch);
            return Quaternion.AngleAxis(pitch, Vector3.Cross(flat, Vector3.up)) * flat;
        }
    }
}
