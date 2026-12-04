using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Game.Dice
{
    public static class DieFactory
    {
        private const float Phi = 1.6180339887f;

        public static bool Supports(int sides) => sides is 4 or 6 or 8 or 10 or 12;

        public static GameObject Create(int sides, Transform parent, int layer, Material body, Color ink, Rigidbody physicsTemplate)
        {
            List<Vector3> points = Points(sides);
            List<Face> faces = Hull(points);
            AssignValues(faces, sides);

            var go = new GameObject($"d{sides}");
            go.transform.SetParent(parent, false);
            go.layer = layer;

            Mesh mesh = BuildMesh(points, faces, sides);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = body;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;

            var diceSides = go.AddComponent<DiceSides>();
            var sideList = new DiceSide[faces.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                Face face = faces[i];
                sideList[i] = new DiceSide
                {
                    Center = face.Center,
                    Normal = sides == 4 ? -face.Normal : face.Normal,
                    Value = face.Value,
                };
            }
            diceSides.Sides = sideList;

            var body3d = go.AddComponent<Rigidbody>();
            if (physicsTemplate)
            {
                body3d.mass = physicsTemplate.mass;
                body3d.linearDamping = physicsTemplate.linearDamping;
                body3d.angularDamping = physicsTemplate.angularDamping;
                body3d.interpolation = physicsTemplate.interpolation;
                body3d.collisionDetectionMode = physicsTemplate.collisionDetectionMode;
            }

            AddLabels(go.transform, points, faces, sides, layer, ink);
            go.AddComponent<DiceRoller>();
            return go;
        }

        private sealed class Face
        {
            public List<int> Vertices = new();
            public Vector3 Normal;
            public Vector3 Center;
            public int Value;
        }

        private static List<Vector3> Points(int sides)
        {
            var points = new List<Vector3>();
            switch (sides)
            {
                case 4:
                    points.Add(new Vector3(1, 1, 1));
                    points.Add(new Vector3(1, -1, -1));
                    points.Add(new Vector3(-1, 1, -1));
                    points.Add(new Vector3(-1, -1, 1));
                    break;
                case 6:
                    for (int i = 0; i < 8; i++)
                        points.Add(new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    break;
                case 8:
                    points.Add(Vector3.right); points.Add(Vector3.left);
                    points.Add(Vector3.up); points.Add(Vector3.down);
                    points.Add(Vector3.forward); points.Add(Vector3.back);
                    break;
                case 10:
                    const float apex = 1f;
                    float cos36 = Mathf.Cos(36f * Mathf.Deg2Rad);
                    float ring = apex / (2f / (1f - cos36) - 1f);
                    points.Add(new Vector3(0, apex, 0));
                    points.Add(new Vector3(0, -apex, 0));
                    for (int i = 0; i < 10; i++)
                    {
                        float angle = i * 36f * Mathf.Deg2Rad;
                        points.Add(new Vector3(Mathf.Cos(angle), i % 2 == 0 ? -ring : ring, Mathf.Sin(angle)));
                    }
                    break;
                case 12:
                    float inv = 1f / Phi;
                    for (int i = 0; i < 8; i++)
                        points.Add(new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i & 1) == 0 ? -inv : inv;
                        float b = (i & 2) == 0 ? -Phi : Phi;
                        points.Add(new Vector3(0, a, b));
                        points.Add(new Vector3(a, b, 0));
                        points.Add(new Vector3(b, 0, a));
                    }
                    break;
            }

            float max = 0f;
            foreach (Vector3 p in points) max = Mathf.Max(max, p.magnitude);
            for (int i = 0; i < points.Count; i++) points[i] /= max;
            return points;
        }

        private static List<Face> Hull(List<Vector3> points)
        {
            var faces = new List<Face>();
            int n = points.Count;
            for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
            for (int c = b + 1; c < n; c++)
            {
                Vector3 normal = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                if (normal.sqrMagnitude < 1e-8f) continue;
                normal.Normalize();
                float d = Vector3.Dot(normal, points[a]);
                bool above = false, below = false;
                for (int i = 0; i < n && !(above && below); i++)
                {
                    float s = Vector3.Dot(normal, points[i]) - d;
                    if (s > 1e-4f) above = true;
                    else if (s < -1e-4f) below = true;
                }
                if (above && below) continue;
                if (above) { normal = -normal; d = -d; }

                bool known = false;
                foreach (Face f in faces)
                    if (Vector3.Dot(f.Normal, normal) > 0.9999f) { known = true; break; }
                if (known) continue;

                var face = new Face { Normal = normal };
                for (int i = 0; i < n; i++)
                    if (Mathf.Abs(Vector3.Dot(normal, points[i]) - d) < 1e-4f) face.Vertices.Add(i);

                Vector3 center = Vector3.zero;
                foreach (int v in face.Vertices) center += points[v];
                center /= face.Vertices.Count;
                face.Center = center;

                Vector3 reference = (points[face.Vertices[0]] - center).normalized;
                Vector3 side = Vector3.Cross(normal, reference);
                face.Vertices.Sort((x, y) =>
                {
                    Vector3 dx = points[x] - center, dy = points[y] - center;
                    float ax = Mathf.Atan2(Vector3.Dot(dx, side), Vector3.Dot(dx, reference));
                    float ay = Mathf.Atan2(Vector3.Dot(dy, side), Vector3.Dot(dy, reference));
                    return ax.CompareTo(ay);
                });
                faces.Add(face);
            }
            return faces;
        }

        private static void AssignValues(List<Face> faces, int sides)
        {
            int next = 1;
            foreach (Face face in faces)
            {
                if (face.Value != 0) continue;
                face.Value = next++;
                if (sides == 4) continue;
                foreach (Face other in faces)
                {
                    if (other.Value != 0 || Vector3.Dot(other.Normal, face.Normal) > -0.999f) continue;
                    other.Value = sides + 1 - face.Value;
                    break;
                }
                while (faces.Exists(f => f.Value == next)) next++;
            }
        }

        private static Mesh BuildMesh(List<Vector3> points, List<Face> faces, int sides)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Face face in faces)
            {
                int start = vertices.Count;
                foreach (int v in face.Vertices)
                {
                    vertices.Add(points[v]);
                    normals.Add(face.Normal);
                }
                for (int i = 1; i < face.Vertices.Count - 1; i++)
                {
                    triangles.Add(start);
                    triangles.Add(start + i + 1);
                    triangles.Add(start + i);
                }
            }

            var mesh = new Mesh { name = $"d{sides}" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            FixWinding(mesh, faces);
            return mesh;
        }

        private static void FixWinding(Mesh mesh, List<Face> faces)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Vector3 center = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                if (Vector3.Dot(n, center) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            mesh.triangles = t;
        }

        private static void AddLabels(Transform die, List<Vector3> points, List<Face> faces, int sides, int layer, Color ink)
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (sides == 4)
            {
                foreach (Face face in faces)
                foreach (int vertex in face.Vertices)
                {
                    Face opposite = faces.Find(f => !f.Vertices.Contains(vertex));
                    Vector3 corner = points[vertex];
                    Vector3 position = Vector3.Lerp(face.Center, corner, 0.55f);
                    Vector3 up = Vector3.ProjectOnPlane(corner - face.Center, face.Normal).normalized;
                    Label(die, opposite.Value.ToString(), position, face.Normal, up, 0.28f, font, layer, ink);
                }
                return;
            }

            float size = sides switch { 6 => 0.62f, 8 => 0.42f, 10 => 0.36f, _ => 0.36f };
            foreach (Face face in faces)
            {
                Vector3 up = sides == 10
                    ? Vector3.ProjectOnPlane(Vector3.up * Mathf.Sign(face.Normal.y), face.Normal).normalized
                    : Vector3.ProjectOnPlane(points[face.Vertices[0]] - face.Center, face.Normal).normalized;
                Vector3 position = face.Center;
                string text = face.Value.ToString();
                if (sides >= 10 && (face.Value == 6 || face.Value == 9)) text += ".";
                Label(die, text, position, face.Normal, up, size, font, layer, ink);
            }
        }

        private static void Label(Transform die, string text, Vector3 position, Vector3 normal, Vector3 up, float height,
            TMP_FontAsset font, int layer, Color ink)
        {
            var go = new GameObject($"Label {text}");
            go.layer = layer;
            go.transform.SetParent(die, false);
            go.transform.localPosition = position + normal * 0.004f;
            go.transform.localRotation = Quaternion.LookRotation(-normal, up);

            var label = go.AddComponent<TextMeshPro>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = height * 10f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = ink;
            label.rectTransform.sizeDelta = new Vector2(2f, 2f);
            label.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
