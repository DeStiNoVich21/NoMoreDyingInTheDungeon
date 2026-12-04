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
        [SerializeField, Min(0f), Tooltip("Скорость дэша, ед./с. Пробивает Movement.maxHorizontalSpeed, перегон потом гаснет.")]
        private float _dashSpeed = 24f;
        [SerializeField, Min(0.01f), Tooltip("Сколько держим скорость дэша, сек.")]
        private float _dashTime = 0.16f;
        [SerializeField, Range(0f, 89f), Tooltip("Максимальный наклон дэша вверх/вниз от горизонта.")]
        private float _maxPitch = 35f;
        [SerializeField, Min(0f), Tooltip("Потолок скорости дэша вверх, ед./с. Дэш идёт в основном по горизонтали и не уносит вверх.")]
        private float _maxUpSpeed = 6f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля скорости дэша, что остаётся после него.")]
        private float _exitSpeed = 0.75f;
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

        private static readonly RaycastHit[] SweepHits = new RaycastHit[32];
        private static readonly Collider[] SweepOverlaps = new Collider[32];
        private readonly HashSet<Object> _struck = new();

        private Vector3 _direction;
        private float _timeLeft;
        private float _hitUntil;
        private float _speedScale = 1f;
        private CharacterController _controller;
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
            _timeLeft = _dashTime;
            _hitUntil = Time.time + _dashTime + _dashHitTail;
            _speedScale = 1f;
            _struck.Clear();
            Push(_dashSpeed);
            if (_ricochet) _ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime, lift: _ricochetLift);
        }

        private void LateUpdate()
        {
            if (Time.time < _hitUntil && !System.Movement.Frozen) Sweep();
            if (!IsDashing) return;
            if (System.Movement.Frozen)
            {
                Interrupt();
                return;
            }

            _timeLeft -= Time.deltaTime;
            if (_timeLeft > 0f)
            {
                Push(_dashSpeed);
                return;
            }

            _timeLeft = 0f;
            Push(_dashSpeed * _exitSpeed);
        }

        private void Sweep()
        {
            if (!_controller) _controller = System.Movement.GetComponent<CharacterController>();
            if (!_controller) return;

            Transform body = _controller.transform;
            Vector3 center = body.TransformPoint(_controller.center);
            float radius = _controller.radius + _controller.skinWidth;
            float half = Mathf.Max(0f, _controller.height * 0.5f - _controller.radius);
            Vector3 top = center + body.up * half;
            Vector3 bottom = center - body.up * half;
            Vector3 velocity = System.Movement.Velocity;
            Vector3 direction = velocity.sqrMagnitude > 0.01f ? velocity.normalized : _direction;
            float speed = velocity.magnitude;
            float distance = speed * Time.deltaTime * 2f + _dashReach;

            int overlaps = Physics.OverlapCapsuleNonAlloc(top, bottom, radius + _dashReach * 0.5f, SweepOverlaps, _dashHitMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < overlaps; i++)
                Strike(SweepOverlaps[i], SweepOverlaps[i].ClosestPoint(center), direction, speed);

            int hits = Physics.CapsuleCastNonAlloc(top, bottom, radius, direction, SweepHits, distance, _dashHitMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = SweepHits[i];
                Vector3 point = hit.distance > 0f ? hit.point : hit.collider.ClosestPoint(center);
                Strike(hit.collider, point, direction, speed);
            }
        }

        private void Strike(Collider collider, Vector3 point, Vector3 direction, float speed)
        {
            if (!collider || collider.transform.IsChildOf(System.Owner.transform)) return;

            var target = collider.GetComponentInParent<IDashTarget>();
            if (target != null && _struck.Add((Object)target))
            {
                target.OnDashHit(new DashHit(System.Owner, point, direction, speed));
                if (target is DashBreakable breakable) _speedScale *= 1f - breakable.SpeedLoss;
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

        private void Push(float speed)
        {
            speed *= _speedScale;
            Vector3 velocity = _direction * speed;
            velocity.y = Mathf.Min(velocity.y, _maxUpSpeed);
            System.Movement.SetVelocityOverspeed(velocity);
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
