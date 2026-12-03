using System.Collections.Generic;
using UnityEngine;

namespace Game.Spells
{
    [RequireComponent(typeof(Projectile))]
    public sealed class ProjectileStreak : MonoBehaviour
    {
        public enum Shape { Zigzag, Spiral }

        private struct Sample
        {
            public Vector3 Position;
            public float Time;
        }

        [SerializeField] private Shape _shape = Shape.Zigzag;
        [SerializeField, Min(1)] private int _strands = 1;
        [SerializeField, Min(0.01f), Tooltip("Длина следа во времени, сек.")] private float _length = 0.12f;
        [SerializeField, Min(0f), Tooltip("Отклонение от линии полёта, м.")] private float _amplitude = 0.35f;
        [SerializeField, Min(0.05f), Tooltip("Шаг излома (зигзаг) или витка (спираль), м.")] private float _step = 0.6f;
        [SerializeField, Min(0.01f), Tooltip("Зигзаг: как часто перестраивать изломы, сек.")] private float _jitterInterval = 0.04f;
        [SerializeField, Tooltip("Спираль: скорость вращения, оборотов в секунду.")] private float _spin = 3f;
        [SerializeField, Min(0.001f)] private float _width = 0.08f;
        [SerializeField] private Gradient _color = DefaultGradient();
        [SerializeField, Min(0f), Tooltip("Сколько догорает после попадания, сек.")] private float _fadeTime = 0.12f;

        private readonly List<Sample> _samples = new();
        private readonly List<Vector3> _points = new();
        private LineRenderer[] _lines;
        private Projectile _projectile;
        private Material _material;
        private GameObject _holder;
        private float _seedTime;
        private int _seed;
        private float _releasedAt = -1f;
        private static readonly AnimationCurve Taper = AnimationCurve.Linear(0f, 0.2f, 1f, 1f);

        private void Awake()
        {
            _projectile = GetComponent<Projectile>();
            _projectile.Impact += OnImpact;

            _holder = new GameObject(name + " Streak");
            _material = new Material(Shader.Find("Sprites/Default"));
            _lines = new LineRenderer[_strands];
            for (int i = 0; i < _strands; i++)
            {
                var line = new GameObject("Strand " + i).AddComponent<LineRenderer>();
                line.transform.SetParent(_holder.transform, false);
                line.useWorldSpace = true;
                line.sharedMaterial = _material;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = 0;
                line.colorGradient = _color;
                line.widthCurve = Taper;
                _lines[i] = line;
            }

            _seed = Random.Range(0, 100000);
        }

        private void OnDestroy()
        {
            if (_projectile) _projectile.Impact -= OnImpact;
            if (_releasedAt < 0f) Cleanup();
        }

        private void LateUpdate()
        {
            if (_releasedAt >= 0f) return;
            Record(transform.position);
            Render();
        }

        private void Record(Vector3 position)
        {
            float now = Time.time;
            _samples.Add(new Sample { Position = position, Time = now });
            while (_samples.Count > 2 && now - _samples[1].Time > _length) _samples.RemoveAt(0);
        }

        private void OnImpact(Projectile projectile, Vector3 point)
        {
            Record(point);
            Render();
            _releasedAt = Time.time;
            _holder.AddComponent<StreakFade>().Init(_lines, _material, _fadeTime);
        }

        private void Render()
        {
            if (_samples.Count < 2)
            {
                foreach (LineRenderer line in _lines) line.positionCount = 0;
                return;
            }

            if (_shape == Shape.Zigzag && Time.time - _seedTime >= _jitterInterval)
            {
                _seedTime = Time.time;
                _seed++;
            }

            for (int s = 0; s < _lines.Length; s++)
            {
                BuildStrand(s);
                LineRenderer line = _lines[s];
                line.positionCount = _points.Count;
                line.SetPositions(_points.ToArray());
                line.widthMultiplier = _width;
            }
        }

        private void BuildStrand(int strand)
        {
            _points.Clear();
            float total = 0f;
            for (int i = 1; i < _samples.Count; i++) total += Vector3.Distance(_samples[i - 1].Position, _samples[i].Position);
            if (total < 0.001f)
            {
                _points.Add(_samples[0].Position);
                _points.Add(_samples[^1].Position);
                return;
            }

            int segments = Mathf.Clamp(Mathf.CeilToInt(total / _step) * (_shape == Shape.Spiral ? 6 : 1), 2, 96);
            var random = new System.Random(_seed * 31 + strand * 977);
            float phase = strand * Mathf.PI * 2f / _lines.Length + Time.time * _spin * Mathf.PI * 2f;

            int sample = 1;
            float segmentStart = 0f;
            float segmentLength = Vector3.Distance(_samples[0].Position, _samples[1].Position);
            for (int k = 0; k <= segments; k++)
            {
                float target = total * k / segments;
                while (sample < _samples.Count - 1 && segmentStart + segmentLength < target)
                {
                    segmentStart += segmentLength;
                    sample++;
                    segmentLength = Vector3.Distance(_samples[sample - 1].Position, _samples[sample].Position);
                }

                Vector3 a = _samples[sample - 1].Position;
                Vector3 b = _samples[sample].Position;
                float t = segmentLength > 0.0001f ? Mathf.Clamp01((target - segmentStart) / segmentLength) : 1f;
                Vector3 point = Vector3.Lerp(a, b, t);
                Vector3 forward = (b - a).sqrMagnitude > 0.000001f ? (b - a).normalized : transform.forward;
                Vector3 right = Vector3.Cross(forward, Vector3.up);
                if (right.sqrMagnitude < 0.0001f) right = Vector3.Cross(forward, Vector3.forward);
                right.Normalize();
                Vector3 up = Vector3.Cross(right, forward);

                bool end = k == 0 || k == segments;
                float taper = Mathf.Sin(Mathf.PI * k / segments);
                Vector3 offset;
                if (_shape == Shape.Zigzag)
                {
                    float x = (float)(random.NextDouble() * 2.0 - 1.0);
                    float y = (float)(random.NextDouble() * 2.0 - 1.0);
                    offset = end ? Vector3.zero : (right * x + up * y) * _amplitude;
                }
                else
                {
                    float angle = phase + target / _step * Mathf.PI * 2f;
                    offset = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * (_amplitude * taper);
                }

                _points.Add(point + offset);
            }
        }

        private void Cleanup()
        {
            if (_holder) Destroy(_holder);
            if (_material) Destroy(_material);
        }

        private static Gradient DefaultGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.55f, 0.75f, 1f), 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }

        private sealed class StreakFade : MonoBehaviour
        {
            private LineRenderer[] _lines;
            private float[] _widths;
            private Material _material;
            private float _start;
            private float _duration;

            public void Init(LineRenderer[] lines, Material material, float duration)
            {
                _lines = lines;
                _material = material;
                _duration = Mathf.Max(0.001f, duration);
                _start = Time.time;
                _widths = new float[lines.Length];
                for (int i = 0; i < lines.Length; i++) _widths[i] = lines[i].widthMultiplier;
            }

            private void LateUpdate()
            {
                float fade = 1f - Mathf.Clamp01((Time.time - _start) / _duration);
                for (int i = 0; i < _lines.Length; i++)
                    if (_lines[i]) _lines[i].widthMultiplier = _widths[i] * fade;
                if (fade > 0f) return;
                Destroy(gameObject);
                if (_material) Destroy(_material);
            }
        }
    }
}
