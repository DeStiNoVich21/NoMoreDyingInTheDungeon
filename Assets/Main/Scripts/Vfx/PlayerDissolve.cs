using System.Collections;
using System.Collections.Generic;
using Game.Combat;
using Game.Gameplay.Rollback;
using UnityEngine;

namespace Game.Vfx
{
    public sealed class PlayerDissolve : MonoBehaviour
    {
        [SerializeField, Tooltip("Пусто — ищется в родителях.")] private RollbackService _rollback;
        [SerializeField, Tooltip("Game/Toon. Растворяются только рендеры игрока на этом шейдере (руки, книга).")]
        private Shader _toonShader;

        [Header("Смерть")]
        [SerializeField, Min(0.05f), Tooltip("Сек реального времени: идёт, пока мир замедляется до паузы.")] private float _dissolveTime = 0.7f;
        [SerializeField] private AnimationCurve _dissolveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Возрождение")]
        [SerializeField, Min(0.05f)] private float _appearTime = 0.6f;
        [SerializeField, Tooltip("Цвет кромки при возрождении: божественное золото ГМ.")]
        private Color _appearColor = new(1f, 0.82f, 0.35f);

        [Header("Вид")]
        [SerializeField, Min(0.01f), Tooltip("Размер пятен в единицах меша. Больше — мельче.")] private float _noiseScale = 9f;
        [SerializeField, Range(0.001f, 0.3f)] private float _edgeWidth = 0.07f;
        [SerializeField, Min(0f)] private float _edgeIntensity = 5f;

        private static readonly int DissolveId = Shader.PropertyToID("_DissolveAmount");
        private static readonly int EdgeColorId = Shader.PropertyToID("_DissolveEdgeColor");
        private static readonly int EdgeWidthId = Shader.PropertyToID("_DissolveEdgeWidth");
        private static readonly int ScaleId = Shader.PropertyToID("_DissolveScale");

        private readonly List<Renderer> _renderers = new();
        private MaterialPropertyBlock _block;
        private HealthComponent _health;
        private Coroutine _routine;
        private bool _subscribed;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _health = GetComponentInParent<HealthComponent>();
            if (!_rollback) _rollback = GetComponentInParent<RollbackService>();
            if (!_toonShader) _toonShader = Shader.Find("Game/Toon");
            Transform root = _health ? _health.transform : transform;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer or SkinnedMeshRenderer && UsesToon(r)) _renderers.Add(r);
        }

        private void OnEnable() => Subscribe();

        private void Start() => Subscribe();

        private void Update()
        {
            if (!_subscribed) Subscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            if (!_rollback) _rollback = FindFirstObjectByType<RollbackService>();
            if (!_rollback) return;
            _rollback.DeathStarted += OnDeathStarted;
            _rollback.Respawned += OnRespawned;
            _rollback.RunRestarted += OnRunRestarted;
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (_rollback && _subscribed)
            {
                _rollback.DeathStarted -= OnDeathStarted;
                _rollback.Respawned -= OnRespawned;
                _rollback.RunRestarted -= OnRunRestarted;
            }
            _subscribed = false;
            Stop();
            Apply(0f, Color.black);
        }

        private void OnDeathStarted(DeathContext context)
        {
            if (!context.Lethal) return;
            DamageType type = _health ? _health.LastHit.Type : DamageType.Generic;
            Play(0f, 1f, _dissolveTime, DeathDissolveFx.EdgeColor(type), _dissolveCurve);
        }

        private void OnRespawned(DeathContext context)
        {
            if (context.Lethal) Play(1f, 0f, _appearTime, _appearColor, null);
            else Apply(0f, Color.black);
        }

        private void OnRunRestarted() => Play(1f, 0f, _appearTime, _appearColor, null);

        private void Play(float from, float to, float duration, Color edge, AnimationCurve curve)
        {
            Stop();
            _routine = StartCoroutine(Run(from, to, duration, edge * _edgeIntensity, curve));
        }

        private void Stop()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
        }

        private IEnumerator Run(float from, float to, float duration, Color edge, AnimationCurve curve)
        {
            edge.a = 1f;
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
                float k = curve != null ? curve.Evaluate(t) : 1f - (1f - t) * (1f - t);
                Apply(Mathf.Lerp(from, to, k), edge);
                yield return null;
            }

            Apply(to, edge);
            _routine = null;
        }

        private void Apply(float amount, Color edge)
        {
            foreach (Renderer r in _renderers)
            {
                if (!r) continue;
                int slots = r.sharedMaterials.Length;
                for (int i = 0; i < slots; i++)
                {
                    r.GetPropertyBlock(_block, i);
                    _block.SetFloat(DissolveId, amount);
                    _block.SetColor(EdgeColorId, edge);
                    _block.SetFloat(EdgeWidthId, _edgeWidth);
                    _block.SetFloat(ScaleId, _noiseScale);
                    r.SetPropertyBlock(_block, i);
                }
            }
        }

        private bool UsesToon(Renderer r)
        {
            foreach (Material m in r.sharedMaterials)
                if (m && (m.shader == _toonShader || m.HasFloat(DissolveId))) return true;
            return false;
        }
    }
}
