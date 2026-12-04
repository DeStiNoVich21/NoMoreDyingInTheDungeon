using Game.Core;
using Game.Vfx;
using UnityEngine;

namespace Game.Spells
{
    public sealed class StoneImpactVfx : MonoBehaviour
    {
        [Header("Пыль")]
        [SerializeField, Min(0)] private int _dustCount = 36;
        [SerializeField] private Color _dustColor = new(0.62f, 0.6f, 0.56f, 0.8f);
        [SerializeField, Min(0f)] private float _dustSize = 1.2f;
        [SerializeField, Min(0.1f)] private float _dustLifetime = 0.9f;

        [Header("Осколки")]
        [SerializeField, Min(0)] private int _chunkCount = 14;
        [SerializeField] private Color _chunkColor = new(0.35f, 0.33f, 0.3f);
        [SerializeField, Min(0f)] private float _chunkSize = 0.18f;

        [Header("Трещина")]
        [SerializeField, Min(0f), Tooltip("Размер трещины относительно радиуса удара.")] private float _crackScale = 0.8f;
        [SerializeField, Min(0.1f)] private float _crackLifetime = 5f;
        [SerializeField, Min(0f)] private float _crackFade = 1.5f;
        [SerializeField] private LayerMask _groundMask = Physics.DefaultRaycastLayers;

        private Texture2D _softTexture;
        private Material _dustMaterial;
        private Material _chunkMaterial;
        private Mesh _chunkMesh;

        private void OnEnable() => EventBus.Subscribe<StoneImpactEvent>(OnImpact);
        private void OnDisable() => EventBus.Unsubscribe<StoneImpactEvent>(OnImpact);

        private void OnDestroy()
        {
            if (_softTexture) Destroy(_softTexture);
            if (_dustMaterial) Destroy(_dustMaterial);
            if (_chunkMaterial) Destroy(_chunkMaterial);
        }

        private void OnImpact(StoneImpactEvent evt)
        {
            Vector3 normal = Vector3.up;
            Vector3 point = evt.Point;
            bool surface = SurfaceProbe.TryFind(point + Vector3.up * 0.1f, 1.5f, _groundMask, out RaycastHit hit);
            if (surface)
            {
                point = hit.point;
                normal = hit.normal;
            }

            float scale = Mathf.Max(0.5f, evt.Radius / 3.5f) * Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(evt.FallHeight / 12f));
            var root = new GameObject("Stone Impact");
            root.transform.SetPositionAndRotation(point + normal * 0.02f, Quaternion.FromToRotation(Vector3.up, normal));

            if (_dustCount > 0) SpawnDust(root.transform, evt.Radius, scale);
            if (_chunkCount > 0) SpawnChunks(root.transform, scale);
            if (surface && _crackScale > 0f)
                SurfaceDecals.Spawn(point, normal, evt.Radius * _crackScale * 2f, SurfaceDecals.Kind.Crack, Color.white, _crackLifetime, _crackFade);

            Destroy(root, Mathf.Max(_dustLifetime + 0.5f, 2f));
        }

        private void SpawnDust(Transform parent, float radius, float scale)
        {
            ParticleSystem system = CreateSystem("Dust", parent, out ParticleSystemRenderer renderer);
            renderer.sharedMaterial = DustMaterial();

            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(_dustLifetime * 0.6f, _dustLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 2.2f, radius * 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(_dustSize * 0.6f * scale, _dustSize * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = _dustColor;
            main.gravityModifier = -0.05f;
            main.maxParticles = _dustCount * 2;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.2f;
            limit.dampen = 0.12f;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.8f));

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = Fade(Color.white, 0.15f);

            ParticleSystem.Burst burst = new(0f, (short)_dustCount);
            system.emission.SetBursts(new[] { burst });
            system.Play();
        }

        private void SpawnChunks(Transform parent, float scale)
        {
            ParticleSystem system = CreateSystem("Chunks", parent, out ParticleSystemRenderer renderer);
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = ChunkMesh();
            renderer.sharedMaterial = ChunkMaterial();
            renderer.alignment = ParticleSystemRenderSpace.World;

            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f * scale, 8f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(_chunkSize * 0.5f * scale, _chunkSize * scale);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = _chunkColor;
            main.gravityModifier = 2.2f;
            main.maxParticles = _chunkCount * 2;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50f;
            shape.radius = 0.4f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rotation.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rotation.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.collidesWith = _groundMask;
            collision.bounce = 0.3f;
            collision.dampen = 0.4f;
            collision.lifetimeLoss = 0f;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0.7f, 1f, 1f, 0f));

            system.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)_chunkCount) });
            system.Play();
        }

        private static ParticleSystem CreateSystem(string name, Transform parent, out ParticleSystemRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        private static Gradient Fade(Color color, float fadeInEnd)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInEnd), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private Material DustMaterial()
        {
            if (_dustMaterial) return _dustMaterial;
            _dustMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftTexture() };
            return _dustMaterial;
        }

        private Material ChunkMaterial()
        {
            if (_chunkMaterial) return _chunkMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _chunkMaterial = new Material(shader) { enableInstancing = true };
            _chunkMaterial.SetColor("_BaseColor", _chunkColor);
            _chunkMaterial.color = _chunkColor;
            return _chunkMaterial;
        }

        private Mesh ChunkMesh()
        {
            if (_chunkMesh) return _chunkMesh;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _chunkMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);
            return _chunkMesh;
        }

        private Texture2D SoftTexture()
        {
            if (_softTexture) return _softTexture;
            const int size = 64;
            _softTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float noise = Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.35f + 0.65f;
                float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                alpha = alpha * alpha * noise;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            _softTexture.SetPixels32(pixels);
            _softTexture.Apply();
            return _softTexture;
        }
    }
}
