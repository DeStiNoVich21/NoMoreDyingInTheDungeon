using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [UxmlElement]
    public partial class CrosshairElement : VisualElement
    {
        [UxmlAttribute] public float OpenGap { get; set; } = 14f;
        [UxmlAttribute] public float TightGap { get; set; } = 6f;
        [UxmlAttribute] public float KickGap { get; set; } = 26f;
        [UxmlAttribute] public float TickLength { get; set; } = 11f;
        [UxmlAttribute] public float Thickness { get; set; } = 3f;
        [UxmlAttribute] public float Settle { get; set; } = 14f;
        [UxmlAttribute] public float HitTime { get; set; } = 0.28f;
        [UxmlAttribute] public float HitSize { get; set; } = 22f;

        private float _gap;
        private float _hostile;
        private bool _onEnemy;
        private float _hitLeft;
        private bool _hitLethal;

        public CrosshairElement()
        {
            AddToClassList("crosshair");
            pickingMode = PickingMode.Ignore;
            _gap = OpenGap;
            generateVisualContent += Draw;
        }

        public void SetTarget(bool onEnemy) => _onEnemy = onEnemy;

        public void Kick()
        {
            _gap = Mathf.Max(_gap, KickGap);
            MarkDirtyRepaint();
        }

        public void Hit(bool lethal)
        {
            _hitLethal = lethal || (_hitLethal && _hitLeft > 0f);
            _hitLeft = HitTime;
            MarkDirtyRepaint();
        }

        public void Tick(float deltaTime)
        {
            float target = _onEnemy ? TightGap : OpenGap;
            float blend = 1f - Mathf.Exp(-Settle * deltaTime);
            float gap = Mathf.Lerp(_gap, target, blend);
            float hostile = Mathf.MoveTowards(_hostile, _onEnemy ? 1f : 0f, deltaTime * 8f);
            float hitLeft = Mathf.Max(0f, _hitLeft - deltaTime);

            bool changed = Mathf.Abs(gap - _gap) > 0.01f || !Mathf.Approximately(hostile, _hostile) || _hitLeft > 0f;
            _gap = gap;
            _hostile = hostile;
            _hitLeft = hitLeft;
            if (_hitLeft <= 0f) _hitLethal = false;
            if (changed) MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Vector2 center = contentRect.center;
            Painter2D painter = context.painter2D;
            painter.lineCap = LineCap.Butt;

            Color color = Color.Lerp(HudPalette.Get(HudColor.CrosshairIdle), HudPalette.Get(HudColor.CrosshairEnemy), _hostile);
            DrawTicks(painter, center, HudPalette.Get(HudColor.Outline), Thickness + 2f, 1f);
            DrawTicks(painter, center, color, Thickness, 0f);

            if (_hitLeft <= 0f) return;
            float t = 1f - _hitLeft / HitTime;
            float alpha = 1f - t * t;
            float size = HitSize * (1f + (1f - t) * 0.35f) * (_hitLethal ? 1.25f : 1f);
            Color hit = HudPalette.Get(_hitLethal ? HudColor.HitLethal : HudColor.HitMarker);
            DrawCross(painter, center, size, HudPalette.Get(HudColor.Outline) * new Color(1f, 1f, 1f, alpha), Thickness + 3.5f);
            DrawCross(painter, center, size, new Color(hit.r, hit.g, hit.b, hit.a * alpha), Thickness + 1.5f);
        }

        private void DrawTicks(Painter2D painter, Vector2 center, Color color, float width, float extend)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            float inner = _gap - extend;
            float outer = _gap + TickLength + extend;
            Line(painter, center + Vector2.up * inner, center + Vector2.up * outer);
            Line(painter, center + Vector2.down * inner, center + Vector2.down * outer);
            Line(painter, center + Vector2.left * inner, center + Vector2.left * outer);
            Line(painter, center + Vector2.right * inner, center + Vector2.right * outer);
        }

        private static void DrawCross(Painter2D painter, Vector2 center, float size, Color color, float width)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            float inner = size * 0.3f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = new(i < 2 ? 1f : -1f, i % 2 == 0 ? 1f : -1f);
                dir *= 0.7071f;
                Line(painter, center + dir * inner, center + dir * size);
            }
        }

        private static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }
    }
}
