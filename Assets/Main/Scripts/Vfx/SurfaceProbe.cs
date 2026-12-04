using Game.Combat;
using UnityEngine;

namespace Game.Vfx
{
    public static class SurfaceProbe
    {
        private static readonly Vector3[] Directions =
        {
            Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.up,
            new Vector3(1f, -1f, 0f).normalized, new Vector3(-1f, -1f, 0f).normalized,
            new Vector3(0f, -1f, 1f).normalized, new Vector3(0f, -1f, -1f).normalized,
        };

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        public static bool TryFind(Vector3 point, float distance, int mask, out RaycastHit surface)
        {
            surface = default;
            float best = float.MaxValue;
            foreach (Vector3 direction in Directions)
            {
                if (!Cast(point - direction * 0.2f, direction, distance + 0.2f, mask, out RaycastHit hit)) continue;
                float d = hit.distance - 0.2f;
                if (d >= best) continue;
                best = d;
                surface = hit;
            }
            return best < float.MaxValue;
        }

        public static float FitRadius(Vector3 point, Vector3 normal, float radius, int mask, float minRadius = 0.25f)
        {
            Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            for (float r = radius; r >= minRadius; r *= 0.75f)
            {
                bool fits = true;
                for (int i = 0; i < 8 && fits; i++)
                {
                    float angle = i * Mathf.PI * 0.25f;
                    Vector3 edge = point + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * r * 0.85f;
                    fits = Cast(edge + normal * 0.3f, -normal, 0.6f, mask, out RaycastHit hit) && Vector3.Dot(hit.normal, normal) > 0.8f;
                }
                if (fits) return r;
            }
            return 0f;
        }

        private static bool Cast(Vector3 origin, Vector3 direction, float distance, int mask, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.distance >= best || IsDynamic(hit.collider)) continue;
                best = hit.distance;
                nearest = hit;
            }
            return best < float.MaxValue;
        }

        private static bool IsDynamic(Collider collider)
        {
            if (collider is CharacterController) return true;
            Rigidbody body = collider.attachedRigidbody;
            if (body && !body.isKinematic) return true;
            return Damage.TryGetHealth(collider, out _);
        }
    }
}
