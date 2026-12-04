using System.Collections;
using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>Телепорт молнией к врагу. Для VFX (линия от From к To) и очков стиля.</summary>
    public readonly struct LightningTeleportEvent
    {
        public readonly Vector3 From;
        public readonly Vector3 To;
        public readonly HealthComponent Target;
        public readonly bool Killed;
        public LightningTeleportEvent(Vector3 from, Vector3 to, HealthComponent target, bool killed)
        {
            From = from;
            To = to;
            Target = target;
            Killed = killed;
        }
    }

    public readonly struct LightningChargeEvent
    {
        public readonly HealthComponent Target;
        public readonly float Delay;
        public LightningChargeEvent(HealthComponent target, float delay)
        {
            Target = target;
            Delay = delay;
        }
    }

    /// <summary>
    /// Молния. Заговор — быстрый разряд: рикошетит от стен, а попав во врага или проводник, перекидывается
    /// на ближайшую цель с падающим уроном (настройки цепи — в параметрах снаряда заговора).
    /// Заклинание — телепорт к врагу у прицела с добиванием.
    /// Без врага в конусе прицела заклинание не кастуется и ману не тратит.
    /// </summary>
    public sealed class LightningSpell : BasicSpell
    {
        private static readonly Collider[] Overlaps = new Collider[64];
        private static readonly RaycastHit[] Hits = new RaycastHit[16];


        [Header("Телепорт")]
        [SerializeField, Min(1f)] private float _teleportRange = 25f;
        [SerializeField, Range(1f, 45f), Tooltip("Насколько далеко от центра прицела ищем врага, градусы.")]
        private float _aimCone = 14f;
        [SerializeField, Min(0.3f), Tooltip("На каком расстоянии от врага появляемся.")]
        private float _standOff = 1.4f;
        [SerializeField, Min(0f), Tooltip("Урон добивания.")] private float _finisherDamage = 100f;
        [SerializeField, Min(0f), Tooltip("Подброс после телепорта, ед./с., чтобы продолжить в воздухе.")]
        private float _popUpSpeed = 7f;
        [SerializeField, Range(0f, 1.5f), Tooltip("Сколько горизонтальной скорости сохраняется после телепорта (по записям о ГМ-боге — импульс сохраняется). Она поворачивается туда, куда смотрим после телепорта.")]
        private float _keepMomentum = 1f;
        [SerializeField, Min(0f), Tooltip("Задержка телепорта после каста, сек: появляемся у врага на кадре удара анимации руки.")]
        private float _teleportDelay = 0.25f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после телепорта игрок проходит сквозь цель (если она выжила), чтобы не застрять в ней.")]
        private float _passThroughTime = 0.5f;
        [SerializeField] private LayerMask _targetMask = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask _obstacleMask = Physics.DefaultRaycastLayers;

        private HealthComponent _target;
        private HealthComponent _pending;
        private float _teleportAt;

        public bool TeleportPending => _pending;
        public HealthComponent PendingTarget => _pending;
        public float TeleportRange => _teleportRange;
        public Transform AimOrigin => System ? System.Aim : null;
        public bool Ready => System && System.Mana && System.Mana.CanSpend(ManaCost) && SpellCooldownLeft <= 0f && !_pending;

        [Header("Монетка")]
        [SerializeField, Tooltip("Заговор отражается от своего камня-«монетки» в ближайшего врага.")]
        private bool _cantripUsesCoin = true;

        protected override void CastCantrip()
        {
            ProjectileSettings settings = _cantripSettings;
            settings.Redirectable |= _cantripUsesCoin;
            Fire(_cantripProjectile, settings);
        }

        protected override bool CanCastSpell()
        {
            if (_pending) return false;
            _target = FindTarget();
            return _target;
        }

        protected override void CastSpell()
        {
            HealthComponent target = _target;
            _target = null;
            if (_teleportDelay <= 0f)
            {
                Teleport(target);
                return;
            }

            _pending = target;
            _teleportAt = Time.time + _teleportDelay;
            EventBus.Raise(new LightningChargeEvent(target, _teleportDelay));
        }

        private void Update()
        {
            if (!_pending || Time.time < _teleportAt) return;
            HealthComponent target = _pending;
            _pending = null;
            if (System.Movement.Frozen) return;
            Teleport(target);
        }

        public override void Interrupt() => _pending = null;

        private void Teleport(HealthComponent target)
        {
            if (!target) return;
            Movement movement = System.Movement;
            var controller = movement.GetComponent<CharacterController>();
            Bounds bounds = TargetBounds(target);

            Vector3 from = movement.transform.position;
            Vector3 before = movement.Velocity;
            float carriedSpeed = new Vector3(before.x, 0f, before.z).magnitude * _keepMomentum;
            Vector3 toPlayer = Vector3.ProjectOnPlane(from - bounds.center, Vector3.up);
            if (toPlayer.sqrMagnitude < 0.01f) toPlayer = -System.Aim.forward;
            toPlayer.Normalize();

            // Стоим перед врагом на его уровне; если там стена — встаём ему на голову.
            float halfHeight = controller.height * 0.5f;
            Vector3 destination = bounds.center + toPlayer * (_standOff + bounds.extents.x);
            destination.y = bounds.min.y + halfHeight - controller.center.y + 0.05f;
            if (Blocked(destination, controller, target))
                destination = new Vector3(bounds.center.x, bounds.max.y + halfHeight - controller.center.y + 0.1f, bounds.center.z);

            Quaternion facing = Quaternion.LookRotation(-toPlayer, Vector3.up);
            Collider[] targetColliders = target.GetComponentsInChildren<Collider>();
            SetIgnored(controller, targetColliders, true);
            bool killed = target.TakeHit(new HitInfo(_finisherDamage, DamageType.Lightning, System.Owner, Team.Player)
                              .At(bounds.center, -toPlayer)) && !target.IsAlive;
            StartCoroutine(RestoreCollision(controller, targetColliders));

            movement.Teleport(destination, facing);

            var camera = movement.GetComponentInChildren<PlayerCamera>();
            if (camera) camera.ResetAfterTeleport(destination - from);
            var effects = movement.GetComponentInChildren<CameraEffects>();
            if (effects) effects.ResetAfterTeleport();

            // Импульс сохраняется: та же горизонтальная скорость, но по новому взгляду (сквозь врага), плюс подброс.
            Vector3 carried = facing * Vector3.forward * carriedSpeed;
            movement.SetVelocityOverspeed(carried + Vector3.up * Mathf.Max(_popUpSpeed, before.y));
            EventBus.Raise(new LightningTeleportEvent(from, destination, target, killed));
        }

        /// <summary>Живой враг ближе всего к центру прицела, в радиусе, конусе и прямой видимости.</summary>
        public HealthComponent FindTarget()
        {
            Transform aim = System.Aim;
            int count = Physics.OverlapSphereNonAlloc(aim.position, _teleportRange, Overlaps, _targetMask,
                QueryTriggerInteraction.Ignore);

            HealthComponent best = null;
            float bestAngle = _aimCone;
            for (int i = 0; i < count; i++)
            {
                if (!Damage.TryGetHealth(Overlaps[i], out HealthComponent health) || health == best ||
                    !health.IsAlive || health.Team != Team.Enemy)
                    continue;

                Vector3 center = Overlaps[i].bounds.center;
                Vector3 toTarget = center - aim.position;
                float angle = Vector3.Angle(aim.forward, toTarget);
                if (angle > bestAngle) continue;

                // Видимость: первое препятствие на пути должно принадлежать цели.
                if (Raycast(aim.position, toTarget.normalized, toTarget.magnitude, _obstacleMask | _targetMask, out RaycastHit hit) &&
                    hit.collider.GetComponentInParent<HealthComponent>() != health)
                    continue;

                best = health;
                bestAngle = angle;
            }

            return best;
        }

        private bool Raycast(Vector3 origin, Vector3 direction, float distance, LayerMask mask, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.transform.IsChildOf(System.Owner.transform) || Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                nearest = Hits[i];
            }

            return best < float.MaxValue;
        }

        /// <summary>Капсула игрока в точке задевает что-то, кроме самого игрока и цели.</summary>
        private IEnumerator RestoreCollision(CharacterController controller, Collider[] colliders)
        {
            yield return new WaitForSeconds(_passThroughTime);
            SetIgnored(controller, colliders, false);
        }

        private static void SetIgnored(CharacterController controller, Collider[] colliders, bool ignore)
        {
            if (!controller) return;
            foreach (Collider collider in colliders)
                if (collider && collider.enabled && collider.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(controller, collider, ignore);
        }

        private bool Blocked(Vector3 position, CharacterController controller, HealthComponent target)
        {
            Vector3 center = position + controller.center;
            float offset = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * offset, center - Vector3.up * offset,
                controller.radius, Overlaps, _obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Overlaps[i].transform.IsChildOf(controller.transform) &&
                    Overlaps[i].GetComponentInParent<HealthComponent>() != target)
                    return true;
            return false;
        }

        private static Bounds TargetBounds(HealthComponent target)
        {
            var colliders = target.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0) return new Bounds(target.transform.position, Vector3.one);
            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
                if (!colliders[i].isTrigger) bounds.Encapsulate(colliders[i].bounds);
            return bounds;
        }
    }
}
