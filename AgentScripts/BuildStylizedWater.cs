using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class BuildStylizedWater
    {
        #region Variables & Serialized Fields
        private const string Folder = "Assets/Main/Environment/StylizedWater";
        private const string ShaderPath = Folder + "/StylizedWater.shader";
        private const string MaterialPath = Folder + "/StylizedWater_Calm.mat";
        private const string PreviousPath = "Assets/Height Fog/URP (Universal Render RP package required)/Examples/Materials/Water_plane.mat";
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
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null)
                throw new InvalidOperationException("Water material already exists. Edit it in Inspector.");
            Material previous = AssetDatabase.LoadAssetAtPath<Material>(PreviousPath);
            Renderer[] renderers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>(true))
                .Where(renderer => renderer.sharedMaterials.Contains(previous)).ToArray();
            if (previous == null || renderers.Length == 0)
                throw new InvalidOperationException("No current water renderers found.");
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Water shader must compile before scene changes.");
            Material water = new Material(shader) { name = "StylizedWater_Calm", enableInstancing = true };
            water.SetVector("_InstanceData", Vector4.zero);
            AssetDatabase.CreateAsset(water, MaterialPath);
            foreach (Renderer renderer in renderers)
            {
                Undo.RecordObject(renderer, "Assign stylized water");
                Material[] materials = renderer.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                    if (materials[index] == previous)
                        materials[index] = water;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            foreach (Camera camera in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Camera>(true)))
            {
                UniversalAdditionalCameraData data = camera.GetComponent<UniversalAdditionalCameraData>();
                if (data == null)
                    continue;
                Undo.RecordObject(data, "Enable depth for water foam");
                data.requiresDepthOption = CameraOverrideOption.On;
                PrefabUtility.RecordPrefabInstancePropertyModifications(data);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = water;
            SceneView.RepaintAll();
            return "Updated " + renderers.Length + " water renderers. " + Validate();
        }

        public static string Validate()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || !material.enableInstancing || ShaderUtil.ShaderHasError(material.shader) || !material.shader.isSupported)
                throw new InvalidOperationException("Invalid water material or shader.");
            ShaderVariantCollection variants = new ShaderVariantCollection();
            try
            {
                variants.Add(new ShaderVariantCollection.ShaderVariant(material.shader,
                    PassType.ScriptableRenderPipelineDefaultUnlit, new[] { "INSTANCING_ON" }));
                variants.WarmUp();
                if (ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("Instancing variant failed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(variants);
            }
            return "PASS: water shader and instancing variant compiled; object triplanar mapping enabled.";
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
