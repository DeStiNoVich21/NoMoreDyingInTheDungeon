using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [UxmlElement]
    public partial class LoadingDieElement : VisualElement
    {
        #region Variables & Serialized Fields
        private const float GoldenRatio = 1.618034f;
        private const float RadiusScale = 0.22f;
        private const float Tilt = 21f;
        private const float RollRatio = 0.32f;
        private const float EdgeWidth = 1.5f;
        private const float MinimumShade = 0.3f;
        private static readonly Color _gold = new(0.89f, 0.69f, 0.35f);
        private static readonly Color _shadow = new(0.10f, 0.07f, 0.04f);
        private static readonly Vector3 _light = new Vector3(-0.4f, 0.6f, 1f).normalized;
        private static readonly Vector3[] _vertices =
        {
            new(0,-1,-GoldenRatio), new(0,-1,GoldenRatio), new(0,1,-GoldenRatio), new(0,1,GoldenRatio),
            new(-1,-GoldenRatio,0), new(-1,GoldenRatio,0), new(1,-GoldenRatio,0), new(1,GoldenRatio,0),
            new(-GoldenRatio,0,-1), new(GoldenRatio,0,-1), new(-GoldenRatio,0,1), new(GoldenRatio,0,1)
        };
        private static readonly (int A, int B, int C)[] _faces =
        {
            (0,4,8), (2,8,5), (2,9,0), (2,0,8), (6,1,4), (6,0,9), (6,4,0), (10,5,8), (10,8,4), (10,4,1),
            (10,1,3), (10,3,5), (7,5,3), (7,2,5), (7,9,2), (11,6,9), (11,3,1), (11,1,6), (11,7,3), (11,9,7)
        };
        private readonly Vector3[] _rotated = new Vector3[_vertices.Length];
        private float _angle;
        #endregion

        #region Unity Lifecycle
        public LoadingDieElement()
        {
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }
        #endregion

        #region Public API
        public void SetAngle(float angle)
        {
            if (Mathf.Approximately(_angle, angle)) return;
            _angle = angle;
            MarkDirtyRepaint();
        }
        #endregion

        #region Private Logic Methods
        private void Draw(MeshGenerationContext context)
        {
            Rect bounds = contentRect;
            if (bounds.width <= 0f || bounds.height <= 0f) return;

            float scale = Mathf.Min(bounds.width, bounds.height) * RadiusScale;
            Quaternion rotation = Quaternion.Euler(Tilt, _angle, _angle * RollRatio);
            for (int index = 0; index < _vertices.Length; index++)
                _rotated[index] = rotation * _vertices[index];

            Painter2D painter = context.painter2D;
            painter.lineWidth = EdgeWidth;
            painter.strokeColor = _gold;
            foreach (var face in _faces)
            {
                Vector3 a = _rotated[face.A];
                Vector3 b = _rotated[face.B];
                Vector3 c = _rotated[face.C];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (normal.z <= 0f) continue;

                float shade = Mathf.Max(MinimumShade, Vector3.Dot(normal, _light));
                painter.fillColor = Color.Lerp(_shadow, _gold, shade);
                painter.BeginPath();
                painter.MoveTo(Project(a, bounds.center, scale));
                painter.LineTo(Project(b, bounds.center, scale));
                painter.LineTo(Project(c, bounds.center, scale));
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
            }
        }

        private static Vector2 Project(Vector3 point, Vector2 center, float scale) =>
            center + new Vector2(point.x, -point.y) * scale;
        #endregion

        #region Event Handlers
        private void OnAttached(AttachToPanelEvent evt) => generateVisualContent += Draw;
        private void OnDetached(DetachFromPanelEvent evt) => generateVisualContent -= Draw;
        #endregion
    }
}
