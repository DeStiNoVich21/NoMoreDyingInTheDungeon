using System.Collections.Generic;
using UnityEngine;

namespace Game.Vfx
{
    public static class SurfaceDecals
    {
        public enum Kind { Scorch, Crack, Chip }

        private const int MaxDecals = 64;
        private const string ShaderName = "Game/Projected Decal";

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Dictionary<Kind, Material> Materials = new();
        private static readonly Dictionary<Kind, Texture2D> Textures = new();
        private static readonly Queue<Decal> Pool = new();
        private static readonly List<Decal> Active = new();
        private static Shader _shader;
        private static Mesh _cube;
        private static Host _host;

        private sealed class Decal
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public Color Color;
            public float Born;
            public float Life;
            public float Fade;
        }

        public static void SetShader(Shader shader)
        {
            if (shader) _shader = shader;
        }

        public static bool Spawn(Vector3 point, Vector3 normal, float size, Kind kind, Color color, float life, float fade = 1f)
        {
            if (size <= 0.01f || life <= 0f) return false;
            Material material = MaterialFor(kind);
            if (!material) return false;
            EnsureHost();

            Decal decal = Take();
            if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal.normalized) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up);
            decal.Object.transform.SetPositionAndRotation(point, rotation);
            decal.Object.transform.localScale = new Vector3(size, Mathf.Max(0.4f, size * 0.5f), size);
            decal.Renderer.sharedMaterial = material;
            decal.Color = color;
            decal.Born = Time.time;
            decal.Life = life;
            decal.Fade = Mathf.Clamp(fade, 0.01f, life);
            Apply(decal, 1f);
            decal.Object.SetActive(true);
            Active.Add(decal);
            return true;
        }

        public static bool SpawnOnSurface(Vector3 point, float searchDistance, int mask, float size, Kind kind, Color color, float life, float fade = 1f)
        {
            if (!SurfaceProbe.TryFind(point, searchDistance, mask, out RaycastHit hit)) return false;
            return Spawn(hit.point, hit.normal, size, kind, color, life, fade);
        }

        public static void Clear()
        {
            for (int i = Active.Count - 1; i >= 0; i--) Release(Active[i]);
            Active.Clear();
        }

        private static void Tick()
        {
            float now = Time.time;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                Decal decal = Active[i];
                if (!decal.Object)
                {
                    Active.RemoveAt(i);
                    continue;
                }

                float age = now - decal.Born;
                if (age >= decal.Life)
                {
                    Release(decal);
                    Active.RemoveAt(i);
                    continue;
                }

                float left = decal.Life - age;
                if (left < decal.Fade) Apply(decal, left / decal.Fade);
            }
        }

        private static void Apply(Decal decal, float alpha)
        {
            Color color = decal.Color;
            color.a *= alpha;
            decal.Block.SetColor(ColorId, color);
            decal.Renderer.SetPropertyBlock(decal.Block);
        }

        private static Decal Take()
        {
            if (Active.Count >= MaxDecals)
            {
                Decal oldest = Active[0];
                Active.RemoveAt(0);
                return oldest;
            }

            while (Pool.Count > 0)
            {
                Decal pooled = Pool.Dequeue();
                if (pooled.Object) return pooled;
            }

            var go = new GameObject("Decal");
            go.transform.SetParent(_host.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Cube();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return new Decal { Object = go, Renderer = renderer, Block = new MaterialPropertyBlock() };
        }

        private static void Release(Decal decal)
        {
            if (!decal.Object) return;
            decal.Object.SetActive(false);
            Pool.Enqueue(decal);
        }

        private static void EnsureHost()
        {
            if (_host) return;
            var go = new GameObject("Surface Decals");
            Object.DontDestroyOnLoad(go);
            _host = go.AddComponent<Host>();
            Active.Clear();
            Pool.Clear();
        }

        private static Mesh Cube()
        {
            if (_cube) return _cube;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(cube);
            return _cube;
        }

        private static Material MaterialFor(Kind kind)
        {
            if (Materials.TryGetValue(kind, out Material existing) && existing) return existing;
            if (!_shader) _shader = Shader.Find(ShaderName);
            if (!_shader) return null;
            var material = new Material(_shader) { name = "Decal " + kind, mainTexture = TextureFor(kind) };
            Materials[kind] = material;
            return material;
        }

        private static Texture2D TextureFor(Kind kind)
        {
            if (Textures.TryGetValue(kind, out Texture2D existing) && existing) return existing;
            Texture2D texture = kind switch
            {
                Kind.Crack => DecalTextures.Crack(),
                Kind.Chip => DecalTextures.Chip(),
                _ => DecalTextures.Scorch(),
            };
            Textures[kind] = texture;
            return texture;
        }

        private sealed class Host : MonoBehaviour
        {
            private void LateUpdate() => Tick();
        }
    }
}
