using Game.Combat;
using Game.Enemies;
using UnityEngine;

namespace Game.Spells
{
    [DisallowMultipleComponent]
    public sealed class AimAssist : MonoBehaviour
    {
        private static readonly Collider[] Overlaps = new Collider[64];
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        [SerializeField, Min(0f), Tooltip("Дальность ассиста, м. 0 — выключено.")] private float _range = 60f;
        [SerializeField, Range(0f, 30f), Tooltip("Насколько далеко от центра прицела может быть враг, чтобы выстрел довернул к нему, градусы.")]
        private float _angle = 6f;
        [SerializeField, Range(0f, 1f), Tooltip("Насколько сильно доворачивает: 1 — точно в центр врага, 0.5 — на полпути.")]
        private float _strength = 1f;
        [SerializeField, Tooltip("Стрелять с упреждением по двигающимся врагам.")] private bool _lead = true;
        [SerializeField] private LayerMask _targetMask = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask _obstacleMask = Physics.DefaultRaycastLayers;

        public Vector3 Adjust(Vector3 origin, Vector3 direction, float projectileSpeed)
        {
            if (!isActiveAndEnabled || _range <= 0f || _strength <= 0f || direction.sqrMagnitude < 0.0001f) return direction;
            direction.Normalize();

            int count = Physics.OverlapSphereNonAlloc(origin, _range, Overlaps, _targetMask, QueryTriggerInteraction.Ignore);
            HealthComponent best = null;
            Vector3 bestPoint = default;
            float bestAngle = _angle;
            for (int i = 0; i < count; i++)
            {
                Collider collider = Overlaps[i];
                if (!Damage.TryGetHealth(collider, out HealthComponent health) || health == best ||
                    health.Team != Team.Enemy || !health.IsAlive)
                    continue;

                Vector3 point = collider.bounds.center;
                float angle = Vector3.Angle(direction, point - origin);
                if (angle > bestAngle || !Visible(origin, point, health)) continue;

                best = health;
                bestPoint = point;
                bestAngle = angle;
            }

            if (!best) return direction;
            if (_lead && projectileSpeed > 0f && best.TryGetComponent(out EnemyMotor motor))
                bestPoint += motor.Velocity * (Vector3.Distance(origin, bestPoint) / projectileSpeed);

            Vector3 toTarget = (bestPoint - origin).normalized;
            return Vector3.Slerp(direction, toTarget, _strength).normalized;
        }

        private bool Visible(Vector3 from, Vector3 to, HealthComponent target)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.01f) return true;

            int count = Physics.RaycastNonAlloc(from, delta / distance, Hits, distance, _obstacleMask | _targetMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Collider blocker = null;
            for (int i = 0; i < count; i++)
            {
                Collider collider = Hits[i].collider;
                if (collider.transform.IsChildOf(transform.root) || Hits[i].distance >= nearest) continue;
                nearest = Hits[i].distance;
                blocker = collider;
            }

            return !blocker || blocker.GetComponentInParent<HealthComponent>() == target;
        }
    }
}
