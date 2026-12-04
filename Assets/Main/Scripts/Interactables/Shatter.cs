using System.Collections;
using UnityEngine;

namespace Game.Interactables
{
    public static class Shatter
    {
        public struct Settings
        {
            public int Pieces;
            public float Impulse;
            public float Spread;
            public float Upward;
            public float Lifetime;
            public float Shrink;
        }

        public static void Burst(GameObject source, in DashHit hit, in Settings settings)
        {
            Renderer[] renderers = source.GetComponentsInChildren<Renderer>();
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled || renderer is not MeshRenderer) continue;
                Bounds bounds = renderer.bounds;
                Material material = renderer.sharedMaterial;
                int perAxis = Mathf.Max(1, Mathf.RoundToInt(Mathf.Pow(Mathf.Max(1, settings.Pieces), 1f / 3f)));
                Vector3 cell = bounds.size / perAxis;
                for (int x = 0; x < perAxis; x++)
                for (int y = 0; y < perAxis; y++)
                for (int z = 0; z < perAxis; z++)
                {
                    Vector3 position = bounds.min + Vector3.Scale(cell, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                    Piece(position, renderer.transform.rotation, cell * Random.Range(0.75f, 0.95f), material, hit, settings);
                }
            }
        }

        public static void Push(GameObject broken, in DashHit hit, in Settings settings)
        {
            foreach (Rigidbody body in broken.GetComponentsInChildren<Rigidbody>())
            {
                body.linearVelocity = Velocity(body.worldCenterOfMass, hit, settings);
                body.angularVelocity = Random.insideUnitSphere * 12f;
            }
        }

        private static void Piece(Vector3 position, Quaternion rotation, Vector3 size, Material material, in DashHit hit, in Settings settings)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Shard";
            piece.transform.SetPositionAndRotation(position, rotation * Random.rotation);
            piece.transform.localScale = size;
            if (material) piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            piece.layer = LayerMask.NameToLayer("Ignore Raycast");

            var body = piece.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.05f, size.x * size.y * size.z * 20f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearVelocity = Velocity(position, hit, settings);
            body.angularVelocity = Random.insideUnitSphere * 14f;

            piece.AddComponent<ShardLife>().Begin(settings.Lifetime, settings.Shrink);
        }

        private static Vector3 Velocity(Vector3 position, in DashHit hit, in Settings settings)
        {
            Vector3 away = position - hit.Point;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : hit.Direction;
            Vector3 direction = (hit.Direction + away * settings.Spread + Random.insideUnitSphere * settings.Spread * 0.5f).normalized;
            float speed = settings.Impulse * Random.Range(0.6f, 1.2f) + hit.Speed * 0.35f;
            return direction * speed + Vector3.up * settings.Upward * Random.Range(0.5f, 1f);
        }

        private sealed class ShardLife : MonoBehaviour
        {
            public void Begin(float lifetime, float shrink) => StartCoroutine(Run(lifetime, shrink));

            private IEnumerator Run(float lifetime, float shrink)
            {
                yield return new WaitForSeconds(lifetime);
                Vector3 scale = transform.localScale;
                for (float t = 0f; t < shrink; t += Time.deltaTime)
                {
                    transform.localScale = scale * (1f - t / shrink);
                    yield return null;
                }

                Destroy(gameObject);
            }
        }
    }
}
