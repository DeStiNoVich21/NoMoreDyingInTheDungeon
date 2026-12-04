using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [UxmlElement]
    public partial class MenuButtonFillElement : VisualElement
    {
        #region Variables & Serialized Fields
        private const float Half = 0.5f;
        [UxmlAttribute] public float Bend { get; set; } = 6f;
        #endregion

        #region Unity Lifecycle
        public MenuButtonFillElement()
        {
            pickingMode = PickingMode.Ignore;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }
        #endregion

        #region Public API
        #endregion

        #region Private Logic Methods
        private void Draw(MeshGenerationContext context)
        {
            Rect bounds = contentRect;
            if (bounds.width <= 0f || bounds.height <= 0f) return;
            float bend = Mathf.Clamp(Bend, 0f, bounds.height * Half);
            Painter2D painter = context.painter2D;
            painter.fillColor = resolvedStyle.color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(bounds.xMin, bounds.yMin + bend));
            painter.QuadraticCurveTo(new Vector2(bounds.center.x, bounds.yMin), new Vector2(bounds.xMax, bounds.yMin + bend));
            painter.LineTo(new Vector2(bounds.xMax, bounds.yMax - bend));
            painter.QuadraticCurveTo(new Vector2(bounds.center.x, bounds.yMax), new Vector2(bounds.xMin, bounds.yMax - bend));
            painter.ClosePath();
            painter.Fill();
        }
        #endregion

        #region Event Handlers
        private void OnAttached(AttachToPanelEvent evt) => generateVisualContent += Draw;
        private void OnDetached(DetachFromPanelEvent evt) => generateVisualContent -= Draw;
        #endregion
    }
}
