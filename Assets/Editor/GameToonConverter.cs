using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    public static class GameToonConverter
    {
        private const string ShaderName = "Game/Toon";
        private const string DefaultMaterialPath = "Assets/Main/Materials/GameToon_Default.mat";

        private static readonly string[] Convertible =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Baked Lit",
            "Universal Render Pipeline/Unlit",
            "FlexibleCelShader/Cel Outline",
            "FlexibleCelShader/Cel No Outline",
            "Standard",
        };

        [MenuItem("Tools/Rendering/Convert Selection To Game Toon")]
        private static void ConvertSelection()
        {
            Shader toon = Shader.Find(ShaderName);
            if (!toon)
            {
                Debug.LogError($"GameToonConverter: шейдер '{ShaderName}' не найден.");
                return;
            }

            var materials = new HashSet<Material>();
            foreach (Object item in Selection.objects)
            {
                if (item is Material material) materials.Add(material);
                else if (item is GameObject go)
                    foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
                        foreach (Material shared in renderer.sharedMaterials)
                            if (shared) materials.Add(shared);
            }

            int converted = 0, skipped = 0;
            foreach (Material material in materials)
            {
                if (!AssetDatabase.Contains(material) || AssetDatabase.GetAssetPath(material).EndsWith(".fbx")
                    || material.shader == toon || !Convertible.Contains(material.shader.name))
                {
                    skipped++;
                    continue;
                }

                Undo.RecordObject(material, "Convert To Game Toon");
                Convert(material, toon);
                EditorUtility.SetDirty(material);
                converted++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"GameToonConverter: переведено {converted}, пропущено {skipped} (чужие шейдеры, встроенные в FBX или уже Game/Toon).");
        }

        [MenuItem("Tools/Rendering/Convert Selection To Game Toon", true)]
        private static bool CanConvertSelection() => Selection.objects.Length > 0;

        [MenuItem("Tools/Rendering/Create Game Toon Default Material")]
        private static void CreateDefault()
        {
            Shader toon = Shader.Find(ShaderName);
            if (!toon) return;
            var existing = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
            if (existing)
            {
                Selection.activeObject = existing;
                return;
            }

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DefaultMaterialPath)!);
            var material = new Material(toon) { name = "GameToon_Default" };
            material.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f));
            material.SetFloat("_OutlineSize", 4f);
            material.SetFloat("_OutlineScreenSpace", 1f);
            AssetDatabase.CreateAsset(material, DefaultMaterialPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = material;
        }

        internal static void Convert(Material material, Shader toon)
        {
            Texture baseMap = ReadTexture(material, "_BaseMap", "_MainTex");
            Color baseColor = ReadColor(material, Color.white, "_BaseColor", "_Color");
            Texture normal = ReadTexture(material, "_BumpMap", "_NormalTex");
            Texture emissionMap = ReadTexture(material, "_EmissionMap", "_EmmisTex");
            Color emission = ReadColor(material, Color.black, "_EmissionColor");
            bool emissive = material.IsKeywordEnabled("_EMISSION") || emissionMap && !material.HasProperty("_EmissionColor");
            bool clip = material.IsKeywordEnabled("_ALPHATEST_ON") || material.GetFloatOr("_AlphaClip") > 0.5f;
            float cutoff = material.GetFloatOr("_Cutoff", 0.5f);
            Vector2 scale = material.HasProperty("_BaseMap") ? material.GetTextureScale("_BaseMap") : material.mainTextureScale;
            Vector2 offset = material.HasProperty("_BaseMap") ? material.GetTextureOffset("_BaseMap") : material.mainTextureOffset;
            float outline = material.GetFloatOr("_OutlineSize", 0f);
            bool fromCel = material.shader.name.StartsWith("FlexibleCelShader");

            var cel = new Dictionary<string, float>();
            var celColors = new Dictionary<string, Color>();
            if (fromCel)
            {
                foreach (string name in new[] { "_RampLevels", "_LightScalar", "_HighIntensity", "_LowIntensity", "_RimAlpha", "_RimPower",
                             "_RimDropOff", "_FresnelBrightness", "_FresnelPower", "_FresnelShadowDropoff" })
                    if (material.HasProperty(name)) cel[name] = material.GetFloat(name);
                foreach (string name in new[] { "_HighColor", "_LowColor", "_RimColor", "_FresnelColor", "_OutlineColor" })
                    if (material.HasProperty(name)) celColors[name] = material.GetColor(name);
            }

            material.shader = toon;
            material.SetTexture("_BaseMap", baseMap);
            material.SetTextureScale("_BaseMap", scale);
            material.SetTextureOffset("_BaseMap", offset);
            material.SetColor("_BaseColor", baseColor);

            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_UseNormalMap", normal ? 1f : 0f);
            SetKeyword(material, "_NORMALMAP", normal);

            material.SetTexture("_EmissionMap", emissionMap);
            material.SetColor("_EmissionColor", emissive && emission.maxColorComponent <= 0f ? Color.white : emission);
            material.SetFloat("_UseEmission", emissive ? 1f : 0f);
            SetKeyword(material, "_EMISSION", emissive);

            material.SetFloat("_AlphaClip", clip ? 1f : 0f);
            material.SetFloat("_Cutoff", cutoff);
            SetKeyword(material, "_ALPHATEST_ON", clip);

            material.SetFloat("_OutlineSize", outline);
            foreach (KeyValuePair<string, float> pair in cel) material.SetFloat(pair.Key, pair.Value);
            foreach (KeyValuePair<string, Color> pair in celColors) material.SetColor(pair.Key, pair.Value);
            if (fromCel) material.SetFloat("_AmbientStrength", 0f);
        }

        private static Texture ReadTexture(Material material, params string[] names)
        {
            foreach (string name in names)
                if (material.HasProperty(name) && material.GetTexture(name))
                    return material.GetTexture(name);
            return null;
        }

        private static Color ReadColor(Material material, Color fallback, params string[] names)
        {
            foreach (string name in names)
                if (material.HasColor(name))
                    return material.GetColor(name);
            return fallback;
        }

        private static float GetFloatOr(this Material material, string name, float fallback = 0f) =>
            material.HasFloat(name) ? material.GetFloat(name) : fallback;

        private static void SetKeyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }
    }
}
