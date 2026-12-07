using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Level
{
    public static class GoldenEggVfx
    {
        private static Texture2D _softTexture;
        private static Material _glowMaterial;
        private static Material _shellMaterial;
        private static Mesh _shardMesh;
        private static Color _shellColor;

        public static void Play(Vector3 position, Vector3 direction, Color shellColor)
        {
            var root = new GameObject("Golden Egg Burst");
            root.transform.position = position;
            Vector3 push = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;

            SpawnShards(root.transform, push, shellColor);
            SpawnSparkles(root.transform, shellColor);
            SpawnFlash(root.transform, shellColor);
            SpawnYolkGlow(root.transform, shellColor);
            root.AddComponent<GoldenEggFlashLight>().Init(shellColor);
            Object.Destroy(root, 3f);
        }

        internal static ParticleSystem CreateTrail(Transform parent, Color color)
        {
            ParticleSystem system = CreateSystem("Spirit Trail", parent, out ParticleSystemRenderer renderer);
            renderer.sharedMaterial = GlowMaterial();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = -0.05f;
            main.maxParticles = 200;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 25f;
            emission.rateOverDistance = 6f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.1f);

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            system.Play();
            return system;
        }

        private static void SpawnShards(Transform parent, Vector3 push, Color color)
        {
            ParticleSystem system = CreateSystem("Shards", parent, out ParticleSystemRenderer renderer);
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = ShardMesh();
            renderer.sharedMaterial = ShellMaterial(color);
            renderer.alignment = ParticleSystemRenderSpace.World;

            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.gravityModifier = 1.6f;
            main.maxParticles = 64;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            if (push != Vector3.zero)
            {
                ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(push.x * 2.5f);
                velocity.y = new ParticleSystem.MinMaxCurve(push.y * 2.5f + 1.5f);
                velocity.z = new ParticleSystem.MinMaxCurve(push.z * 2.5f);
            }

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-12f, 12f);
            rotation.y = new ParticleSystem.MinMaxCurve(-12f, 12f);
            rotation.z = new ParticleSystem.MinMaxCurve(-12f, 12f);

            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.collidesWith = Physics.DefaultRaycastLayers;
            collision.bounce = 0.35f;
            collision.dampen = 0.3f;
            collision.lifetimeLoss = 0f;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0.75f, 1f, 1f, 0f));

            system.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            system.Play();
        }

        private static void SpawnSparkles(Transform parent, Color color)
        {
            ParticleSystem system = CreateSystem("Sparkles", parent, out ParticleSystemRenderer renderer);
            renderer.sharedMaterial = GlowMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 1.5f;

            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = 0.4f;
            main.maxParticles = 80;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1f;
            limit.dampen = 0.15f;

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.02f);

            system.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            system.Play();
        }

        private static void SpawnFlash(Transform parent, Color color)
        {
            ParticleSystem system = CreateSystem("Flash", parent, out ParticleSystemRenderer renderer);
            renderer.sharedMaterial = GlowMaterial();

            ParticleSystem.MainModule main = system.main;
            main.startLifetime = 0.25f;
            main.startSpeed = 0f;
            main.startSize = 2.4f;
            main.startColor = Color.Lerp(color, Color.white, 0.6f);
            main.maxParticles = 2;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.3f));

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.01f);

            system.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            system.Play();
        }

        private static void SpawnYolkGlow(Transform parent, Color color)
        {
            ParticleSystem system = CreateSystem("Glow Dust", parent, out ParticleSystemRenderer renderer);
            renderer.sharedMaterial = GlowMaterial();

            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = new Color(color.r, color.g, color.b, 0.5f);
            main.gravityModifier = -0.08f;
            main.maxParticles = 24;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.15f);

            system.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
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
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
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

        private static Material GlowMaterial()
        {
            if (_glowMaterial) return _glowMaterial;
            _glowMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftTexture() };
            return _glowMaterial;
        }

        private static Material ShellMaterial(Color color)
        {
            if (_shellMaterial && _shellColor == color) return _shellMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!_shellMaterial) _shellMaterial = new Material(shader) { enableInstancing = true };
            _shellColor = color;
            _shellMaterial.SetColor("_BaseColor", color);
            _shellMaterial.color = color;
            _shellMaterial.SetFloat("_Metallic", 0.85f);
            _shellMaterial.SetFloat("_Smoothness", 0.75f);
            _shellMaterial.SetColor("_EmissionColor", color * 0.35f);
            _shellMaterial.EnableKeyword("_EMISSION");
            _shellMaterial.SetFloat("_Cull", 0f);
            return _shellMaterial;
        }

        private static Mesh ShardMesh()
        {
            if (_shardMesh) return _shardMesh;
            _shardMesh = new Mesh { name = "Egg Shard" };
            _shardMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.4f, 0f), new Vector3(0.55f, -0.3f, 0.05f), new Vector3(0.05f, 0.6f, -0.05f),
                new Vector3(-0.1f, 0f, 0.18f),
            };
            _shardMesh.triangles = new[] { 0, 1, 3, 1, 2, 3, 2, 0, 3, 0, 2, 1 };
            _shardMesh.RecalculateNormals();
            _shardMesh.RecalculateBounds();
            return _shardMesh;
        }

        private static Texture2D SoftTexture()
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
                float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                alpha = alpha * alpha;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }

            _softTexture.SetPixels32(pixels);
            _softTexture.Apply();
            return _softTexture;
        }
    }

    public sealed class GoldenEggFlashLight : MonoBehaviour
    {
        private const float Duration = 0.35f;
        private Light _light;
        private float _age;
        private float _intensity;

        public void Init(Color color)
        {
            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = color;
            _light.range = 6f;
            _intensity = 6f;
            _light.intensity = _intensity;
            _light.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (!_light) return;
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / Duration);
            _light.intensity = _intensity * (1f - t) * (1f - t);
            if (t < 1f) return;
            _light.enabled = false;
            enabled = false;
        }
    }
}
