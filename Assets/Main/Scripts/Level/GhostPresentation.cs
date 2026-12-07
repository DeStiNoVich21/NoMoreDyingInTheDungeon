using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Level
{
    internal sealed class GhostPresentation : IDisposable
    {
        private const float NearFade = 1.5f;
        private const float FarFade = 4.5f;
        private const float MaxVisibility = 0.65f;
        private const int EffectCount = 8;
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int Rim = Shader.PropertyToID("_UseRim");
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly Color GhostBlue = new(0.18f, 0.74f, 1f);
        private static readonly Color DashBlue = new(0.28f, 0.9f, 1f);
        private static readonly Color ParryBlue = new(0.3f, 0.62f, 1f);
        private static readonly Vector3[] Ring = CreateRing(24);
        private static readonly Vector3[] Spark = CreateSpark();

        private sealed class Echo
        {
            public LineRenderer Line;
            public float Time;
            public float Duration;
            public Vector3 Origin;
            public Vector3 Direction;
            public GhostEventKind Kind;
        }

        private readonly GameObject _host;
        private readonly Transform _body;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _silhouette;
        private readonly TrailRenderer _trail;
        private readonly Echo[] _echoes = new Echo[EffectCount];
        private readonly MaterialPropertyBlock _properties = new();
        private int _nextEcho;
        private bool _bodyActive;

        public GhostPresentation(Material material)
        {
            _host = new GameObject("Personal Best Ghost");
            _body = new GameObject("Ghost Silhouette").transform;
            _body.SetParent(_host.transform, false);
            _mesh = BuildSilhouette();
            _body.gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _silhouette = _body.gameObject.AddComponent<MeshRenderer>();
            ConfigureRenderer(_silhouette, material);
            var trail = new GameObject("Ghost Trail");
            trail.transform.SetParent(_body, false);
            _trail = trail.AddComponent<TrailRenderer>();
            ConfigureRenderer(_trail, material);
            _trail.time = 0.42f;
            _trail.minVertexDistance = 0.08f;
            _trail.startWidth = 0.12f;
            _trail.endWidth = 0.015f;
            _trail.startColor = new Color(1f, 1f, 1f, 0.8f);
            _trail.endColor = new Color(1f, 1f, 1f, 0f);
            _trail.emitting = false;

            for (int i = 0; i < _echoes.Length; i++)
            {
                var child = new GameObject("Ghost Event");
                child.transform.SetParent(_host.transform, false);
                var line = child.AddComponent<LineRenderer>();
                ConfigureRenderer(line, material);
                line.useWorldSpace = false;
                line.loop = true;
                line.startColor = line.endColor = Color.white;
                line.numCornerVertices = 4;
                line.enabled = false;
                _echoes[i] = new Echo { Line = line };
            }

            _host.SetActive(false);
        }

        public void Move(Vector3 position, Quaternion rotation, bool cut, bool visible, Transform camera)
        {
            if (!_host.activeSelf) _host.SetActive(true);
            _body.SetPositionAndRotation(position, rotation);
            if (cut || _bodyActive != visible) _trail.Clear();
            if (_bodyActive != visible)
            {
                _bodyActive = visible;
                _silhouette.enabled = visible;
                _trail.enabled = _trail.emitting = visible;
            }

            if (!visible) return;
            float fade = Fade(position, camera);
            SetVisual(_silhouette, GhostBlue, fade, true);
            SetVisual(_trail, GhostBlue, fade, false);
        }

        public void Spawn(GhostEvent evt, float now)
        {
            float duration = evt.Kind == GhostEventKind.Dash ? 0.3f : 0.34f;
            if (now - evt.Time >= duration) return;

            Echo echo = _echoes[_nextEcho];
            _nextEcho = (_nextEcho + 1) % _echoes.Length;
            echo.Kind = evt.Kind;
            echo.Time = evt.Time;
            echo.Duration = duration;
            echo.Direction = evt.Direction.sqrMagnitude > 0.001f ? evt.Direction.normalized : Vector3.forward;
            echo.Origin = evt.Kind == GhostEventKind.Dash ? evt.Position - echo.Direction * 0.5f : evt.Position;
            Transform fx = echo.Line.transform;
            fx.SetPositionAndRotation(echo.Origin, Quaternion.LookRotation(echo.Direction,
                Mathf.Abs(Vector3.Dot(echo.Direction, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up));
            Vector3[] points = evt.Kind == GhostEventKind.Dash ? Ring : Spark;
            echo.Line.positionCount = points.Length;
            echo.Line.SetPositions(points);
            echo.Line.enabled = true;
        }

        public void TickEffects(float time, Transform camera)
        {
            foreach (Echo echo in _echoes)
            {
                if (!echo.Line.enabled) continue;
                float t = Mathf.Clamp01((time - echo.Time) / echo.Duration);
                if (t >= 1f)
                {
                    echo.Line.enabled = false;
                    continue;
                }

                bool dash = echo.Kind == GhostEventKind.Dash;
                Transform fx = echo.Line.transform;
                fx.position = dash ? echo.Origin - echo.Direction * (0.45f * t) : echo.Origin;
                fx.localScale = Vector3.one * Mathf.Lerp(dash ? 0.4f : 0.25f, dash ? 1.5f : 0.95f, t);
                echo.Line.widthMultiplier = Mathf.Lerp(0.055f, 0.012f, t);
                SetVisual(echo.Line, dash ? DashBlue : ParryBlue, Fade(fx.position, camera) * (1f - t), false);
            }
        }

        public void Hide()
        {
            if (!_host.activeSelf) return;
            _trail.emitting = false;
            _trail.Clear();
            _bodyActive = false;
            _silhouette.enabled = _trail.enabled = false;
            _nextEcho = 0;
            foreach (Echo echo in _echoes) echo.Line.enabled = false;
            _host.SetActive(false);
        }

        public void Dispose()
        {
            Object.Destroy(_host);
            Object.Destroy(_mesh);
        }

        private static float Fade(Vector3 position, Transform camera) => !camera
            ? MaxVisibility
            : MaxVisibility * Mathf.InverseLerp(NearFade, FarFade, Vector3.Distance(camera.position, position));

        private void SetVisual(Renderer renderer, Color tint, float visibility, bool rim)
        {
            _properties.SetColor(Tint, tint);
            _properties.SetFloat(Visibility, visibility);
            _properties.SetFloat(Rim, rim ? 1f : 0f);
            renderer.SetPropertyBlock(_properties);
        }

        private static void ConfigureRenderer(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Vector3[] CreateRing(int count)
        {
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                points[i] = new Vector3(Mathf.Cos(angle) * 0.53f, Mathf.Sin(angle) * 0.58f, 0f);
            }
            return points;
        }

        private static Vector3[] CreateSpark()
        {
            var points = new Vector3[8];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = 2f * Mathf.PI * i / points.Length;
                float radius = i % 2 == 0 ? 0.72f : 0.16f;
                points[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            }
            return points;
        }

        private static Mesh BuildSilhouette()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            AddEllipsoid(new Vector3(0f, 0.01f, 0f), new Vector3(0.32f, 0.45f, 0.22f), vertices, normals, triangles);
            AddEllipsoid(new Vector3(0f, 0.63f, 0f), new Vector3(0.22f, 0.26f, 0.21f), vertices, normals, triangles);
            for (int side = -1; side <= 1; side += 2)
            {
                AddEllipsoid(new Vector3(0.31f * side, 0.015f, 0f), new Vector3(0.10f, 0.34f, 0.11f), vertices, normals, triangles);
                AddEllipsoid(new Vector3(0.14f * side, -0.48f, 0f), new Vector3(0.13f, 0.42f, 0.13f), vertices, normals, triangles);
            }

            var mesh = new Mesh { name = "Ghost silhouette" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddEllipsoid(Vector3 center, Vector3 radius, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            const int slices = 12;
            const int rings = 8;
            int start = vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = Mathf.PI * ring / rings;
                for (int slice = 0; slice <= slices; slice++)
                {
                    float longitude = 2f * Mathf.PI * slice / slices;
                    var unit = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude),
                        Mathf.Sin(latitude) * Mathf.Sin(longitude));
                    vertices.Add(center + Vector3.Scale(unit, radius));
                    normals.Add(new Vector3(unit.x / radius.x, unit.y / radius.y, unit.z / radius.z).normalized);
                    if (ring == rings || slice == slices) continue;
                    int top = start + ring * (slices + 1) + slice;
                    int bottom = top + slices + 1;
                    triangles.Add(top);
                    triangles.Add(top + 1);
                    triangles.Add(bottom);
                    triangles.Add(top + 1);
                    triangles.Add(bottom + 1);
                    triangles.Add(bottom);
                }
            }
        }
    }
}
