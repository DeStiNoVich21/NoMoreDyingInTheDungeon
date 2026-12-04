using System.Collections.Generic;
using UnityEngine;

namespace Game.Interactables
{
    public static class BodySweep
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[32];
        private static readonly Collider[] Overlaps = new Collider[32];

        public static void Collect(CharacterController controller, Vector3 direction, float distance, float reach, LayerMask mask,
            List<(Collider Collider, Vector3 Point)> results)
        {
            results.Clear();
            if (!controller) return;

            Transform body = controller.transform;
            Vector3 center = body.TransformPoint(controller.center);
            float radius = controller.radius + controller.skinWidth;
            float half = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
            Vector3 top = center + body.up * half;
            Vector3 bottom = center - body.up * half;

            int overlaps = Physics.OverlapCapsuleNonAlloc(top, bottom, radius + reach * 0.5f, Overlaps, mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < overlaps; i++)
                if (!Overlaps[i].transform.IsChildOf(body))
                    results.Add((Overlaps[i], Overlaps[i].ClosestPoint(center)));

            if (direction.sqrMagnitude < 0.0001f) return;
            int hits = Physics.CapsuleCastNonAlloc(top, bottom, radius, direction.normalized, Hits, distance + reach, mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.collider.transform.IsChildOf(body)) continue;
                results.Add((hit.collider, hit.distance > 0f ? hit.point : hit.collider.ClosestPoint(center)));
            }
        }
    }
}
