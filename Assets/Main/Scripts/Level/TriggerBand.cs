using System.Collections.Generic;
using UnityEngine;

namespace Game.Level
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class TriggerBand : MonoBehaviour
    {
        private const string ShaderPath = "Shaders/TriggerBand";
        private const int TextureHeight = 128;
        private const int FontSize = 72;
        private const float StripesPerTile = 4f;

        [SerializeField, Tooltip("Надпись на ленте.")]
        private string _label = "CHECKPOINT";
        [SerializeField, Tooltip("Цвет надписи и рамки.")]
        private Color _color = new(0.2f, 0.75f, 1f, 1f);
        [SerializeField, Tooltip("Цвет фона ленты, альфа — прозрачность.")]
        private Color _backColor = new(0.02f, 0.08f, 0.12f, 0.55f);
        [SerializeField, Tooltip("Скорость бега текста (повторов надписи в секунду).")]
        private float _speed = 0.15f;
        [SerializeField, Min(0.05f), Tooltip("Высота ленты в метрах.")]
        private float _height = 0.6f;
        [SerializeField, Min(0f), Tooltip("Насколько лента отстоит от коллайдера, м.")]
        private float _margin = 0.05f;
        [SerializeField, Tooltip("Высоты лент внутри коллайдера: 0 — низ, 1 — верх. Соседние ленты бегут в разные стороны.")]
        private float[] _rows = { 0.2f, 0.8f };

        private static readonly Dictionary<string, Texture2D> Textures = new();
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BackColorId = Shader.PropertyToID("_BackColor");
        private static readonly int SpeedId = Shader.PropertyToID("_Speed");

        private GameObject _view;
        private Mesh _mesh;
        private Material _material;
        private BoxCollider _box;
        private Vector3 _lastCenter;
        private Vector3 _lastSize;
        private Vector3 _lastScale;
        private bool _dirty = true;

        public void Configure(string label, Color color)
        {
            _label = label;
            _color = color;
            _dirty = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Textures.Clear();

        private void OnEnable()
        {
            _box = GetComponent<BoxCollider>();
            _dirty = true;
            Rebuild();
        }

        private void OnDisable() => Cleanup();

        private void OnValidate() => _dirty = true;

        private void LateUpdate()
        {
            if (!_box) return;
            if (_dirty || _box.center != _lastCenter || _box.size != _lastSize || transform.lossyScale != _lastScale)
                Rebuild();
        }

        private void Rebuild()
        {
            if (!_box) return;
            _dirty = false;
            _lastCenter = _box.center;
            _lastSize = _box.size;
            _lastScale = transform.lossyScale;

            Shader shader = Resources.Load<Shader>(ShaderPath);
            Texture2D texture = GetTexture(_label);
            if (!shader || !texture)
            {
                Cleanup();
                return;
            }

            if (!_view)
            {
                _view = new GameObject("[TriggerBand]") { hideFlags = HideFlags.HideAndDontSave };
                _view.transform.SetParent(transform, false);
                _view.layer = gameObject.layer;
                _mesh = new Mesh { name = "TriggerBand", hideFlags = HideFlags.HideAndDontSave };
                _view.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var renderer = _view.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                renderer.sharedMaterial = _material;
            }

            _material.SetTexture(MainTexId, texture);
            _material.SetColor(ColorId, _color);
            _material.SetColor(BackColorId, _backColor);
            _material.SetFloat(SpeedId, _speed);
            BuildMesh((float)texture.width / texture.height);
        }

        private void BuildMesh(float aspect)
        {
            Vector3 scale = transform.lossyScale;
            float sx = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
            float sy = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
            float sz = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
            Vector3 half = _box.size * 0.5f;
            float hx = half.x + _margin / sx;
            float hz = half.z + _margin / sz;
            float bandHalf = _height * 0.5f / sy;

            var corners = new[]
            {
                new Vector2(-hx, -hz), new Vector2(hx, -hz), new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(-hx, -hz),
            };

            var vertices = new List<Vector3>();
            var uvs = new List<Vector4>();
            var triangles = new List<int>();
            float perimeter = 2f * (2f * hx * sx + 2f * hz * sz);
            float tile = perimeter / Mathf.Max(1f, Mathf.Round(perimeter / (_height * aspect)));

            for (int row = 0; row < _rows.Length; row++)
            {
                float y = _box.center.y - half.y + Mathf.Clamp01(_rows[row]) * _box.size.y;
                float direction = row % 2 == 0 ? 1f : -1f;
                float distance = 0f;
                int start = vertices.Count;
                for (int i = 0; i < corners.Length; i++)
                {
                    if (i > 0)
                    {
                        Vector2 a = corners[i - 1];
                        Vector2 b = corners[i];
                        distance += Vector2.Distance(new Vector2(a.x * sx, a.y * sz), new Vector2(b.x * sx, b.y * sz));
                    }

                    float u = distance / tile;
                    Vector3 basePoint = new(_box.center.x + corners[i].x, y, _box.center.z + corners[i].y);
                    vertices.Add(basePoint + Vector3.down * bandHalf);
                    vertices.Add(basePoint + Vector3.up * bandHalf);
                    uvs.Add(new Vector4(u, 0f, direction, StripesPerTile));
                    uvs.Add(new Vector4(u, 1f, direction, StripesPerTile));
                }

                for (int i = 0; i < corners.Length - 1; i++)
                {
                    int v = start + i * 2;
                    triangles.Add(v);
                    triangles.Add(v + 1);
                    triangles.Add(v + 3);
                    triangles.Add(v);
                    triangles.Add(v + 3);
                    triangles.Add(v + 2);
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(vertices);
            _mesh.SetUVs(0, uvs);
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateBounds();
        }

        private void Cleanup()
        {
            DestroySafe(_view);
            DestroySafe(_mesh);
            DestroySafe(_material);
            _view = null;
            _mesh = null;
            _material = null;
        }

        private static void DestroySafe(Object target)
        {
            if (!target) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private static Texture2D GetTexture(string label)
        {
            string text = $"   {(string.IsNullOrWhiteSpace(label) ? " " : label.Trim().ToUpperInvariant())}   •";
            if (Textures.TryGetValue(text, out Texture2D cached) && cached) return cached;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!font) return null;
            font.RequestCharactersInTexture(text, FontSize, FontStyle.Bold);

            int width = 0;
            int top = 0;
            int bottom = 0;
            foreach (char c in text)
            {
                if (!font.GetCharacterInfo(c, out CharacterInfo info, FontSize, FontStyle.Bold)) continue;
                width += info.advance;
                top = Mathf.Max(top, info.maxY);
                bottom = Mathf.Min(bottom, info.minY);
            }

            if (width <= 0) return null;
            width = Mathf.NextPowerOfTwo(width);
            float baseline = (TextureHeight - (top - bottom)) * 0.5f - bottom;

            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, TextureHeight, 0, RenderTextureFormat.ARGB32);
            RenderTexture.active = target;
            GL.Clear(true, true, new Color(1f, 1f, 1f, 0f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, width, 0, TextureHeight);
            font.material.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);

            float penStart = (width - Measure(font, text)) * 0.5f;
            float pen = penStart;
            foreach (char c in text)
            {
                if (!font.GetCharacterInfo(c, out CharacterInfo info, FontSize, FontStyle.Bold)) continue;
                float x0 = pen + info.minX;
                float x1 = pen + info.maxX;
                float y0 = baseline + info.minY;
                float y1 = baseline + info.maxY;
                GL.TexCoord(info.uvBottomLeft); GL.Vertex3(x0, y0, 0f);
                GL.TexCoord(info.uvTopLeft); GL.Vertex3(x0, y1, 0f);
                GL.TexCoord(info.uvTopRight); GL.Vertex3(x1, y1, 0f);
                GL.TexCoord(info.uvBottomRight); GL.Vertex3(x1, y0, 0f);
                pen += info.advance;
            }

            GL.End();
            GL.PopMatrix();

            var texture = new Texture2D(width, TextureHeight, TextureFormat.RGBA32, true)
            {
                name = "TriggerBand " + label,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.ReadPixels(new Rect(0, 0, width, TextureHeight), 0, 0);
            texture.Apply(true, true);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);

            Textures[text] = texture;
            return texture;
        }

        private static float Measure(Font font, string text)
        {
            float width = 0f;
            foreach (char c in text)
                if (font.GetCharacterInfo(c, out CharacterInfo info, FontSize, FontStyle.Bold))
                    width += info.advance;
            return width;
        }
    }
}
