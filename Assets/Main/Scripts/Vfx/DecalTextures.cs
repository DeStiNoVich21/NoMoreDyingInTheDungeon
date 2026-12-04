using UnityEngine;

namespace Game.Vfx
{
    public static class DecalTextures
    {
        public static Texture2D Scorch()
        {
            const int size = 128;
            var alpha = new float[size * size];
            float seed = Random.Range(0f, 100f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float angle = Mathf.Atan2(p.y, p.x);
                float edge = 0.72f + Mathf.PerlinNoise(seed + Mathf.Cos(angle) * 1.6f, seed + Mathf.Sin(angle) * 1.6f) * 0.28f;
                float d = p.magnitude / edge;
                float body = Mathf.Clamp01(1f - d);
                float noise = Mathf.PerlinNoise(seed + x * 0.09f, seed + y * 0.09f) * 0.5f + 0.5f;
                alpha[y * size + x] = Mathf.Clamp01(Mathf.Pow(body, 0.6f) * noise * 1.15f);
            }

            return Build(alpha, size, new Color32(18, 14, 12, 255));
        }

        public static Texture2D Crack()
        {
            const int size = 256;
            var alpha = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float scorch = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / 0.55f);
                alpha[y * size + x] = scorch * scorch * 0.55f * (Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.5f + 0.5f);
            }

            const int branches = 9;
            for (int b = 0; b < branches; b++)
            {
                float angle = (b + Random.Range(-0.3f, 0.3f)) / branches * Mathf.PI * 2f;
                DrawCrack(alpha, size, new Vector2(size * 0.5f, size * 0.5f), angle, size * Random.Range(0.32f, 0.48f), 2.6f, 2);
            }

            return Build(alpha, size, new Color32(28, 24, 20, 255));
        }

        public static Texture2D Chip()
        {
            const int size = 64;
            var alpha = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float noise = Mathf.PerlinNoise(x * 0.25f, y * 0.25f);
                alpha[y * size + x] = Mathf.Clamp01((0.75f - d) * 3f) * (0.55f + noise * 0.45f);
            }

            for (int b = 0; b < 5; b++)
                DrawCrack(alpha, size, new Vector2(size * 0.5f, size * 0.5f), Random.Range(0f, Mathf.PI * 2f), size * 0.4f, 1.4f, 0);

            return Build(alpha, size, new Color32(22, 20, 18, 255));
        }

        private static Texture2D Build(float[] alpha, int size, Color32 tint)
        {
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float edge = new Vector2(i % size / (float)size * 2f - 1f, i / size / (float)size * 2f - 1f).magnitude;
                float a = Mathf.Clamp01(alpha[i]) * Mathf.Clamp01((1f - edge) * 4f);
                pixels[i] = new Color32(tint.r, tint.g, tint.b, (byte)(a * 255f));
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static void DrawCrack(float[] alpha, int size, Vector2 from, float angle, float length, float width, int depth)
        {
            Vector2 position = from;
            float travelled = 0f;
            const float step = 3f;
            while (travelled < length)
            {
                angle += Random.Range(-0.35f, 0.35f);
                Vector2 next = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
                float w = Mathf.Lerp(width, 0.6f, travelled / length);
                Stamp(alpha, size, next, w);
                position = next;
                travelled += step;

                if (depth > 0 && Random.value < 0.06f)
                    DrawCrack(alpha, size, position, angle + Random.Range(-1f, 1f), (length - travelled) * 0.6f, w * 0.7f, depth - 1);
            }
        }

        private static void Stamp(float[] alpha, int size, Vector2 center, float radius)
        {
            int r = Mathf.CeilToInt(radius);
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                int px = Mathf.RoundToInt(center.x) + x;
                int py = Mathf.RoundToInt(center.y) + y;
                if (px < 0 || py < 0 || px >= size || py >= size) continue;
                float d = Mathf.Sqrt(x * x + y * y) / Mathf.Max(radius, 0.5f);
                if (d > 1f) continue;
                int i = py * size + px;
                alpha[i] = Mathf.Max(alpha[i], 1f - d * d * 0.5f);
            }
        }
    }
}
