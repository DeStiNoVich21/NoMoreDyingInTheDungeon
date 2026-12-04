using Game.Combat;
using Game.Core;
using Game.Gameplay.Rollback;
using Game.Spells;
using UnityEngine;

namespace Game.Vfx
{
    public sealed class SpellImpactVfx : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Общий множитель количества частиц.")]
        private float _density = 1f;
        [SerializeField, Min(0f), Tooltip("Общий множитель размера эффектов.")]
        private float _scale = 1f;
        [SerializeField, Tooltip("Вспышки света на взрывах, монетке и молниях.")]
        private bool _lights = true;
        [SerializeField, Min(0)] private int _maxLights = 4;
        [SerializeField, Min(0.1f), Tooltip("Весь эффект телепорта молнии от каста до последней искры, сек: зарядка на цели + удар. Удар занимает то, что осталось после Teleport Delay.")]
        private float _teleportEffectTime = 0.4f;
        [SerializeField, Tooltip("По каким слоям искать поверхность для колец от взрывов.")]
        private LayerMask _surfaceMask = Physics.DefaultRaycastLayers;

        [Header("Следы на поверхностях")]
        [SerializeField, Tooltip("Шейдер проецируемых декалей (Game/Projected Decal), чтобы он попал в билд.")] private Shader _decalShader;
        [SerializeField, Min(0f), Tooltip("Сколько секунд лежат следы от взрывов.")] private float _scorchLifetime = 10f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд лежат следы от попаданий в стены.")] private float _markLifetime = 6f;
        [SerializeField, Min(0.01f)] private float _markFade = 1.5f;

        private enum Look { Sparks, Glow, Puff, Flash, Ring }

        private ParticleSystem[] _systems;
        private Material _particleMaterial;
        private Material _ringMaterial;
        private Material _lineMaterial;
        private Texture2D _softTexture;
        private Texture2D _ringTexture;
        private RollbackService _rollback;
        private int _activeLights;
        private GameObject _root;
        private float _chargeDelay;
        private float _strikeTime = 0.6f;

        private void Awake()
        {
            SurfaceDecals.SetShader(_decalShader);
            _softTexture = SoftTexture();
            _ringTexture = RingTexture();
            Shader shader = Shader.Find("Sprites/Default");
            _particleMaterial = new Material(shader) { mainTexture = _softTexture };
            _ringMaterial = new Material(shader) { mainTexture = _ringTexture };
            _lineMaterial = new Material(shader);

            var root = new GameObject("[Spell Impact Vfx]");
            _root = root;

            _systems = new ParticleSystem[5];
            _systems[(int)Look.Sparks] = CreateSystem(root.transform, "Sparks", _particleMaterial, ParticleSystemRenderMode.Stretch, 1.4f,
                Curve(1f, 0.2f), FadeOut(0.7f));
            _systems[(int)Look.Glow] = CreateSystem(root.transform, "Glow", _particleMaterial, ParticleSystemRenderMode.Billboard, -0.08f,
                Curve(1f, 0f), FadeOut(0.5f));
            _systems[(int)Look.Puff] = CreateSystem(root.transform, "Puff", _particleMaterial, ParticleSystemRenderMode.Billboard, -0.02f,
                Curve(0.6f, 1.8f), FadeInOut());
            _systems[(int)Look.Flash] = CreateSystem(root.transform, "Flash", _particleMaterial, ParticleSystemRenderMode.Billboard, 0f,
                Curve(0.7f, 1.3f), FadeOut(0.15f));
            _systems[(int)Look.Ring] = CreateSystem(root.transform, "Ring", _ringMaterial, ParticleSystemRenderMode.Billboard, 0f,
                Curve(0.15f, 1f), FadeOut(0.3f));
            _systems[(int)Look.Ring].GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;

            ParticleSystem.LimitVelocityOverLifetimeModule drag = _systems[(int)Look.Puff].limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 4f;
            ParticleSystem.LimitVelocityOverLifetimeModule sparkDrag = _systems[(int)Look.Sparks].limitVelocityOverLifetime;
            sparkDrag.enabled = true;
            sparkDrag.drag = 1.5f;
        }

        private void Start()
        {
            _rollback = FindFirstObjectByType<RollbackService>();
            if (_rollback) _rollback.Respawned += OnRespawned;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ProjectileImpactEvent>(OnImpact);
            EventBus.Subscribe<ExplosionEvent>(OnExplosion);
            EventBus.Subscribe<DeflectEvent>(OnDeflect);
            EventBus.Subscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Subscribe<KillEvent>(OnKill);
            EventBus.Subscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Subscribe<LightningChargeEvent>(OnLightningCharge);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ProjectileImpactEvent>(OnImpact);
            EventBus.Unsubscribe<ExplosionEvent>(OnExplosion);
            EventBus.Unsubscribe<DeflectEvent>(OnDeflect);
            EventBus.Unsubscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Unsubscribe<KillEvent>(OnKill);
            EventBus.Unsubscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Unsubscribe<LightningChargeEvent>(OnLightningCharge);
        }

        private void OnDestroy()
        {
            if (_rollback) _rollback.Respawned -= OnRespawned;
            if (_root) Destroy(_root);
            Destroy(_particleMaterial);
            Destroy(_ringMaterial);
            Destroy(_lineMaterial);
            Destroy(_softTexture);
            Destroy(_ringTexture);
        }

        private void OnImpact(ProjectileImpactEvent evt)
        {
            float s = evt.Kind == ProjectileImpactKind.Bounce ? 1f : 0.8f;
            Vector3 reflect = Vector3.Reflect(evt.Direction, evt.Normal);
            Vector3 p = evt.Point + evt.Normal * 0.05f;

            if (evt.Kind == ProjectileImpactKind.Expired) return;

            if (evt.Kind == ProjectileImpactKind.Target)
            {
                TargetHit(evt.Type, p, -evt.Direction);
                return;
            }

            WallMark(evt.Type, evt.Point, evt.Normal, s);

            switch (evt.Type)
            {
                case DamageType.Fire:
                    Burst(Look.Flash, p, 1, 0.9f * s, 0.9f * s, 0f, 0f, 0.08f, 0.1f, new Color(1f, 0.7f, 0.3f), new Color(1f, 0.5f, 0.15f));
                    Cone(Look.Sparks, p, reflect, 70f, 16, 0.05f * s, 0.09f * s, 6f, 13f, 0.2f, 0.45f, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.45f, 0.1f));
                    Cone(Look.Glow, p, evt.Normal, 80f, 6, 0.06f, 0.12f, 0.5f, 2f, 0.5f, 1f, new Color(1f, 0.6f, 0.2f), new Color(1f, 0.3f, 0.05f));
                    Cone(Look.Puff, p, evt.Normal, 50f, 3, 0.4f * s, 0.7f * s, 0.4f, 1.2f, 0.6f, 1f, new Color(0.25f, 0.22f, 0.2f, 0.5f), new Color(0.15f, 0.13f, 0.12f, 0.4f));
                    break;
                case DamageType.Wind:
                    FittedRing(evt.Point, evt.Normal, 1.6f * s, 0.25f, new Color(0.85f, 0.97f, 1f, 0.8f));
                    Plane(Look.Puff, p, evt.Normal, 10, 0.35f * s, 0.6f * s, 3f, 6f, 0.35f, 0.6f, new Color(0.85f, 0.97f, 1f, 0.45f), new Color(0.65f, 0.9f, 1f, 0.3f));
                    Cone(Look.Glow, p, reflect, 40f, 6, 0.04f, 0.07f, 4f, 8f, 0.2f, 0.35f, new Color(0.9f, 1f, 1f), new Color(0.6f, 0.9f, 1f));
                    break;
                case DamageType.Stone:
                    Cone(Look.Puff, p, evt.Normal, 60f, 8, 0.4f * s, 0.8f * s, 1f, 3f, 0.6f, 1.1f, new Color(0.62f, 0.58f, 0.52f, 0.7f), new Color(0.45f, 0.42f, 0.38f, 0.6f));
                    Cone(Look.Sparks, p, reflect, 75f, 12, 0.07f, 0.12f, 3f, 7f, 0.4f, 0.8f, new Color(0.4f, 0.37f, 0.33f), new Color(0.25f, 0.23f, 0.2f));
                    FittedRing(evt.Point, evt.Normal, 1.1f * s, 0.3f, new Color(0.7f, 0.66f, 0.6f, 0.6f));
                    break;
                case DamageType.Lightning:
                    Burst(Look.Flash, p, 1, 1.1f * s, 1.1f * s, 0f, 0f, 0.06f, 0.08f, new Color(0.85f, 0.95f, 1f), new Color(0.6f, 0.8f, 1f));
                    Cone(Look.Sparks, p, reflect, 85f, 20, 0.03f, 0.06f, 10f, 20f, 0.08f, 0.22f, new Color(0.9f, 0.97f, 1f), new Color(0.45f, 0.65f, 1f));
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 along = Vector3.ProjectOnPlane(Random.onUnitSphere, evt.Normal).normalized;
                        Arc(p, p + along * Random.Range(0.6f, 1.2f) * s, 4, 0.15f, 0.04f, 0.12f, new Color(0.7f, 0.85f, 1f));
                    }
                    Light(p, new Color(0.6f, 0.8f, 1f), 3f, 4f, 0.1f);
                    break;
                default:
                    Cone(Look.Sparks, p, reflect, 60f, 8, 0.04f, 0.07f, 5f, 10f, 0.15f, 0.3f, Color.white, new Color(1f, 0.9f, 0.7f));
                    break;
            }
        }

        private void WallMark(DamageType type, Vector3 point, Vector3 normal, float scale)
        {
            (SurfaceDecals.Kind kind, float size, Color color) = type switch
            {
                DamageType.Fire => (SurfaceDecals.Kind.Scorch, 0.7f, new Color(1f, 1f, 1f, 0.75f)),
                DamageType.Stone => (SurfaceDecals.Kind.Chip, 0.8f, new Color(1f, 1f, 1f, 0.85f)),
                DamageType.Lightning => (SurfaceDecals.Kind.Scorch, 0.5f, new Color(0.8f, 0.85f, 1f, 0.6f)),
                _ => (SurfaceDecals.Kind.Chip, 0f, Color.clear),
            };
            if (size <= 0f) return;
            SurfaceDecals.Spawn(point, normal, size * scale * _scale, kind, color, _markLifetime, _markFade);
        }

        private void ExplosionMark(DamageType type, Vector3 point, float radius)
        {
            (SurfaceDecals.Kind kind, float size, Color color) = type switch
            {
                DamageType.Fire => (SurfaceDecals.Kind.Scorch, 1.4f, new Color(1f, 1f, 1f, 0.9f)),
                DamageType.Stone => (SurfaceDecals.Kind.Crack, 1.2f, Color.white),
                DamageType.Lightning => (SurfaceDecals.Kind.Scorch, 1f, new Color(0.8f, 0.85f, 1f, 0.75f)),
                DamageType.Explosion => (SurfaceDecals.Kind.Scorch, 1.4f, new Color(1f, 1f, 1f, 0.9f)),
                _ => (SurfaceDecals.Kind.Scorch, 0f, Color.clear),
            };
            if (size <= 0f) return;
            SurfaceDecals.SpawnOnSurface(point, Mathf.Max(0.6f, radius * 0.6f), _surfaceMask, radius * size * _scale, kind, color,
                _scorchLifetime, _markFade);
        }

        private void TargetHit(DamageType type, Vector3 p, Vector3 back)
        {
            (Color a, Color b) = Palette(type);
            Burst(Look.Flash, p, 1, 0.7f, 0.8f, 0f, 0f, 0.06f, 0.08f, a, b);
            Cone(Look.Sparks, p, back, 60f, 10, 0.04f, 0.08f, 5f, 11f, 0.15f, 0.3f, a, b);
        }

        private void OnExplosion(ExplosionEvent evt)
        {
            float r = Mathf.Max(0.5f, evt.Radius);
            Vector3 p = evt.Point;
            ExplosionMark(evt.Type, p, r);
            switch (evt.Type)
            {
                case DamageType.Fire:
                    Burst(Look.Flash, p, 2, r * 1.2f, r * 1.6f, 0f, 0f, 0.12f, 0.16f, new Color(1f, 0.85f, 0.5f), new Color(1f, 0.5f, 0.15f));
                    Burst(Look.Sparks, p, 36, 0.06f, 0.12f, r * 3f, r * 6f, 0.3f, 0.7f, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.08f));
                    Burst(Look.Glow, p, 18, 0.1f, 0.2f, r * 0.5f, r * 1.5f, 0.6f, 1.2f, new Color(1f, 0.6f, 0.2f), new Color(1f, 0.25f, 0.05f));
                    Burst(Look.Puff, p, 10, r * 0.4f, r * 0.8f, r * 0.6f, r * 1.4f, 0.8f, 1.4f, new Color(0.22f, 0.2f, 0.18f, 0.55f), new Color(0.12f, 0.11f, 0.1f, 0.45f));
                    Light(p, new Color(1f, 0.6f, 0.25f), 6f, r * 3f, 0.25f);
                    break;
                case DamageType.Wind:
                    SurfaceRing(p, r * 2f, 0.35f, new Color(0.85f, 0.97f, 1f, 0.8f));
                    Burst(Look.Puff, p, 16, r * 0.3f, r * 0.6f, r * 3f, r * 5f, 0.4f, 0.7f, new Color(0.85f, 0.97f, 1f, 0.4f), new Color(0.65f, 0.9f, 1f, 0.3f));
                    break;
                case DamageType.Lightning:
                    Burst(Look.Flash, p, 1, r * 1.3f, r * 1.5f, 0f, 0f, 0.08f, 0.1f, new Color(0.9f, 0.97f, 1f), new Color(0.6f, 0.8f, 1f));
                    Burst(Look.Sparks, p, 30, 0.03f, 0.07f, r * 5f, r * 9f, 0.1f, 0.3f, new Color(0.9f, 0.97f, 1f), new Color(0.45f, 0.65f, 1f));
                    for (int i = 0; i < 5; i++)
                        Arc(p, p + Random.onUnitSphere * r * Random.Range(0.8f, 1.4f), 5, r * 0.25f, 0.05f, 0.14f, new Color(0.7f, 0.85f, 1f));
                    Light(p, new Color(0.6f, 0.8f, 1f), 5f, r * 3f, 0.15f);
                    break;
                case DamageType.Stone:
                    SurfaceRing(p, r * 1.6f, 0.4f, new Color(0.7f, 0.66f, 0.6f, 0.6f));
                    Burst(Look.Puff, p, 12, r * 0.3f, r * 0.6f, r * 1f, r * 2f, 0.7f, 1.2f, new Color(0.62f, 0.58f, 0.52f, 0.6f), new Color(0.45f, 0.42f, 0.38f, 0.5f));
                    break;
                default:
                    Burst(Look.Flash, p, 1, r, r * 1.2f, 0f, 0f, 0.1f, 0.12f, Color.white, new Color(1f, 0.9f, 0.7f));
                    Burst(Look.Sparks, p, 20, 0.05f, 0.1f, r * 3f, r * 6f, 0.2f, 0.5f, Color.white, new Color(1f, 0.85f, 0.6f));
                    break;
            }
        }

        private void OnDeflect(DeflectEvent evt)
        {
            (Color a, Color b) = Palette(evt.Type);
            float stack = 1f + Mathf.Min(evt.CountOnDeflector - 1, 5) * 0.15f;
            Vector3 p = evt.Point;
            Color gold = new(1f, 0.92f, 0.6f);

            Burst(Look.Flash, p, 1, 2.2f * stack, 2.6f * stack, 0f, 0f, 0.12f, 0.14f, Color.white, gold);
            Burst(Look.Flash, p, 1, 1.1f * stack, 1.3f * stack, 0f, 0f, 0.2f, 0.24f, a, b);
            Burst(Look.Ring, p, 1, 3f * stack, 3.4f * stack, 0f, 0f, 0.25f, 0.28f, gold, Color.white);
            Burst(Look.Sparks, p, Mathf.RoundToInt(22 * stack), 0.04f, 0.08f, 8f, 16f, 0.15f, 0.35f, gold, a);
            Burst(Look.Glow, p, 8, 0.08f, 0.14f, 1f, 3f, 0.4f, 0.7f, gold, a);
            Tracer(p, evt.Target, 0.08f * stack, 0.14f, gold, a);
            Light(p, gold, 6f * stack, 6f, 0.18f);
        }

        private void OnChainJump(ChainJumpEvent evt)
        {
            Color color = new(0.7f, 0.85f, 1f);
            float length = Vector3.Distance(evt.From, evt.To);
            int segments = Mathf.Clamp(Mathf.RoundToInt(length * 1.5f), 4, 16);
            Arc(evt.From, evt.To, segments, Mathf.Min(0.6f, length * 0.08f), 0.08f, 0.18f, color);
            Arc(evt.From, evt.To, segments, Mathf.Min(0.4f, length * 0.06f), 0.04f, 0.12f, Color.white);
            Burst(Look.Flash, evt.To, 1, 0.8f, 1f, 0f, 0f, 0.07f, 0.09f, Color.white, color);
            Burst(Look.Sparks, evt.To, 10, 0.03f, 0.06f, 6f, 12f, 0.08f, 0.2f, Color.white, color);
            Light(evt.To, color, 3f, 4f, 0.12f);
        }

        private void OnKill(KillEvent evt)
        {
            HealthComponent target = evt.Hit.Target;
            if (!target || target.Team != Team.Enemy) return;

            Vector3 p = Center(target);
            (Color a, Color b) = Palette(evt.Hit.Type);
            Color soul = new(1f, 0.9f, 0.55f);
            Burst(Look.Flash, p, 1, 1.6f, 2f, 0f, 0f, 0.1f, 0.14f, Color.white, a);
            Burst(Look.Sparks, p, 26, 0.05f, 0.1f, 6f, 12f, 0.25f, 0.5f, a, b);
            Burst(Look.Ring, p, 1, 2.5f, 3f, 0f, 0f, 0.3f, 0.35f, a, soul);
            Cone(Look.Glow, p, Vector3.up, 25f, 14, 0.08f, 0.16f, 1.5f, 4f, 0.8f, 1.4f, soul, new Color(1f, 0.75f, 0.35f));
        }

        private void OnLightningCharge(LightningChargeEvent evt)
        {
            _chargeDelay = Mathf.Min(evt.Delay, _teleportEffectTime - 0.05f);
            if (evt.Target) StartCoroutine(Charge(evt.Target, _chargeDelay));
        }

        private System.Collections.IEnumerator Charge(HealthComponent target, float delay)
        {
            Color color = new(0.6f, 0.8f, 1f);
            float nextArc = 0f;
            for (float t = 0f; t < delay && target; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / delay);
                Bounds bounds = TargetBounds(target);
                float radius = Mathf.Max(0.4f, bounds.extents.magnitude);
                int glow = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1f, 4f, k) * _density));
                for (int i = 0; i < glow; i++)
                {
                    Vector3 offset = Random.onUnitSphere * radius;
                    Emit(Look.Glow, bounds.center + offset, -offset * Random.Range(1f, 2f), Random.Range(0.06f, 0.12f) * (1f + k),
                        Mathf.Min(Random.Range(0.15f, 0.3f), _teleportEffectTime - t), Color.Lerp(color, Color.white, Random.value * k));
                }

                if (t >= nextArc)
                {
                    nextArc = t + Mathf.Lerp(0.08f, 0.03f, k);
                    Vector3 a = bounds.center + Random.onUnitSphere * radius;
                    Vector3 b = bounds.center + Random.onUnitSphere * radius;
                    Arc(a, b, 4, radius * 0.25f, Mathf.Lerp(0.02f, 0.05f, k), 0.06f, Color.Lerp(color, Color.white, k));
                }

                yield return null;
            }
        }

        private void Strike(HealthComponent target, Vector3 fallback)
        {
            Bounds bounds = target ? TargetBounds(target) : new Bounds(fallback, Vector3.one);
            Vector3 center = bounds.center;
            Color color = new(0.6f, 0.8f, 1f);
            float k = _strikeTime / 0.6f;
            Vector3 sky = center + Vector3.up * 14f + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));

            Bolt(sky, center, 0.22f, 0.22f * k, color);
            Bolt(sky, center, 0.09f, 0.16f * k, Color.white);

            Burst(Look.Flash, center, 1, 3f, 3.6f, 0f, 0f, 0.1f * k, 0.12f * k, Color.white, color);
            Burst(Look.Flash, center, 1, 1.4f, 1.8f, 0f, 0f, 0.22f * k, 0.26f * k, color, Color.white);
            Burst(Look.Sparks, center, 34, 0.04f, 0.09f, 9f, 20f, 0.12f * k, 0.35f * k, Color.white, new Color(0.45f, 0.65f, 1f));
            Burst(Look.Glow, center, 14, 0.08f, 0.16f, 1f, 4f, 0.3f * k, 0.6f * k, Color.white, color);

            if (SurfaceProbe.TryFind(new Vector3(center.x, bounds.min.y + 0.2f, center.z), 2f, _surfaceMask, out RaycastHit ground))
            {
                Vector3 normal = ground.normal;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 along = Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized;
                    Arc(ground.point + normal * 0.05f, ground.point + normal * 0.05f + along * Random.Range(1.2f, 2.6f), 6, 0.25f, 0.05f, 0.18f * k, color);
                }
                FittedRing(ground.point, normal, 3.5f, 0.3f * k, new Color(0.75f, 0.9f, 1f, 0.9f));
            }

            Light(center, color, 8f, 10f, 0.25f * k);
        }

        private void Bolt(Vector3 from, Vector3 to, float width, float life, Color color)
        {
            float length = Vector3.Distance(from, to);
            int segments = Mathf.Clamp(Mathf.RoundToInt(length * 1.2f), 6, 24);
            Arc(from, to, segments, length * 0.06f, width, life, color);
            for (int i = 0; i < 2; i++)
            {
                Vector3 start = Vector3.Lerp(from, to, Random.Range(0.25f, 0.7f));
                Vector3 end = start + (Random.onUnitSphere + Vector3.down).normalized * length * Random.Range(0.15f, 0.3f);
                Arc(start, end, 5, length * 0.03f, width * 0.5f, life * 0.8f, color);
            }
        }

        private static Bounds TargetBounds(HealthComponent target)
        {
            var colliders = target.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0) return new Bounds(target.transform.position + Vector3.up, Vector3.one);
            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
                if (!colliders[i].isTrigger) bounds.Encapsulate(colliders[i].bounds);
            return bounds;
        }

        private void OnTeleport(LightningTeleportEvent evt)
        {
            _strikeTime = Mathf.Max(0.05f, _teleportEffectTime - _chargeDelay);
            _chargeDelay = 0f;
            Strike(evt.Target, evt.To + Vector3.up);
            Color color = new(0.7f, 0.85f, 1f);
            float k = _strikeTime / 0.6f;
            Burst(Look.Flash, evt.From + Vector3.up, 1, 1.5f, 1.8f, 0f, 0f, 0.1f * k, 0.12f * k, Color.white, color);
            Burst(Look.Glow, evt.From + Vector3.up, 16, 0.06f, 0.12f, 1f, 3f, 0.3f * k, 0.6f * k, Color.white, color);
            Arc(evt.From + Vector3.up, evt.To + Vector3.up, 12, 0.5f, 0.1f, 0.3f * k, color);
        }

        private void OnRespawned(DeathContext context)
        {
            SurfaceDecals.Clear();
            Transform player = transform.root;
            Vector3 feet = player.position;
            Color gold = new(1f, 0.88f, 0.5f);
            Ring(feet + Vector3.up * 0.05f, Vector3.up, 4f, 0.6f, gold);
            Ring(feet + Vector3.up * 0.05f, Vector3.up, 2.5f, 0.45f, Color.white);
            for (int i = 0; i < Mathf.RoundToInt(36 * _density); i++)
            {
                Vector2 c = Random.insideUnitCircle.normalized * Random.Range(0.6f, 1.3f);
                Emit(Look.Glow, feet + new Vector3(c.x, Random.Range(0f, 0.4f), c.y), Vector3.up * Random.Range(2f, 5f),
                    Random.Range(0.08f, 0.16f), Random.Range(0.7f, 1.2f), Color.Lerp(gold, Color.white, Random.value));
            }
            Light(feet + Vector3.up, gold, 4f, 6f, 0.5f);
        }

        private void Burst(Look look, Vector3 p, int count, float sizeMin, float sizeMax, float speedMin, float speedMax,
            float lifeMin, float lifeMax, Color a, Color b)
        {
            int n = Count(count, look);
            for (int i = 0; i < n; i++)
            {
                Vector3 velocity = Random.onUnitSphere * Random.Range(speedMin, speedMax) * _scale;
                Emit(look, p, velocity, Random.Range(sizeMin, sizeMax), Random.Range(lifeMin, lifeMax), Color.Lerp(a, b, Random.value));
            }
        }

        private void Cone(Look look, Vector3 p, Vector3 axis, float angle, int count, float sizeMin, float sizeMax,
            float speedMin, float speedMax, float lifeMin, float lifeMax, Color a, Color b)
        {
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.up;
            Quaternion basis = Quaternion.LookRotation(axis.normalized);
            int n = Count(count, look);
            for (int i = 0; i < n; i++)
            {
                Vector3 direction = basis * Quaternion.Euler(Random.Range(-angle, angle), Random.Range(-angle, angle), 0f) * Vector3.forward;
                Emit(look, p, direction * Random.Range(speedMin, speedMax) * _scale, Random.Range(sizeMin, sizeMax),
                    Random.Range(lifeMin, lifeMax), Color.Lerp(a, b, Random.value));
            }
        }

        private void Plane(Look look, Vector3 p, Vector3 normal, int count, float sizeMin, float sizeMax,
            float speedMin, float speedMax, float lifeMin, float lifeMax, Color a, Color b)
        {
            int n = Count(count, look);
            for (int i = 0; i < n; i++)
            {
                Vector3 direction = Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized + normal * 0.15f;
                Emit(look, p, direction * Random.Range(speedMin, speedMax) * _scale, Random.Range(sizeMin, sizeMax),
                    Random.Range(lifeMin, lifeMax), Color.Lerp(a, b, Random.value));
            }
        }

        private void FittedRing(Vector3 point, Vector3 normal, float size, float life, Color color)
        {
            float radius = SurfaceProbe.FitRadius(point, normal, size * 0.5f, _surfaceMask, 0.15f);
            if (radius > 0f) Ring(point + normal * 0.05f, normal, radius * 2f, life, color);
        }

        private void SurfaceRing(Vector3 p, float size, float life, Color color)
        {
            if (SurfaceProbe.TryFind(p, Mathf.Max(0.5f, size * 0.4f), _surfaceMask, out RaycastHit hit))
            {
                float radius = SurfaceProbe.FitRadius(hit.point, hit.normal, size * 0.5f, _surfaceMask);
                if (radius > 0f)
                {
                    Ring(hit.point + hit.normal * 0.05f, hit.normal, radius * 2f, life, color);
                }
            }
        }

        private void Ring(Vector3 p, Vector3 normal, float size, float life, Color color) =>
            Emit(Look.Ring, p, Vector3.zero, size, life, color, Quaternion.LookRotation(normal).eulerAngles);

        private void Emit(Look look, Vector3 p, Vector3 velocity, float size, float life, Color color, Vector3? rotation = null)
        {
            ParticleSystem system = _systems[(int)look];
            if (!system) return;
            var emit = new ParticleSystem.EmitParams
            {
                position = p,
                velocity = velocity,
                startSize = size * _scale,
                startLifetime = life,
                startColor = color,
            };
            if (rotation.HasValue) emit.rotation3D = rotation.Value;
            else if (look == Look.Ring)
            {
                Camera camera = Camera.main;
                Vector3 toCamera = camera ? camera.transform.position - p : Vector3.up;
                emit.rotation3D = Quaternion.LookRotation(-toCamera).eulerAngles;
            }
            else if (look != Look.Sparks) emit.rotation = Random.Range(0f, 360f);
            system.Emit(emit, 1);
        }

        private int Count(int count, Look look) =>
            look is Look.Flash or Look.Ring ? count : Mathf.Max(1, Mathf.RoundToInt(count * _density));

        private void Arc(Vector3 from, Vector3 to, int segments, float jitter, float width, float life, Color color)
        {
            var go = new GameObject("Arc");
            var line = go.AddComponent<LineRenderer>();
            SetupLine(line, width, color);
            line.positionCount = segments + 1;
            Vector3 dir = to - from;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 offset = i == 0 || i == segments ? Vector3.zero : Random.insideUnitSphere * jitter * _scale;
                line.SetPosition(i, Vector3.Lerp(from, to, t) + offset);
            }
            go.AddComponent<FadingLine>().Init(line, life);
        }

        private void Tracer(Vector3 from, Vector3 to, float width, float life, Color a, Color b)
        {
            var go = new GameObject("Tracer");
            var line = go.AddComponent<LineRenderer>();
            SetupLine(line, width, a);
            line.endColor = b;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            go.AddComponent<FadingLine>().Init(line, life);
        }

        private void SetupLine(LineRenderer line, float width, Color color)
        {
            line.sharedMaterial = _lineMaterial;
            line.useWorldSpace = true;
            line.widthMultiplier = width * _scale;
            line.numCapVertices = 2;
            line.startColor = color;
            line.endColor = color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        private void Light(Vector3 p, Color color, float intensity, float range, float life)
        {
            if (!_lights || _activeLights >= _maxLights) return;
            var go = new GameObject("Flash Light");
            go.transform.position = p;
            var light = go.AddComponent<UnityEngine.Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            _activeLights++;
            go.AddComponent<FadingLight>().Init(light, life, () => _activeLights--);
        }

        private static Vector3 Center(HealthComponent target)
        {
            var collider = target.GetComponentInChildren<Collider>();
            return collider ? collider.bounds.center : target.transform.position + Vector3.up;
        }

        private static (Color, Color) Palette(DamageType type) => type switch
        {
            DamageType.Fire => (new Color(1f, 0.85f, 0.4f), new Color(1f, 0.4f, 0.08f)),
            DamageType.Wind => (new Color(0.9f, 1f, 1f), new Color(0.55f, 0.85f, 1f)),
            DamageType.Stone => (new Color(0.75f, 0.7f, 0.62f), new Color(0.4f, 0.37f, 0.33f)),
            DamageType.Lightning => (new Color(0.9f, 0.97f, 1f), new Color(0.45f, 0.65f, 1f)),
            _ => (Color.white, new Color(1f, 0.85f, 0.6f)),
        };

        private static ParticleSystem CreateSystem(Transform parent, string name, Material material, ParticleSystemRenderMode mode,
            float gravity, AnimationCurve size, Gradient color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 3000;
            main.startRotation3D = mode == ParticleSystemRenderMode.Billboard && name == "Ring";

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule sizeModule = system.sizeOverLifetime;
            sizeModule.enabled = true;
            sizeModule.size = new ParticleSystem.MinMaxCurve(1f, size);

            ParticleSystem.ColorOverLifetimeModule colorModule = system.colorOverLifetime;
            colorModule.enabled = true;
            colorModule.color = color;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mode;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Stretch)
            {
                renderer.velocityScale = 0.04f;
                renderer.lengthScale = 2f;
            }

            system.Play();
            return system;
        }

        private static AnimationCurve Curve(float from, float to) => AnimationCurve.EaseInOut(0f, from, 1f, to);

        private static Gradient FadeOut(float holdUntil)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Gradient FadeInOut()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Texture2D SoftTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(d * d * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static Texture2D RingTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.12f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private sealed class FadingLine : MonoBehaviour
        {
            private LineRenderer _line;
            private float _life, _age;
            private Color _start, _end;

            public void Init(LineRenderer line, float life)
            {
                _line = line;
                _life = Mathf.Max(0.01f, life);
                _start = line.startColor;
                _end = line.endColor;
            }

            private void Update()
            {
                _age += Time.deltaTime;
                float k = 1f - _age / _life;
                if (k <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
                _line.startColor = new Color(_start.r, _start.g, _start.b, _start.a * k);
                _line.endColor = new Color(_end.r, _end.g, _end.b, _end.a * k);
            }
        }

        private sealed class FadingLight : MonoBehaviour
        {
            private UnityEngine.Light _light;
            private float _life, _age, _intensity;
            private System.Action _done;

            public void Init(UnityEngine.Light light, float life, System.Action done)
            {
                _light = light;
                _life = Mathf.Max(0.01f, life);
                _intensity = light.intensity;
                _done = done;
            }

            private void Update()
            {
                _age += Time.deltaTime;
                float k = 1f - _age / _life;
                if (k <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
                _light.intensity = _intensity * k * k;
            }

            private void OnDestroy() => _done?.Invoke();
        }
    }
}
