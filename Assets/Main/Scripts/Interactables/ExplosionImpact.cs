using UnityEngine;

namespace Game.Interactables
{
    public static class ExplosionImpact
    {
        #region Variables & Serialized Fields
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static void Apply(Vector3 center, float radius, GameObject attacker, LayerMask hitMask)
        {
            if (radius <= 0f) return;

            // Keep a local, uncapped snapshot: opening callbacks can trigger another explosion.
            Collider[] colliders = Physics.OverlapSphere(center, radius, hitMask, QueryTriggerInteraction.Ignore);
            foreach (Collider collider in colliders)
            {
                if (collider == null || !collider.enabled) continue;
                IDashTarget target = collider.GetComponentInParent<IDashTarget>();
                if (target == null) continue;

                Vector3 point = collider.ClosestPoint(center);
                Vector3 direction = point - center;
                if (direction.sqrMagnitude <= 0f) direction = collider.bounds.center - center;
                direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.up;
                target.OnDashHit(new DashHit(attacker, point, direction, 0f, ImpactKind.Explosion));
            }
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
