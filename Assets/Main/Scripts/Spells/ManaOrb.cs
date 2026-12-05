using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Spells
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ManaCrystal), typeof(SphereCollider))]
    public sealed class ManaOrb : MonoBehaviour
    {
        private const int SparkCount = 3;

        [Header("Размеры")]
        [SerializeField, Min(0.05f), Tooltip("Радиус видимой сферы, м.")]
        private float _visualRadius = 0.28f;
        [SerializeField, Min(0.1f), Tooltip("Радиус триггера подбора, м. Больше видимой сферы — легче подобрать на скорости.")]
        private float _pickupRadius = 1.1f;

        [Header("Цвета")]
        [SerializeField] private Color _color = new(0.25f, 0.6f, 1f, 1f);
        [SerializeField] private Color _coreColor = new(0.8f, 0.95f, 1f, 1f);
        [SerializeField, Min(0f), Tooltip("Яркость свечения ядра (HDR, для Bloom).")]
        private float _coreGlow = 3f;

        [Header("Анимация")]
        [SerializeField, Min(0f)] private float _bobHeight = 0.15f;
        [SerializeField, Min(0f)] private float _bobSpeed = 0.5f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 1.6f;
        [SerializeField, Min(0f)] private float _sparkSpeed = 220f;

        [Header("Свет")]
        [SerializeField] private bool _light = true;
        [SerializeField, Min(0f)] private float _lightIntensity = 1.5f;
        [SerializeField, Min(0f)] private float _lightRange = 3.5f;

        [Header("Ресурсы (заполняет Tools/Level/Create Mana Orb Prefab)")]
        [SerializeField] private Mesh _sphereMesh;
        [SerializeField] private Material _coreMaterial;
        [SerializeField] private Material _glowMaterial;
        [SerializeField] private Material _shellMaterial;

        private ManaCrystal _crystal;
        private Transform _visual;
        private Transform _core;
        private Transform _shell;
        private Light _lamp;
        private readonly Transform[] _sparks = new Transform[SparkCount];
        private readonly TrailRenderer[] _trails = new TrailRenderer[SparkCount];
        private readonly Vector3[] _sparkAxes = new Vector3[SparkCount];
        private Material _coreInstance;
        private float _phase;
        private float _appear = 1f;
        private bool _built;

        private void Reset() => ApplyCollider();

        private void OnValidate() => ApplyCollider();

        private void Awake()
        {
            ApplyCollider();
            _crystal = GetComponent<ManaCrystal>();
            _crystal.Collected += OnCollected;
            _phase = Random.value * 10f;
            Build();
            _built = true;
        }

        private void OnDestroy()
        {
            if (_crystal) _crystal.Collected -= OnCollected;
            if (_coreInstance) Destroy(_coreInstance);
        }

        private void OnEnable()
        {
            if (!_built) return;
            _appear = 0f;
            foreach (TrailRenderer trail in _trails)
                if (trail) trail.Clear();
        }

        private void Update()
        {
            if (!_visual) return;
            float time = Time.time + _phase;
            _appear = Mathf.MoveTowards(_appear, 1f, Time.deltaTime * 2.5f);
            float appear = BackOut(_appear);

            _visual.localPosition = Vector3.up * (Mathf.Sin(time * _bobSpeed * Mathf.PI * 2f) * _bobHeight);
            _visual.localScale = Vector3.one * appear;

            float pulse = Mathf.Sin(time * _pulseSpeed * Mathf.PI * 2f) * 0.5f + 0.5f;
            if (_core)
            {
                _core.localScale = Vector3.one * (_visualRadius * 1.3f * (0.92f + pulse * 0.12f));
                _core.Rotate(0f, 40f * Time.deltaTime, 0f, Space.Self);
            }

            if (_shell)
            {
                _shell.localScale = Vector3.one * (_visualRadius * 2f * (1f + (1f - pulse) * 0.06f));
                _shell.Rotate(15f * Time.deltaTime, -25f * Time.deltaTime, 0f, Space.Self);
            }

            for (int i = 0; i < SparkCount; i++)
            {
                if (!_sparks[i]) continue;
                float angle = time * _sparkSpeed + i * 360f / SparkCount;
                Quaternion orbit = Quaternion.AngleAxis(angle, _sparkAxes[i]);
                Vector3 start = Vector3.Cross(_sparkAxes[i], Vector3.forward).normalized;
                if (start == Vector3.zero) start = Vector3.right;
                float radius = _visualRadius * (1.55f + Mathf.Sin(time * 1.3f + i) * 0.15f);
                _sparks[i].localPosition = orbit * start * radius;
            }

            if (_lamp) _lamp.intensity = _lightIntensity * (0.75f + pulse * 0.5f) * appear;
        }

        private void OnCollected() => ManaOrbBurst.Play(_visual ? _visual.position : transform.position, _color, _glowMaterial);

        private void ApplyCollider()
        {
            if (!TryGetComponent(out SphereCollider sphere)) return;
            sphere.isTrigger = true;
            sphere.center = Vector3.zero;
            sphere.radius = Mathf.Max(_pickupRadius, _visualRadius);
        }

        private void Build()
        {
            _visual = new GameObject("[Orb Visual]").transform;
            _visual.SetParent(transform, false);

            Mesh sphere = _sphereMesh ? _sphereMesh : FallbackSphere();
            Material glow = _glowMaterial ? _glowMaterial : ManaOrbBurst.FallbackGlow();

            _coreInstance = new Material(_coreMaterial ? _coreMaterial : ManaOrbBurst.FallbackCore());
            Color emission = _coreColor * _coreGlow;
            _coreInstance.SetColor("_BaseColor", Color.Lerp(_coreColor, _color, 0.3f));
            _coreInstance.SetColor("_EmissionColor", emission);
            _coreInstance.EnableKeyword("_EMISSION");
            _core = MakeMesh("Core", sphere, _coreInstance, _visualRadius * 1.3f);

            _shell = MakeMesh("Shell", sphere, _shellMaterial ? _shellMaterial : ManaOrbBurst.FallbackShell(), _visualRadius * 2f);
            _shell.GetComponent<MeshRenderer>().SetPropertyBlock(Tint(new Color(_color.r, _color.g, _color.b, 0.22f)));

            MakeHalo(glow);
            MakeMotes(glow);
            MakeSparks(glow);

            if (_light)
            {
                _lamp = _visual.gameObject.AddComponent<Light>();
                _lamp.type = LightType.Point;
                _lamp.color = _color;
                _lamp.range = _lightRange;
                _lamp.intensity = _lightIntensity;
                _lamp.shadows = LightShadows.None;
            }
        }

        private Transform MakeMesh(string name, Mesh mesh, Material material, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_visual, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        private void MakeHalo(Material glow)
        {
            ParticleSystem system = ManaOrbBurst.CreateSystem("Halo", _visual, glow, true);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 1.6f;
            main.startSpeed = 0f;
            main.startSize = _visualRadius * 5f;
            main.startColor = new Color(_color.r, _color.g, _color.b, 0.45f);
            main.maxParticles = 6;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 1.6f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.25f));

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = ManaOrbBurst.Fade(Color.white, 0.3f);
            system.Simulate(1.6f, true, true);
            system.Play();
        }

        private void MakeMotes(Material glow)
        {
            ParticleSystem system = ManaOrbBurst.CreateSystem("Motes", _visual, glow, true);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(_color, Color.white);
            main.maxParticles = 60;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 22f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = _visualRadius * 3f;
            shape.radiusThickness = 0f;

            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.radial = new ParticleSystem.MinMaxCurve(-_visualRadius * 2.2f);
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(1.5f);

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = ManaOrbBurst.Fade(Color.white, 0.4f);
            system.Simulate(1f, true, true);
            system.Play();
        }

        private void MakeSparks(Material glow)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(_color, 0.4f), new GradientColorKey(_color, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });

            for (int i = 0; i < SparkCount; i++)
            {
                _sparkAxes[i] = Quaternion.Euler(Random.Range(-70f, 70f), i * 120f, Random.Range(-70f, 70f)) * Vector3.up;
                var go = new GameObject("Spark " + i);
                go.transform.SetParent(_visual, false);
                var trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = glow;
                trail.time = 0.35f;
                trail.minVertexDistance = 0.02f;
                trail.widthMultiplier = _visualRadius * 0.25f;
                trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
                trail.colorGradient = gradient;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                _sparks[i] = go.transform;
                _trails[i] = trail;

                ParticleSystem head = ManaOrbBurst.CreateSystem("Head", go.transform, glow, true);
                ParticleSystem.MainModule main = head.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = 0.5f;
                main.startSpeed = 0f;
                main.startSize = _visualRadius * 0.6f;
                main.startColor = Color.Lerp(_color, Color.white, 0.5f);
                main.maxParticles = 4;
                ParticleSystem.EmissionModule emission = head.emission;
                emission.rateOverTime = 6f;
                ParticleSystem.ShapeModule shape = head.shape;
                shape.enabled = false;
                ParticleSystem.ColorOverLifetimeModule color = head.colorOverLifetime;
                color.enabled = true;
                color.color = ManaOrbBurst.Fade(Color.white, 0.2f);
                head.Play();
            }
        }

        private static MaterialPropertyBlock Tint(Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            block.SetColor("_RendererColor", color);
            return block;
        }

        private static float BackOut(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private static Mesh _fallbackSphere;

        private static Mesh FallbackSphere()
        {
            if (_fallbackSphere) return _fallbackSphere;
            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _fallbackSphere = primitive.GetComponent<MeshFilter>().sharedMesh;
            Destroy(primitive);
            return _fallbackSphere;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(_color.r, _color.g, _color.b, 0.9f);
            Gizmos.DrawWireSphere(transform.position, _visualRadius);
            Gizmos.color = new Color(_color.r, _color.g, _color.b, 0.25f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(_pickupRadius, _visualRadius));
        }
    }

    public static class ManaOrbBurst
    {
        private static Texture2D _softTexture;
        private static Material _fallbackGlow;
        private static Material _fallbackCore;
        private static Material _fallbackShell;

        public static void Play(Vector3 position, Color color, Material glow)
        {
            if (!glow) glow = FallbackGlow();
            var root = new GameObject("Mana Orb Burst");
            root.transform.position = position;

            ParticleSystem flash = CreateSystem("Flash", root.transform, glow, false);
            ParticleSystem.MainModule main = flash.main;
            main.startLifetime = 0.3f;
            main.startSpeed = 0f;
            main.startSize = 2.2f;
            main.startColor = Color.Lerp(color, Color.white, 0.5f);
            main.maxParticles = 2;
            ParticleSystem.ShapeModule shape = flash.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = flash.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.4f));
            ParticleSystem.ColorOverLifetimeModule fade = flash.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.01f);
            flash.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            flash.Play();

            ParticleSystem sparks = CreateSystem("Sparks", root.transform, glow, false);
            ParticleSystemRenderer renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 1.5f;
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.maxParticles = 60;
            shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = sparks.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.5f;
            limit.dampen = 0.15f;
            fade = sparks.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.02f);
            sparks.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });
            sparks.Play();

            ParticleSystem ring = CreateSystem("Ring", root.transform, glow, false);
            main = ring.main;
            main.startLifetime = 0.45f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f);
            main.startSize = 0.12f;
            main.startColor = color;
            main.maxParticles = 48;
            shape = ring.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;
            shape.radiusThickness = 0f;
            shape.arcMode = ParticleSystemShapeMultiModeValue.BurstSpread;
            shape.rotation = new Vector3(90f, 0f, 0f);
            fade = ring.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, 0.01f);
            ring.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
            ring.Play();

            Object.Destroy(root, 1.5f);
        }

        internal static ParticleSystem CreateSystem(string name, Transform parent, Material material, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = loop;
            main.playOnAwake = loop;
            main.duration = loop ? 1f : 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        internal static Gradient Fade(Color color, float fadeInEnd)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInEnd), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        internal static Material FallbackGlow()
        {
            if (_fallbackGlow) return _fallbackGlow;
            _fallbackGlow = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftTexture() };
            return _fallbackGlow;
        }

        internal static Material FallbackShell()
        {
            if (_fallbackShell) return _fallbackShell;
            _fallbackShell = new Material(Shader.Find("Sprites/Default"));
            return _fallbackShell;
        }

        internal static Material FallbackCore()
        {
            if (_fallbackCore) return _fallbackCore;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _fallbackCore = new Material(shader);
            _fallbackCore.SetFloat("_Smoothness", 0.9f);
            return _fallbackCore;
        }

        public static Texture2D CreateSoftTexture(int size = 64)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Mana Glow" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                alpha = alpha * alpha * (3f - 2f * alpha);
                alpha *= alpha;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D SoftTexture()
        {
            if (!_softTexture) _softTexture = CreateSoftTexture();
            return _softTexture;
        }
    }
}
