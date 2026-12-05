using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Level
{
    [UxmlElement]
    public partial class EndingHoldRing : VisualElement
    {
        #region Variables & Serialized Fields
        private const int Segments = 48;
        private const float LineWidth = 4f;
        private const float FullTurn = 2f * Mathf.PI;
        private static readonly Color _trackColor = new(1f, 0.93f, 0.8f, 0.28f);
        private static readonly Color _fillColor = new(1f, 0.76f, 0.33f);
        private float _progress;
        #endregion

        #region Unity Lifecycle
        public EndingHoldRing()
        {
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }
        #endregion

        #region Public API
        public void SetProgress(float progress)
        {
            progress = Mathf.Clamp01(progress);
            if (Mathf.Approximately(_progress, progress)) return;
            _progress = progress;
            MarkDirtyRepaint();
        }
        #endregion

        #region Private Logic Methods
        private void Draw(MeshGenerationContext context)
        {
            Rect bounds = contentRect;
            float radius = (Mathf.Min(bounds.width, bounds.height) - LineWidth) * 0.5f;
            if (radius <= 0f) return;

            Painter2D painter = context.painter2D;
            painter.lineWidth = LineWidth;
            DrawArc(painter, bounds.center, radius, 1f, _trackColor);
            if (_progress > 0f) DrawArc(painter, bounds.center, radius, _progress, _fillColor);
        }

        private static void DrawArc(Painter2D painter, Vector2 center, float radius, float fraction, Color color)
        {
            int steps = Mathf.CeilToInt(Segments * fraction);
            painter.strokeColor = color;
            painter.BeginPath();
            painter.MoveTo(center + Vector2.down * radius);
            for (int index = 1; index <= steps; index++)
            {
                float angle = FullTurn * fraction * index / steps;
                painter.LineTo(center + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * radius);
            }
            if (fraction >= 1f) painter.ClosePath();
            painter.Stroke();
        }
        #endregion

        #region Event Handlers
        private void OnAttached(AttachToPanelEvent evt) => generateVisualContent += Draw;
        private void OnDetached(DetachFromPanelEvent evt) => generateVisualContent -= Draw;
        #endregion
    }
}
