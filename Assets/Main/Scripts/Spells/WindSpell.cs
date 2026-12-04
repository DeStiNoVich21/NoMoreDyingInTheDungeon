using System.Collections;
using System.Collections.Generic;
using Game.Combat;
using Game.Gameplay;
using Game.Interactables;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>
    /// Ветер. Заговор — «дробовик»: веер коротких порывов, сильно отбрасывает, без рикошета. Заклинание — мгновенный дэш по взгляду.
    /// Пока дэш идёт, скорость держится, гравитации нет. Врезался в стену на скорости — Ricochet отбивает и дэш заканчивается.
    /// </summary>
    public sealed class WindSpell : BasicSpell
    {
        [Header("Дэш")]
        [SerializeField, Min(0.1f), Tooltip("Длина дэша, м. Одинаковая в любую сторону: вверх, вниз, вбок.")]
        private float _dashDistance = 8.4f;
        [SerializeField, Min(0.1f), Tooltip("Скорость дэша, ед./с. Дэш идёт ровно, без гравитации и трения: длительность = длина / скорость.")]
        private float _dashSpeed = 42f;
        [SerializeField, Min(0f), Tooltip("Скорость по направлению дэша сразу после него, ед./с. Дальше — обычная физика.")]
        private float _dashExitSpeed = 14f;
        [SerializeField, Tooltip("Дэш по направлению ввода (WASD), если он есть; иначе по взгляду.")]
        private bool _useMoveInput = false;

        [Header("Удар дэшем")]
        [SerializeField, Min(0f), Tooltip("Урон врагам, в которых врезается дэш. Каждый враг получает его один раз за дэш.")]
        private float _dashDamage = 40f;
        [SerializeField, Tooltip("Что дэш задевает: враги, двери, мусор.")]
        private LayerMask _dashHitMask = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0f), Tooltip("Насколько дальше капсулы игрока бьёт дэш, м.")]
        private float _dashReach = 0.6f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после конца дэша он ещё бьёт и ломает.")]
        private float _dashHitTail = 0.1f;
        [SerializeField, Min(0f), Tooltip("Скорость отлёта врага от дэша, ед./с.")]
        private float _dashKnockback = 16f;
        [SerializeField, Range(0f, 1f), Tooltip("Куда отлетает враг: 0 — вперёд по ходу дэша, 1 — вбок с пути игрока.")]
        private float _dashKnockbackSide = 0.6f;
        [SerializeField, Min(0f), Tooltip("Подброс врага вверх, ед./с.")]
        private float _dashKnockbackUp = 5f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд игрок проходит сквозь задетого врага, чтобы не упереться в него.")]
        private float _dashPassThrough = 0.35f;

        [Header("Дробовик (заговор)")]
        [SerializeField, Min(1), Tooltip("Сколько порывов в одном выстреле.")]
        private int _pellets = 7;
        [SerializeField, Range(0f, 45f), Tooltip("Разброс веера, градусы от центра прицела.")]
        private float _spread = 9f;

        [Header("Заряд рикошета")]
        [SerializeField, Min(1f), Tooltip("Во сколько раз сильнее рикошет, если дэш врежется в стену. 1 — без заряда.")]
        private float _ricochetBoost = 1.5f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после начала дэша заряд живёт. Не врезался — сгорел.")]
        private float _ricochetBoostTime = 0.4f;
        [SerializeField, Min(0f), Tooltip("Доп. скорость вверх при отскоке от стены после дэша, ед./с: отскок уходит назад и вверх, набираем высоту.")]
        private float _ricochetLift = 8f;

        private readonly List<(Collider Collider, Vector3 Point)> _sweep = new();
        private readonly HashSet<Object> _struck = new();

        private Vector3 _direction;
        private float _hitUntil;
        private CharacterController _controller;
        private Ricochet _ricochet;

        public bool IsDashing => System && System.Movement && System.Movement.IsDashing;

        private void Start()
        {
            _ricochet = System ? System.Ricochet : null;
            if (_ricochet) _ricochet.Ricocheted += OnRicochet;
        }

        private void OnDestroy()
        {
            if (_ricochet) _ricochet.Ricocheted -= OnRicochet;
        }

        protected override void CastCantrip()
        {
            Transform aim = System.Aim;
            for (int i = 0; i < _pellets; i++)
            {
                // Первый — точно в прицел, остальные — равномерно по кругу разброса.
                Vector3 direction = AssistedAim(_cantripSettings);
                if (i > 0)
                {
                    Vector2 offset = Random.insideUnitCircle * _spread;
                    direction = aim.rotation * Quaternion.Euler(-offset.y, offset.x, 0f) * Vector3.forward;
                }

                Fire(_cantripProjectile, _cantripSettings, direction);
            }
        }

        protected override void CastSpell()
        {
            _direction = GetDirection();
            _hitUntil = Time.time + _dashDistance / _dashSpeed + _dashHitTail;
            _struck.Clear();
            System.Movement.Dash(_direction, _dashDistance, _dashSpeed, _dashExitSpeed);
            if (_ricochet) _ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime, lift: _ricochetLift);
        }

        private void LateUpdate()
        {
            if (Time.time < _hitUntil && !System.Movement.Frozen) Sweep();
        }

        private void Sweep()
        {
            if (!_controller) _controller = System.Movement.GetComponent<CharacterController>();
            if (!_controller) return;

            Vector3 velocity = System.Movement.Velocity;
            Vector3 direction = velocity.sqrMagnitude > 0.01f ? velocity.normalized : _direction;
            float speed = velocity.magnitude;
            BodySweep.Collect(_controller, direction, speed * Time.deltaTime * 2f, _dashReach, _dashHitMask, _sweep);
            foreach ((Collider collider, Vector3 point) in _sweep)
                Strike(collider, point, direction, speed);
        }

        private void Strike(Collider collider, Vector3 point, Vector3 direction, float speed)
        {
            if (!collider || collider.transform.IsChildOf(System.Owner.transform)) return;

            var target = collider.GetComponentInParent<IDashTarget>();
            if (target != null && _struck.Add((Object)target))
            {
                target.OnDashHit(new DashHit(System.Owner, point, direction, speed));
                if (target is DashBreakable breakable) System.Movement.ScaleDashSpeed(1f - breakable.SpeedLoss);
                return;
            }

            if (_dashDamage <= 0f || !Damage.TryGetHealth(collider, out HealthComponent health) ||
                health.Team == Team.Player || !_struck.Add(health))
                return;

            health.TakeHit(new HitInfo(_dashDamage, DamageType.Wind, System.Owner, Team.Player).At(point, direction));
            Knockback.Apply(health, KnockbackVelocity(health.transform.position, direction));
            if (_dashPassThrough > 0f) StartCoroutine(PassThrough(health));
        }

        private Vector3 KnockbackVelocity(Vector3 enemy, Vector3 direction)
        {
            Vector3 forward = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = System.Movement.transform.forward;
            forward.Normalize();

            Vector3 offset = Vector3.ProjectOnPlane(enemy - System.Movement.transform.position, Vector3.up);
            Vector3 side = offset - forward * Vector3.Dot(offset, forward);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(Vector3.up, forward) * (Random.value < 0.5f ? -1f : 1f);
            side.Normalize();

            Vector3 away = Vector3.Slerp(forward, side, _dashKnockbackSide).normalized;
            return away * _dashKnockback + Vector3.up * _dashKnockbackUp;
        }

        private IEnumerator PassThrough(HealthComponent health)
        {
            if (!_controller) yield break;
            Collider[] colliders = health.GetComponentsInChildren<Collider>();
            foreach (Collider collider in colliders)
                if (collider) Physics.IgnoreCollision(_controller, collider, true);

            yield return new WaitForSeconds(_dashPassThrough);

            foreach (Collider collider in colliders)
                if (collider && _controller) Physics.IgnoreCollision(_controller, collider, false);
        }

        public override void Interrupt()
        {
            if (System && System.Movement) System.Movement.CancelDash();
        }

        private void OnRicochet(RicochetEvent _) => System.Movement.CancelDash();

        private Vector3 GetDirection()
        {
            Transform aim = System.Aim;
            Vector3 direction = aim.forward;

            Vector3 input = System.Movement.Input.Direction;
            if (_useMoveInput && input.sqrMagnitude > 0.01f)
                direction = System.Movement.transform.TransformDirection(input.normalized);

            return direction.normalized;
        }
    }
}
