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

    /// <summary>
    /// Молния. Заговор — мгновенный луч (hitscan). Заклинание — телепорт к врагу у прицела с добиванием.
    /// Без врага в конусе прицела заклинание не кастуется и ману не тратит.
    /// </summary>
    public sealed class LightningSpell : BasicSpell
    {
        private static readonly Collider[] Overlaps = new Collider[64];
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        [Header("Луч (заговор)")]
        [SerializeField, Min(1f)] private float _beamRange = 60f;
        [SerializeField, Min(0f)] private float _beamDamage = 1f;
        [SerializeField, Tooltip("Материал линии луча. Пусто — без линии.")]
        private Material _beamMaterial;
        [SerializeField, Min(0f)] private float _beamWidth = 0.04f;
        [SerializeField, Min(0f)] private float _beamTime = 0.06f;

        [Header("Телепорт")]
        [SerializeField, Min(1f)] private float _teleportRange = 25f;
        [SerializeField, Range(1f, 45f), Tooltip("Насколько далеко от центра прицела ищем врага, градусы.")]
        private float _aimCone = 14f;
        [SerializeField, Min(0.3f), Tooltip("На каком расстоянии от врага появляемся.")]
        private float _standOff = 1.4f;
        [SerializeField, Min(0f), Tooltip("Урон добивания.")] private float _finisherDamage = 100f;
        [SerializeField, Min(0f), Tooltip("Подброс после телепорта, ед./с., чтобы продолжить в воздухе.")]
        private float _popUpSpeed = 7f;
        [SerializeField] private LayerMask _targetMask = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask _obstacleMask = Physics.DefaultRaycastLayers;

        private HealthComponent _target;

        // Заговор молнии — hitscan, снаряд ему не нужен.
        protected override bool CanCastCantrip() => true;

        protected override void CastCantrip()
        {
            Transform aim = System.Aim;
            Vector3 end = aim.position + aim.forward * _beamRange;
            if (Raycast(aim.position, aim.forward, _beamRange, _obstacleMask | _targetMask, out RaycastHit hit))
            {
                end = hit.point;
                if (_beamDamage > 0f)
                    Damage.Hit(hit.collider, new HitInfo(_beamDamage, DamageType.Lightning, System.Owner, Team.Player)
                        .At(hit.point, aim.forward));
            }

            if (_beamMaterial) StartCoroutine(Beam(System.MuzzlePosition, end));
        }

        protected override bool CanCastSpell()
        {
            _target = FindTarget();
            return _target;
        }

        protected override void CastSpell()
        {
            Movement movement = System.Movement;
            var controller = movement.GetComponent<CharacterController>();
            Bounds bounds = TargetBounds(_target);

            Vector3 from = movement.transform.position;
            Vector3 toPlayer = Vector3.ProjectOnPlane(from - bounds.center, Vector3.up);
            if (toPlayer.sqrMagnitude < 0.01f) toPlayer = -System.Aim.forward;
            toPlayer.Normalize();

            // Стоим перед врагом на его уровне; если там стена — встаём ему на голову.
            float halfHeight = controller.height * 0.5f;
            Vector3 destination = bounds.center + toPlayer * (_standOff + bounds.extents.x);
            destination.y = bounds.min.y + halfHeight - controller.center.y + 0.05f;
            if (Blocked(destination, controller))
                destination = new Vector3(bounds.center.x, bounds.max.y + halfHeight - controller.center.y + 0.1f, bounds.center.z);

            Quaternion facing = Quaternion.LookRotation(-toPlayer, Vector3.up);
            movement.Teleport(destination, facing);

            var camera = movement.GetComponentInChildren<PlayerCamera>();
            if (camera) camera.ResetAfterTeleport(destination - from);
            var effects = movement.GetComponentInChildren<CameraEffects>();
            if (effects) effects.ResetAfterTeleport();

            HealthComponent target = _target;
            bool killed = target.TakeHit(new HitInfo(_finisherDamage, DamageType.Lightning, System.Owner, Team.Player)
                              .At(bounds.center, -toPlayer)) && !target.IsAlive;

            movement.SetVelocity(Vector3.up * _popUpSpeed);
            EventBus.Raise(new LightningTeleportEvent(from, destination, target, killed));
            _target = null;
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
        private bool Blocked(Vector3 position, CharacterController controller)
        {
            Vector3 center = position + controller.center;
            float offset = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * offset, center - Vector3.up * offset,
                controller.radius, Overlaps, _obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Overlaps[i].transform.IsChildOf(controller.transform) &&
                    Overlaps[i].GetComponentInParent<HealthComponent>() != _target)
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

        private IEnumerator Beam(Vector3 from, Vector3 to)
        {
            var line = new GameObject("Lightning Beam").AddComponent<LineRenderer>();
            line.material = _beamMaterial;
            line.startWidth = line.endWidth = _beamWidth;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return new WaitForSeconds(_beamTime);
            Destroy(line.gameObject);
        }
    }
}
