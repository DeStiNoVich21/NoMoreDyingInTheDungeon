using System.Collections;
using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Vfx
{
    public sealed class DeathDissolveFx : MonoBehaviour
    {
        [SerializeField, Tooltip("Game/Toon. Пусто — ищется по имени.")] private Shader _toonShader;
        [SerializeField, Tooltip("Растворять тех, кого убил кто угодно, а не только игрок.")] private bool _anyKiller = true;

        [Header("Тайминг")]
        [SerializeField, Min(0f), Tooltip("Белая вспышка в момент смерти, сек.")] private float _flashTime = 0.1f;
        [SerializeField, Min(0.05f), Tooltip("Само растворение, сек.")] private float _dissolveTime = 0.85f;
        [SerializeField, Tooltip("Кривая растворения по времени.")]
        private AnimationCurve _curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Вид")]
        [SerializeField, Min(0.01f), Tooltip("Размер пятен растворения, 1/м. Больше — мельче пятна.")] private float _noiseScale = 5f;
        [SerializeField, Range(0.001f, 0.3f)] private float _edgeWidth = 0.08f;
        [SerializeField, Min(0f), Tooltip("Яркость светящейся кромки (HDR, для bloom).")] private float _edgeIntensity = 4f;
        [SerializeField, Tooltip("Насколько тело всплывает вверх, пока растворяется, м.")] private float _rise = 0.35f;
        [SerializeField, Tooltip("Отлёт по направлению удара, м.")] private float _push = 0.4f;
        [SerializeField, Range(0f, 1f), Tooltip("Насколько тело темнеет к концу, как обугливается.")] private float _char = 0.55f;
        [SerializeField, Min(0), Tooltip("Искры с кромки за всё растворение.")] private int _embers = 26;

        private static readonly int DissolveId = Shader.PropertyToID("_DissolveAmount");
        private static readonly int EdgeColorId = Shader.PropertyToID("_DissolveEdgeColor");
        private static readonly int EdgeWidthId = Shader.PropertyToID("_DissolveEdgeWidth");
        private static readonly int ScaleId = Shader.PropertyToID("_DissolveScale");
        private static readonly int FlashId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int TintId = Shader.PropertyToID("_TintColor");

        private readonly Dictionary<Material, Material> _converted = new();
        private ParticleSystem _sparks;
        private Material _sparkMaterial;

        private void Awake()
        {
            if (!_toonShader) _toonShader = Shader.Find("Game/Toon");
        }

        private void OnEnable() => EventBus.Subscribe<KillEvent>(OnKill);

        private void OnDisable() => EventBus.Unsubscribe<KillEvent>(OnKill);

        private void OnDestroy()
        {
            foreach (Material material in _converted.Values)
                if (material) Destroy(material);
            if (_sparkMaterial) Destroy(_sparkMaterial);
            if (_sparks) Destroy(_sparks.gameObject);
        }

        private void OnKill(KillEvent evt)
        {
            HealthComponent target = evt.Hit.Target;
            if (!_toonShader || !target || target.Team != Team.Enemy) return;
            if (!_anyKiller && evt.Hit.AttackerTeam != Team.Player) return;
            Spawn(target, evt.Hit);
        }

        public void Spawn(HealthComponent target, HitInfo hit)
        {
            var root = new GameObject($"{target.name} (Dissolve)");
            var parts = new List<Renderer>();
            var baked = new List<Mesh>();
            Bounds bounds = default;
            bool hasBounds = false;

            foreach (Renderer source in target.GetComponentsInChildren<Renderer>())
            {
                if (!source.enabled || !source.gameObject.activeInHierarchy || IsOverlay(source)) continue;
                Renderer copy = Copy(source, root.transform, baked);
                if (!copy) continue;
                parts.Add(copy);
                if (hasBounds) bounds.Encapsulate(source.bounds);
                else
                {
                    bounds = source.bounds;
                    hasBounds = true;
                }
            }

            if (parts.Count == 0)
            {
                Destroy(root);
                foreach (Mesh mesh in baked) Destroy(mesh);
                return;
            }

            StartCoroutine(Animate(root, parts, baked, bounds, hit));
        }

        private Renderer Copy(Renderer source, Transform parent, List<Mesh> baked)
        {
            Mesh mesh;
            Transform from = source.transform;
            var go = new GameObject(source.name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(from.position, from.rotation);
            go.layer = source.gameObject.layer;

            if (source is SkinnedMeshRenderer skinned && skinned.sharedMesh)
            {
                mesh = new Mesh { name = skinned.sharedMesh.name + " (Baked)" };
                skinned.BakeMesh(mesh, true);
                baked.Add(mesh);
                go.transform.localScale = Vector3.one;
            }
            else if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
            {
                mesh = filter.sharedMesh;
                go.transform.localScale = from.lossyScale;
            }
            else
            {
                Destroy(go);
                return null;
            }

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Material[] materials = source.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = Convert(materials[i]);
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = source.shadowCastingMode;
            return renderer;
        }

        private Material Convert(Material source)
        {
            if (!source) return null;
            if (source.shader == _toonShader) return source;
            if (_converted.TryGetValue(source, out Material converted) && converted) return converted;

            converted = new Material(_toonShader) { name = source.name + " (Dissolve)" };
            string baseName = source.HasProperty("_BaseMap") ? "_BaseMap" : source.HasProperty("_MainTex") ? "_MainTex" : null;
            if (baseName != null)
            {
                converted.SetTexture("_BaseMap", source.GetTexture(baseName));
                converted.SetTextureScale("_BaseMap", source.GetTextureScale(baseName));
                converted.SetTextureOffset("_BaseMap", source.GetTextureOffset(baseName));
            }

            if (source.HasColor("_BaseColor")) converted.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            else if (source.HasColor("_Color")) converted.SetColor("_BaseColor", source.GetColor("_Color"));

            if (source.IsKeywordEnabled("_EMISSION") && source.HasColor("_EmissionColor"))
            {
                converted.EnableKeyword("_EMISSION");
                converted.SetFloat("_UseEmission", 1f);
                converted.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
                if (source.HasProperty("_EmissionMap") && source.GetTexture("_EmissionMap"))
                    converted.SetTexture("_EmissionMap", source.GetTexture("_EmissionMap"));
            }

            converted.SetFloat("_AmbientStrength", 0.45f);
            converted.SetFloat("_OutlineSize", 0f);
            _converted[source] = converted;
            return converted;
        }

        private IEnumerator Animate(GameObject root, List<Renderer> parts, List<Mesh> baked, Bounds bounds, HitInfo hit)
        {
            Color edge = EdgeColor(hit.Type) * _edgeIntensity;
            edge.a = 1f;
            var block = new MaterialPropertyBlock();
            Vector3 start = root.transform.position;
            Vector3 push = hit.Direction.sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(hit.Direction, Vector3.up).normalized * _push : Vector3.zero;
            float size = Mathf.Max(0.5f, bounds.extents.magnitude);
            int embersLeft = _embers;
            float total = _flashTime + _dissolveTime;

            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float flash = _flashTime > 0f ? 1f - Mathf.Clamp01(t / _flashTime) : 0f;
                float k = Mathf.Clamp01((t - _flashTime) / _dissolveTime);
                float amount = _curve.Evaluate(k);
                float ease = 1f - (1f - k) * (1f - k);
                root.transform.position = start + Vector3.up * (_rise * ease) + push * ease;

                Color tint = new(0.25f, 0.18f, 0.15f, _char * k);
                foreach (Renderer part in parts)
                {
                    if (!part) continue;
                    float scale = _noiseScale * Mathf.Max(0.01f, part.transform.lossyScale.x);
                    part.GetPropertyBlock(block);
                    block.SetFloat(DissolveId, amount);
                    block.SetColor(EdgeColorId, edge);
                    block.SetFloat(EdgeWidthId, _edgeWidth);
                    block.SetFloat(ScaleId, scale);
                    block.SetFloat(FlashId, flash * flash);
                    block.SetColor(FlashColorId, Color.white);
                    block.SetColor(TintId, tint);
                    part.SetPropertyBlock(block);
                }

                int due = Mathf.RoundToInt(_embers * k);
                if (due > _embers - embersLeft)
                {
                    int count = due - (_embers - embersLeft);
                    embersLeft -= count;
                    EmitEmbers(bounds, root.transform.position - start, size, count, edge);
                }

                yield return null;
            }

            Destroy(root);
            foreach (Mesh mesh in baked)
                if (mesh) Destroy(mesh);
        }

        private void EmitEmbers(Bounds bounds, Vector3 offset, float size, int count, Color color)
        {
            ParticleSystem sparks = Sparks();
            if (!sparks) return;
            Color32 tint = (Color)new Color(Mathf.Min(color.r, 1f), Mathf.Min(color.g, 1f), Mathf.Min(color.b, 1f), 1f);
            for (int i = 0; i < count; i++)
            {
                Vector3 point = bounds.center + offset + Vector3.Scale(Random.insideUnitSphere, bounds.extents);
                var emit = new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = Vector3.up * Random.Range(0.8f, 2.4f) + Random.insideUnitSphere * 0.8f,
                    startSize = Random.Range(0.03f, 0.08f) * Mathf.Clamp(size, 0.6f, 2f),
                    startLifetime = Random.Range(0.35f, 0.8f),
                    startColor = tint,
                };
                sparks.Emit(emit, 1);
            }
        }

        private ParticleSystem Sparks()
        {
            if (_sparks) return _sparks;
            var go = new GameObject("Dissolve Embers");
            _sparks = go.AddComponent<ParticleSystem>();
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 512;
            main.gravityModifier = -0.15f;
            ParticleSystem.EmissionModule emission = _sparks.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _sparks.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = _sparks.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = _sparks.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader)
            {
                _sparkMaterial = new Material(shader);
                _sparkMaterial.SetFloat("_Surface", 1f);
                _sparkMaterial.SetFloat("_Blend", 2f);
                _sparkMaterial.SetOverrideTag("RenderType", "Transparent");
                _sparkMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _sparkMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                _sparkMaterial.SetInt("_ZWrite", 0);
                _sparkMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _sparkMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                renderer.sharedMaterial = _sparkMaterial;
            }

            _sparks.Play();
            return _sparks;
        }

        private static bool IsOverlay(Renderer renderer)
        {
            Material material = renderer.sharedMaterial;
            return material && material.shader && material.shader.name == "Game/Toon Selection";
        }

        public static Color EdgeColor(DamageType type) => type switch
        {
            DamageType.Fire => new Color(1f, 0.45f, 0.08f),
            DamageType.Explosion => new Color(1f, 0.5f, 0.1f),
            DamageType.Lightning => new Color(0.45f, 0.75f, 1f),
            DamageType.Wind => new Color(0.6f, 1f, 0.85f),
            DamageType.Stone => new Color(1f, 0.75f, 0.35f),
            _ => new Color(1f, 0.85f, 0.6f),
        };
    }
}
