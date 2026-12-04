using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Tints renderers toward a color on every hit and fades back, in real time so it reads during hit stop.
    /// Materials on Game/Toon use its _FlashAmount/_FlashColor (outline flashes too); others lerp the color property.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class DamageFlash : MonoBehaviour
    {
        [SerializeField, Tooltip("Пусто — все рендеры в детях.")] private Renderer[] _renderers;
        [SerializeField] private Color _flashColor = Color.white;
        [SerializeField, Min(0.01f)] private float _duration = 0.15f;
        [SerializeField, Tooltip("Цветовое свойство шейдера. URP Lit — _BaseColor.")]
        private string _colorProperty = "_BaseColor";

        private HealthComponent _health;
        private MaterialPropertyBlock _block;
        private Color[] _baseColors;
        private int _propertyId;
        private bool[] _toon;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private float _remaining;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            if (_renderers == null || _renderers.Length == 0)
                _renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), IsFlashable);

            _block = new MaterialPropertyBlock();
            _propertyId = Shader.PropertyToID(_colorProperty);
            _baseColors = new Color[_renderers.Length];
            _toon = new bool[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material material = _renderers[i] ? _renderers[i].sharedMaterial : null;
                _toon[i] = material && material.HasFloat(FlashAmountId);
                _baseColors[i] = material && material.HasColor(_propertyId) ? material.GetColor(_propertyId) : Color.white;
            }

            // Subscribed in Awake: the component stays disabled between flashes, so Start may never run.
            _health.Hit += OnHit;
            enabled = false;
        }

        private static bool IsFlashable(Renderer r) =>
            r is MeshRenderer or SkinnedMeshRenderer && !r.GetComponent<TMPro.TMP_Text>();

        private void OnDestroy()
        {
            if (_health) _health.Hit -= OnHit;
        }

        private void OnHit(HitInfo hit)
        {
            _remaining = _duration;
            enabled = true;
        }

        private void Update()
        {
            _remaining -= Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_remaining / _duration);
            Apply(t * t);
            if (_remaining <= 0f) enabled = false;
        }

        private void Apply(float amount)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (!r) continue;

                if (_toon[i])
                {
                    int slots = r.sharedMaterials.Length;
                    for (int slot = 0; slot < slots; slot++)
                    {
                        r.GetPropertyBlock(_block, slot);
                        _block.SetColor(FlashColorId, _flashColor);
                        _block.SetFloat(FlashAmountId, amount);
                        r.SetPropertyBlock(_block, slot);
                    }
                    continue;
                }

                r.GetPropertyBlock(_block);
                _block.SetColor(_propertyId, Color.Lerp(_baseColors[i], _flashColor, amount));
                r.SetPropertyBlock(_block);
            }
        }
    }
}
