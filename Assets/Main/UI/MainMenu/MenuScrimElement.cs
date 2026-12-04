using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [UxmlElement]
    public partial class MenuScrimElement : VisualElement
    {
        #region Variables & Serialized Fields
        private const int VertexCount = 8;
        private const int IndexCount = 12;
        private const float SolidFraction = 0.6f;
        [UxmlAttribute] public Color InkColor { get; set; } = new Color(0.015f, 0.008f, 0.02f, 0.94f);
        #endregion

        #region Unity Lifecycle
        public MenuScrimElement()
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
            MeshWriteData mesh = context.Allocate(VertexCount, IndexCount);
            WriteQuad(mesh, bounds.xMin, bounds.xMin + bounds.width * SolidFraction, bounds.yMin, bounds.yMax, InkColor, InkColor, 0);
            WriteQuad(mesh, bounds.xMin + bounds.width * SolidFraction, bounds.xMax, bounds.yMin, bounds.yMax, InkColor, Color.clear, 4);
        }

        private void WriteQuad(MeshWriteData mesh, float left, float right, float top, float bottom, Color leftColor, Color rightColor, ushort offset)
        {
            mesh.SetNextVertex(new Vertex { position = new Vector3(left, top, Vertex.nearZ), tint = leftColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(right, top, Vertex.nearZ), tint = rightColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(right, bottom, Vertex.nearZ), tint = rightColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(left, bottom, Vertex.nearZ), tint = leftColor });
            mesh.SetNextIndex(offset);
            mesh.SetNextIndex((ushort)(offset + 1));
            mesh.SetNextIndex((ushort)(offset + 2));
            mesh.SetNextIndex((ushort)(offset + 2));
            mesh.SetNextIndex((ushort)(offset + 3));
            mesh.SetNextIndex(offset);
        }
        #endregion

        #region Event Handlers
        private void OnAttached(AttachToPanelEvent evt) => generateVisualContent += Draw;
        private void OnDetached(DetachFromPanelEvent evt) => generateVisualContent -= Draw;
        #endregion
    }
}
