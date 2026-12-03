using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Entry points for dealing damage from spells, projectiles and hazards.</summary>
    public static class Damage
    {
        private static readonly Collider[] Overlaps = new Collider[64];
        private static readonly HashSet<HealthComponent> AlreadyHit = new();

        /// <summary>Finds the health owner of a physics collider (on it or any parent).</summary>
        public static bool TryGetHealth(Collider collider, out HealthComponent health)
        {
            health = collider ? collider.GetComponentInParent<HealthComponent>() : null;
            return health;
        }

        /// <summary>Hits whatever owns the collider. Returns true when damage was applied.</summary>
        public static bool Hit(Collider collider, HitInfo hit) =>
            TryGetHealth(collider, out HealthComponent target) && target.TakeHit(hit);

        /// <summary>Hits each health owner in the sphere once, with linear falloff to <paramref name="edgeMultiplier"/>.</summary>
        /// <returns>Number of targets damaged.</returns>
        public static int HitArea(Vector3 center, float radius, HitInfo hit, LayerMask mask,
            float edgeMultiplier = 1f, HealthComponent ignore = null)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Overlaps, mask, QueryTriggerInteraction.Ignore);
            int damaged = 0;
            AlreadyHit.Clear();
            if (ignore) AlreadyHit.Add(ignore);

            for (int i = 0; i < count; i++)
            {
                Collider collider = Overlaps[i];
                if (!TryGetHealth(collider, out HealthComponent target) || !AlreadyHit.Add(target))
                    continue;

                Vector3 point = collider.ClosestPoint(center);
                float t = radius > 0f ? Mathf.Clamp01(Vector3.Distance(center, point) / radius) : 0f;

                HitInfo areaHit = hit.At(point, point - center);
                areaHit.Damage = hit.Damage * Mathf.Lerp(1f, edgeMultiplier, t);
                if (target.TakeHit(areaHit))
                    damaged++;
            }

            return damaged;
        }
    }
}
