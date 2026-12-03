using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [UxmlElement]
    public partial class HeartElement : VisualElement
    {
        private bool _full = true;

        public HudFx Fx { get; }

        public HeartElement()
        {
            AddToClassList("heart");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this, true);
            generateVisualContent += Draw;
        }

        public bool Full
        {
            get => _full;
            set
            {
                if (_full == value) return;
                _full = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 0f || h <= 0f) return;

            Painter2D painter = context.painter2D;
            Color body = HudPalette.Get(_full ? HudColor.HeartFull : HudColor.HeartEmpty);
            painter.fillColor = Color.Lerp(body, Color.white, Fx.FlashAmount);
            Path(painter, w, h);
            painter.Fill();

            painter.strokeColor = HudPalette.Get(HudColor.Outline);
            painter.lineWidth = 2.5f;
            painter.lineJoin = LineJoin.Round;
            Path(painter, w, h);
            painter.Stroke();

            if (!_full) return;
            painter.fillColor = new Color(1f, 1f, 1f, 0.45f);
            painter.BeginPath();
            painter.Arc(new Vector2(w * 0.28f, h * 0.3f), w * 0.08f, 0f, 360f);
            painter.Fill();
        }

        private static void Path(Painter2D painter, float w, float h)
        {
            Vector2 P(float x, float y) => new(x * w, y * h);
            painter.BeginPath();
            painter.MoveTo(P(0.5f, 0.96f));
            painter.BezierCurveTo(P(0.18f, 0.72f), P(0.02f, 0.52f), P(0.02f, 0.32f));
            painter.BezierCurveTo(P(0.02f, 0.06f), P(0.42f, 0.0f), P(0.5f, 0.24f));
            painter.BezierCurveTo(P(0.58f, 0.0f), P(0.98f, 0.06f), P(0.98f, 0.32f));
            painter.BezierCurveTo(P(0.98f, 0.52f), P(0.82f, 0.72f), P(0.5f, 0.96f));
            painter.ClosePath();
        }
    }

    [UxmlElement]
    public partial class SkullElement : VisualElement
    {
        private bool _lost;

        public HudFx Fx { get; }

        public SkullElement()
        {
            AddToClassList("skull");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this, true);
            generateVisualContent += Draw;
        }

        public bool Lost
        {
            get => _lost;
            set
            {
                if (_lost == value) return;
                _lost = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 0f || h <= 0f) return;

            Painter2D painter = context.painter2D;
            Color bone = HudPalette.Get(_lost ? HudColor.Bone : HudColor.BoneGhost);
            Color socket = _lost ? HudPalette.Get(HudColor.Socket) : new Color(0f, 0f, 0f, 0.25f);
            painter.fillColor = Color.Lerp(bone, Color.white, Fx.FlashAmount);

            painter.BeginPath();
            painter.Arc(new Vector2(w * 0.5f, h * 0.42f), Mathf.Min(w, h) * 0.42f, 0f, 360f);
            painter.Fill();

            painter.BeginPath();
            painter.MoveTo(new Vector2(w * 0.24f, h * 0.6f));
            painter.LineTo(new Vector2(w * 0.76f, h * 0.6f));
            painter.LineTo(new Vector2(w * 0.7f, h * 0.97f));
            painter.LineTo(new Vector2(w * 0.3f, h * 0.97f));
            painter.ClosePath();
            painter.Fill();

            painter.fillColor = socket;
            float eye = Mathf.Min(w, h) * 0.13f;
            painter.BeginPath();
            painter.Arc(new Vector2(w * 0.33f, h * 0.47f), eye, 0f, 360f);
            painter.Fill();
            painter.BeginPath();
            painter.Arc(new Vector2(w * 0.67f, h * 0.47f), eye, 0f, 360f);
            painter.Fill();

            painter.BeginPath();
            painter.MoveTo(new Vector2(w * 0.5f, h * 0.6f));
            painter.LineTo(new Vector2(w * 0.56f, h * 0.71f));
            painter.LineTo(new Vector2(w * 0.44f, h * 0.71f));
            painter.ClosePath();
            painter.Fill();

            painter.strokeColor = socket;
            painter.lineWidth = 1.5f;
            for (int i = 1; i < 4; i++)
            {
                float x = Mathf.Lerp(w * 0.32f, w * 0.68f, i / 4f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, h * 0.8f));
                painter.LineTo(new Vector2(x, h * 0.95f));
                painter.Stroke();
            }
        }
    }

    [UxmlElement]
    public partial class HeartRowElement : VisualElement
    {
        private readonly List<HeartElement> _hearts = new();
        private int _filled = -1;

        public HudFx Fx { get; }

        public HeartRowElement()
        {
            AddToClassList("hearts");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this);
        }

        public void SetHealth(float current, float max, bool animate)
        {
            int count = Mathf.Max(0, Mathf.CeilToInt(max - 0.001f));
            if (_hearts.Count != count) Rebuild(count);

            int filled = Mathf.Clamp(Mathf.CeilToInt(current - 0.001f), 0, count);
            if (animate && _filled >= 0 && filled != _filled)
            {
                if (filled < _filled)
                {
                    for (int i = filled; i < _filled && i < _hearts.Count; i++)
                    {
                        _hearts[i].Fx.Flash(0.3f);
                        _hearts[i].Fx.Punch(1.5f, 0.35f);
                        _hearts[i].Fx.Shake(8f, 0.35f);
                    }
                    Fx.Shake(6f, 0.3f);
                }
                else
                {
                    for (int i = _filled; i < filled && i < _hearts.Count; i++)
                    {
                        _hearts[i].Fx.Flash(0.3f);
                        _hearts[i].Fx.Punch(1.35f, 0.3f);
                    }
                }
            }

            _filled = filled;
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].Full = i < filled;
                _hearts[i].Fx.Pulse = filled == 1 && i == 0 ? 0.12f : 0f;
            }
        }

        private void Rebuild(int count)
        {
            Clear();
            _hearts.Clear();
            for (int i = 0; i < count; i++)
            {
                var heart = new HeartElement();
                _hearts.Add(heart);
                Add(heart);
            }
        }
    }

    [UxmlElement]
    public partial class SkullRowElement : VisualElement
    {
        private readonly List<SkullElement> _skulls = new();
        private int _lost = -1;

        public HudFx Fx { get; }

        public SkullRowElement()
        {
            AddToClassList("skulls");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this);
        }

        public void SetSkulls(int lost, int max, bool animate)
        {
            if (_skulls.Count != max) Rebuild(max);

            if (animate && _lost >= 0 && lost != _lost)
            {
                if (lost > _lost)
                {
                    for (int i = _lost; i < lost && i < _skulls.Count; i++)
                    {
                        _skulls[i].Fx.Flash(0.4f);
                        _skulls[i].Fx.Punch(1.8f, 0.45f);
                        _skulls[i].Fx.Wobble(18f, 0.5f);
                    }
                    Fx.Shake(5f, 0.3f);
                }
                else
                {
                    for (int i = lost; i < _lost && i < _skulls.Count; i++)
                    {
                        _skulls[i].Fx.Flash(0.4f);
                        _skulls[i].Fx.Punch(1.4f, 0.3f);
                    }
                }
            }

            _lost = lost;
            for (int i = 0; i < _skulls.Count; i++)
            {
                _skulls[i].Lost = i < lost;
                _skulls[i].Fx.Jitter = lost >= max - 1 && i < lost ? 0.8f : 0f;
            }
        }

        private void Rebuild(int max)
        {
            Clear();
            _skulls.Clear();
            for (int i = 0; i < max; i++)
            {
                var skull = new SkullElement();
                _skulls.Add(skull);
                Add(skull);
            }
        }
    }

    [UxmlElement]
    public partial class D20Element : VisualElement
    {
        private Color _face = HudPalette.Get(HudColor.DieFace);

        public HudFx Fx { get; }

        public D20Element()
        {
            AddToClassList("d20");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this, true);
            generateVisualContent += Draw;
        }

        public Color Face
        {
            get => _face;
            set
            {
                if (_face == value) return;
                _face = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            Painter2D painter = context.painter2D;
            var center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float radius = Mathf.Min(rect.width, rect.height) * 0.48f;

            var outer = new Vector2[6];
            for (int i = 0; i < 6; i++) outer[i] = Corner(center, radius, -90f + i * 60f);
            var inner = new[]
            {
                Corner(center, radius * 0.74f, -90f),
                Corner(center, radius * 0.74f, 30f),
                Corner(center, radius * 0.74f, 150f),
            };

            painter.fillColor = Color.Lerp(_face, Color.white, Fx.FlashAmount);
            Polygon(painter, outer);
            painter.Fill();

            painter.fillColor = new Color(0f, 0f, 0f, 0.18f);
            Polygon(painter, inner);
            painter.Fill();

            painter.strokeColor = HudPalette.Get(HudColor.Outline);
            painter.lineJoin = LineJoin.Round;
            painter.lineWidth = 2f;
            Polygon(painter, inner);
            painter.Stroke();
            Line(painter, inner[0], outer[0]);
            Line(painter, inner[0], outer[1]);
            Line(painter, inner[0], outer[5]);
            Line(painter, inner[1], outer[1]);
            Line(painter, inner[1], outer[2]);
            Line(painter, inner[1], outer[3]);
            Line(painter, inner[2], outer[3]);
            Line(painter, inner[2], outer[4]);
            Line(painter, inner[2], outer[5]);

            painter.lineWidth = 3f;
            Polygon(painter, outer);
            painter.Stroke();
        }

        private static Vector2 Corner(Vector2 center, float radius, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        private static void Polygon(Painter2D painter, Vector2[] points)
        {
            painter.BeginPath();
            painter.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) painter.LineTo(points[i]);
            painter.ClosePath();
        }

        private static void Line(Painter2D painter, Vector2 a, Vector2 b)
        {
            painter.BeginPath();
            painter.MoveTo(a);
            painter.LineTo(b);
            painter.Stroke();
        }
    }

    [UxmlElement]
    public partial class SkewBarElement : VisualElement
    {
        private float _value;
        private Color _fill = Color.white;

        public HudFx Fx { get; }

        public SkewBarElement()
        {
            AddToClassList("skew-bar");
            pickingMode = PickingMode.Ignore;
            Fx = new HudFx(this, true);
            generateVisualContent += Draw;
        }

        public float Value
        {
            get => _value;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(_value, value)) return;
                _value = value;
                MarkDirtyRepaint();
            }
        }

        public Color Fill
        {
            get => _fill;
            set
            {
                if (_fill == value) return;
                _fill = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 0f || h <= 0f) return;

            Painter2D painter = context.painter2D;
            float skew = h * 0.8f;
            Vector2 a = new(skew, 0f), b = new(w, 0f), c = new(w - skew, h), d = new(0f, h);

            painter.fillColor = HudPalette.Get(HudColor.BarBack);
            Quad(painter, a, b, c, d);
            painter.Fill();

            float fill = (w - skew) * _value;
            if (fill > 0.5f)
            {
                painter.fillColor = Color.Lerp(_fill, Color.white, Fx.FlashAmount);
                Quad(painter, a, new Vector2(skew + fill, 0f), new Vector2(fill, h), d);
                painter.Fill();

                painter.strokeColor = HudPalette.Get(HudColor.BarHatch);
                painter.lineWidth = 2f;
                for (float x = 6f; x < fill; x += 9f)
                {
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(x + skew * 0.85f, h * 0.12f));
                    painter.LineTo(new Vector2(x + skew * 0.15f, h * 0.88f));
                    painter.Stroke();
                }
            }

            painter.strokeColor = HudPalette.Get(HudColor.Outline);
            painter.lineWidth = 2.5f;
            painter.lineJoin = LineJoin.Round;
            Quad(painter, a, b, c, d);
            painter.Stroke();
        }

        private static void Quad(Painter2D painter, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            painter.BeginPath();
            painter.MoveTo(a);
            painter.LineTo(b);
            painter.LineTo(c);
            painter.LineTo(d);
            painter.ClosePath();
        }
    }
}
