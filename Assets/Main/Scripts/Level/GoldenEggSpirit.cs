using System.Collections.Generic;
using UnityEngine;

namespace Game.Level
{
    public sealed class GoldenEggSpirit : MonoBehaviour
    {
        private const float PopTime = 0.35f;
        private const float HoverTime = 0.35f;
        private const float RiseTime = 2.6f;
        private const float WorldHeight = 1.1f;

        private static readonly Dictionary<Texture2D, Sprite> Sprites = new();

        private SpriteRenderer _renderer;
        private ParticleSystem _trail;
        private Transform _visual;
        private Vector3 _origin;
        private float _age;
        private float _baseScale;
        private float _swayPhase;
        private float _swayDirection;
        private bool _released;

        public static void Spawn(Texture2D texture, Vector3 position, Color glow)
        {
            Sprite sprite = GetSprite(texture);
            if (!sprite) return;

            var root = new GameObject("Golden Egg Spirit");
            root.transform.position = position;
            var visual = new GameObject("Sprite");
            visual.transform.SetParent(root.transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var spirit = root.AddComponent<GoldenEggSpirit>();
            spirit._renderer = renderer;
            spirit._visual = visual.transform;
            spirit._origin = position;
            spirit._baseScale = WorldHeight / Mathf.Max(0.01f, sprite.bounds.size.y);
            spirit._swayPhase = Random.value * Mathf.PI * 2f;
            spirit._swayDirection = Random.value < 0.5f ? -1f : 1f;
            spirit._trail = GoldenEggVfx.CreateTrail(root.transform, glow);
            visual.transform.localScale = Vector3.zero;
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            Camera camera = Camera.main;

            float scale;
            float stretch = 0f;
            float alpha = 1f;
            Vector3 offset;
            float tilt;

            if (_age < PopTime)
            {
                float t = _age / PopTime;
                scale = BackOut(t);
                offset = Vector3.up * (0.6f * EaseOut(t));
                tilt = 0f;
            }
            else if (_age < PopTime + HoverTime)
            {
                float t = (_age - PopTime) / HoverTime;
                scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.06f;
                offset = Vector3.up * (0.6f + 0.1f * t);
                tilt = Mathf.Sin(t * Mathf.PI * 2f) * 6f;
            }
            else
            {
                float t = (_age - PopTime - HoverTime) / RiseTime;
                if (t >= 1f)
                {
                    Release();
                    return;
                }

                float rise = 0.7f + 2.5f * t + 14f * t * t * t;
                Vector3 side = camera ? camera.transform.right : Vector3.right;
                float sway = Mathf.Sin(t * Mathf.PI * 3f + _swayPhase) * 0.35f * (1f - t * 0.5f);
                offset = Vector3.up * rise + side * (sway * _swayDirection);
                scale = Mathf.Lerp(1f, 0.55f, t * t) * (1f + Mathf.Sin(_age * 9f) * 0.03f);
                stretch = t * 0.3f;
                tilt = Mathf.Cos(t * Mathf.PI * 3f + _swayPhase) * 10f * _swayDirection;
                alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, t));
            }

            transform.position = _origin + offset;
            if (camera) _visual.rotation = camera.transform.rotation * Quaternion.Euler(0f, 0f, tilt);
            float size = _baseScale * scale;
            _visual.localScale = new Vector3(size * (1f - stretch * 0.5f), size * (1f + stretch), size);

            Color color = _renderer.color;
            color.a = alpha;
            _renderer.color = color;
        }

        private void Release()
        {
            if (_released) return;
            _released = true;
            _renderer.enabled = false;
            if (_trail)
            {
                _trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(gameObject, 1.2f);
            }
            else
            {
                Destroy(gameObject);
            }

            enabled = false;
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

        private static float BackOut(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private static Sprite GetSprite(Texture2D texture)
        {
            if (!texture) return null;
            if (Sprites.TryGetValue(texture, out Sprite cached) && cached) return cached;
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            Sprites[texture] = sprite;
            return sprite;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Sprites.Clear();
    }
}
