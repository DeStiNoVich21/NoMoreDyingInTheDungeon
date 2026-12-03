using UnityEngine;

namespace Game.Combat
{
    /// <summary>Tints renderers toward a color on every hit and fades back, in real time so it reads during hit stop.</summary>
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
        private float _remaining;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<Renderer>();

            _block = new MaterialPropertyBlock();
            _propertyId = Shader.PropertyToID(_colorProperty);
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material material = _renderers[i] ? _renderers[i].sharedMaterial : null;
                _baseColors[i] = material && material.HasColor(_propertyId) ? material.GetColor(_propertyId) : Color.white;
            }

            // Subscribed in Awake: the component stays disabled between flashes, so Start may never run.
            _health.Hit += OnHit;
            enabled = false;
        }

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

                r.GetPropertyBlock(_block);
                _block.SetColor(_propertyId, Color.Lerp(_baseColors[i], _flashColor, amount));
                r.SetPropertyBlock(_block);
            }
        }
    }
}
