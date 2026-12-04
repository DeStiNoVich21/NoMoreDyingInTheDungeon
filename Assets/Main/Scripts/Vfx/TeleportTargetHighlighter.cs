using System.Collections.Generic;
using Game.Spells;
using UnityEngine;

namespace Game.Vfx
{
    public sealed class TeleportTargetHighlighter : MonoBehaviour
    {
        [SerializeField, Tooltip("Пусто — ищется в детях игрока.")] private LightningSpell _lightning;
        [SerializeField] private Shader _selectionShader;
        [SerializeField] private Shader _rangeShader;

        [Header("Выделение цели")]
        [SerializeField, Tooltip("Негатив цветов вокруг цели: выделяется на любом фоне. Выкл — сплошной цвет.")]
        private bool _isNegativeColor = true;
        [SerializeField, ColorUsage(true, true)] private Color _selectColor = new(0.5f, 0.85f, 1.6f, 1f);
        [SerializeField, Min(0f), Tooltip("Толщина выделения поверх обводки.")] private float _width = 9f;
        [SerializeField, Tooltip("Толщина постоянна на экране, независимо от дистанции.")] private bool _screenSpace = true;
        [SerializeField, Range(0f, 1f), Tooltip("Яркость выделения, пока заклинание не готово (откат, нет маны).")]
        private float _notReadyAmount = 0.35f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 7f;
        [SerializeField, Range(0f, 1f)] private float _pulseWidth = 0.18f;
        [SerializeField, Min(0f), Tooltip("Насколько толще выделение, пока молния заряжается перед телепортом.")]
        private float _chargeWidthBoost = 0.8f;

        [Header("Дальность")]
        [SerializeField] private bool _showRange = true;
        [SerializeField, ColorUsage(true, true)] private Color _rangeColor = new(0.35f, 0.65f, 1.8f, 1f);
        [SerializeField, Min(0.01f), Tooltip("Толщина линии пересечения с поверхностями, м.")] private float _rangeWidth = 0.12f;
        [SerializeField, Range(0f, 1f)] private float _rangeInnerGlow = 0.2f;
        [SerializeField, Min(0.01f)] private float _rangeInnerGlowWidth = 1.5f;

        [Header("Появление")]
        [SerializeField, Min(0.01f)] private float _fadeSpeed = 10f;

        private static readonly int AmountId = Shader.PropertyToID("_SelectAmount");
        private static readonly int ColorId = Shader.PropertyToID("_SelectColor");
        private static readonly int WidthId = Shader.PropertyToID("_SelectWidth");
        private static readonly int ScreenSpaceId = Shader.PropertyToID("_SelectScreenSpace");
        private static readonly int NegativeId = Shader.PropertyToID("_IsNegativeColor");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int RingColorId = Shader.PropertyToID("_Color");
        private static readonly int RingCenterId = Shader.PropertyToID("_Center");
        private static readonly int RingRadiusId = Shader.PropertyToID("_Radius");
        private static readonly int RingWidthId = Shader.PropertyToID("_Width");
        private static readonly int RingGlowId = Shader.PropertyToID("_InnerGlow");
        private static readonly int RingGlowWidthId = Shader.PropertyToID("_InnerGlowWidth");
        private static readonly int RingAlphaId = Shader.PropertyToID("_Alpha");

        private Material _selection;
        private Material _ring;
        private GameObject _ringObject;
        private Movement _movement;
        private HealthComponent _target;
        private readonly List<GameObject> _shells = new();
        private float _amount;
        private float _ringAlpha;

        private void Awake()
        {
            if (!_lightning) _lightning = GetComponentInChildren<LightningSpell>(true);
            _movement = GetComponentInParent<Movement>();
            if (!_selectionShader) _selectionShader = Shader.Find("Game/Toon Selection");
            if (!_rangeShader) _rangeShader = Shader.Find("Game/Range Ring");
            if (_selectionShader) _selection = new Material(_selectionShader) { name = "Teleport Selection" };
            if (_rangeShader) _ring = new Material(_rangeShader) { name = "Teleport Range" };
        }

        private void OnDisable()
        {
            ClearShells();
            _target = null;
            _amount = 0f;
            _ringAlpha = 0f;
            if (_ringObject) _ringObject.SetActive(false);
        }

        private void OnDestroy()
        {
            ClearShells();
            if (_ringObject) Destroy(_ringObject);
            if (_selection) Destroy(_selection);
            if (_ring) Destroy(_ring);
        }

        private void LateUpdate()
        {
            if (!_lightning) return;
            bool frozen = _movement && _movement.Frozen;
            bool active = _lightning.IsActive && _lightning.Unlocked && !frozen;
            HealthComponent pending = _lightning.PendingTarget;
            HealthComponent target = pending ? pending : active ? _lightning.FindTarget() : null;
            if (target && !target.IsAlive) target = null;

            if (target != _target)
            {
                ClearShells();
                _target = target;
                if (_target) BuildShells(_target);
            }

            float dt = Time.unscaledDeltaTime;
            float wanted = !_target ? 0f : pending || _lightning.Ready ? 1f : _notReadyAmount;
            _amount = Mathf.MoveTowards(_amount, wanted, dt * _fadeSpeed);
            UpdateSelection(pending);

            _ringAlpha = Mathf.MoveTowards(_ringAlpha, _showRange && active ? 1f : 0f, dt * _fadeSpeed * 0.5f);
            UpdateRing();
        }

        private void UpdateSelection(bool charging)
        {
            if (!_selection) return;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * _pulseSpeed) * _pulseWidth;
            float width = _width * pulse * (charging ? 1f + _chargeWidthBoost : 1f);
            _selection.SetFloat(AmountId, _amount);
            _selection.SetColor(ColorId, _selectColor);
            _selection.SetFloat(WidthId, width);
            _selection.SetFloat(ScreenSpaceId, _screenSpace ? 1f : 0f);
            _selection.SetFloat(NegativeId, _isNegativeColor ? 1f : 0f);
            _selection.SetFloat(SrcBlendId, _isNegativeColor ? 4f : 5f);
            _selection.SetFloat(DstBlendId, _isNegativeColor ? 6f : 10f);
        }

        private void UpdateRing()
        {
            if (!_ring) return;
            if (_ringAlpha <= 0.001f)
            {
                if (_ringObject) _ringObject.SetActive(false);
                return;
            }

            if (!_ringObject) CreateRing();
            _ringObject.SetActive(true);
            Transform aim = _lightning.AimOrigin;
            Vector3 center = aim ? aim.position : transform.position;
            float radius = _lightning.TeleportRange;
            _ringObject.transform.SetPositionAndRotation(center, Quaternion.identity);
            _ringObject.transform.localScale = Vector3.one * ((radius + 3f) * 2f);
            _ring.SetColor(RingColorId, _rangeColor);
            _ring.SetVector(RingCenterId, center);
            _ring.SetFloat(RingRadiusId, radius);
            _ring.SetFloat(RingWidthId, _rangeWidth);
            _ring.SetFloat(RingGlowId, _rangeInnerGlow);
            _ring.SetFloat(RingGlowWidthId, _rangeInnerGlowWidth);
            _ring.SetFloat(RingAlphaId, _ringAlpha);
        }

        private void CreateRing()
        {
            _ringObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ringObject.name = "Teleport Range";
            Destroy(_ringObject.GetComponent<Collider>());
            var renderer = _ringObject.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _ring;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void BuildShells(HealthComponent target)
        {
            if (!_selection) return;
            foreach (Renderer source in target.GetComponentsInChildren<Renderer>())
            {
                if (!source.enabled || !source.gameObject.activeInHierarchy) continue;
                GameObject shell = source switch
                {
                    SkinnedMeshRenderer skinned when skinned.sharedMesh => SkinnedShell(skinned),
                    MeshRenderer mesh when mesh.TryGetComponent(out MeshFilter filter) && filter.sharedMesh => MeshShell(mesh, filter.sharedMesh),
                    _ => null,
                };
                if (shell) _shells.Add(shell);
            }
        }

        private GameObject MeshShell(MeshRenderer source, Mesh mesh)
        {
            GameObject go = Shell(source.transform, source.gameObject.layer);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Setup(renderer, mesh.subMeshCount);
            return go;
        }

        private GameObject SkinnedShell(SkinnedMeshRenderer source)
        {
            GameObject go = Shell(source.transform, source.gameObject.layer);
            var renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = source.sharedMesh;
            renderer.rootBone = source.rootBone;
            renderer.bones = source.bones;
            renderer.localBounds = source.localBounds;
            renderer.updateWhenOffscreen = source.updateWhenOffscreen;
            Setup(renderer, source.sharedMesh.subMeshCount);
            return go;
        }

        private static GameObject Shell(Transform source, int layer)
        {
            var go = new GameObject("Teleport Selection Shell") { layer = layer };
            go.transform.SetParent(source, false);
            return go;
        }

        private void Setup(Renderer renderer, int submeshes)
        {
            var materials = new Material[Mathf.Max(1, submeshes)];
            for (int i = 0; i < materials.Length; i++) materials[i] = _selection;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        private void ClearShells()
        {
            foreach (GameObject shell in _shells)
                if (shell) Destroy(shell);
            _shells.Clear();
        }
    }
}
