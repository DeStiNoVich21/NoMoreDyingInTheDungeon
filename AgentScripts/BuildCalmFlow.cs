using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class BuildCalmFlow
    {
        #region Variables & Serialized Fields
        private const string Folder = "Assets/Main/Environment/FlowSurface";
        private const string ShaderPath = Folder + "/CalmFlowSurface.shader";
        private const string MaterialPath = Folder + "/CalmFlow_Plane.mat";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static string Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open SampleScene in Edit Mode.");
            GameObject plane = scene.GetRootGameObjects().Single(root => root.name == "Plane (1)");
            MeshRenderer renderer = plane.GetComponent<MeshRenderer>();
            if (renderer == null)
                throw new InvalidOperationException("Plane (1) requires a MeshRenderer.");
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null)
                throw new InvalidOperationException("Calm flow material already exists. Tune it in Inspector.");
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Flow shader must compile before material assignment.");
            Color glow = new Color(0.08f, 0.32f, 0.65f, 1f);
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_GlowColor"))
                glow = RenderSettings.skybox.GetColor("_GlowColor");
            Material material = new Material(shader) { name = "CalmFlow_Plane", enableInstancing = true };
            material.SetColor("_DeepColor", new Color(glow.r * 0.06f, glow.g * 0.06f, glow.b * 0.06f, 1f));
            material.SetColor("_MistColor", new Color(glow.r * 0.65f, glow.g * 0.65f, glow.b * 0.65f, 1f));
            material.SetColor("_WaveColor", new Color(glow.r, glow.g, glow.b, 1f));
            material.SetVector("_WorldTileSize", new Vector4(64f, 64f, 0f, 0f));
            material.SetFloat("_WaveLength", 32f);
            material.SetVector("_InstanceData", new Vector4(0f, 0f, 0f, 1f));
            AssetDatabase.CreateAsset(material, MaterialPath);
            Undo.RecordObject(renderer, "Assign calm flow material to Plane (1)");
            renderer.sharedMaterials = new[] { material };
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            foreach (Camera camera in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Camera>(true)))
            {
                UniversalAdditionalCameraData data = camera.GetComponent<UniversalAdditionalCameraData>();
                if (data == null)
                    continue;
                Undo.RecordObject(data, "Enable depth for flow surface intersections");
                data.requiresDepthOption = CameraOverrideOption.On;
                PrefabUtility.RecordPrefabInstancePropertyModifications(data);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = material;
            SceneView.RepaintAll();
            return Validate();
        }

        public static string Validate()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || ShaderUtil.ShaderHasError(material.shader) || !material.enableInstancing)
                throw new InvalidOperationException("Invalid shader/material or GPU instancing disabled.");
            MeshRenderer renderer = SceneManager.GetActiveScene().GetRootGameObjects()
                .Single(root => root.name == "Plane (1)").GetComponent<MeshRenderer>();
            if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial != material)
                throw new InvalidOperationException("Plane (1) must use the new shared material once.");
            ShaderVariantCollection variants = new ShaderVariantCollection();
            try
            {
                variants.Add(new ShaderVariantCollection.ShaderVariant(material.shader,
                    UnityEngine.Rendering.PassType.ScriptableRenderPipelineDefaultUnlit, new[] { "INSTANCING_ON" }));
                variants.WarmUp();
                if (ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("GPU instancing shader variant failed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(variants);
            }
            return "PASS: shader compiled, INSTANCING_ON variant warmed, GPU Instancing enabled, one shared material on Plane (1).";
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
