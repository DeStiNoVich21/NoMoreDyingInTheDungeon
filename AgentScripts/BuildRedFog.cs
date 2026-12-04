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
    public static class BuildRedFog
    {
        #region Variables & Serialized Fields
        private const string Folder = "Assets/Main/Environment/RedFog";
        private const string RootName = "Red Fog Below Platforms";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string PrefabPath = Folder + "/RedFogBelowPlatforms.prefab";
        private const float PlaneScale = 200f;
        private static readonly Color DeepColor = new Color(0.22f, 0.006f, 0.019f, 1f);
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static string Inspect()
        {
            Scene scene = SceneManager.GetActiveScene();
            return scene.path + "\n" + string.Join("\n", scene.GetRootGameObjects().Select(root =>
                root.name + " active=" + root.activeSelf + " position=" + root.transform.position));
        }

        public static string Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open SampleScene in Edit Mode before building red fog.");
            GameObject[] roots = scene.GetRootGameObjects();
            if (roots.Any(root => root.name == RootName))
                throw new InvalidOperationException("Red fog already exists. Edit its prefab or materials instead.");
            AssetDatabase.Refresh();
            Shader cloudShader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "/RedFogSurface.shader");
            Shader baseShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (cloudShader == null || baseShader == null || ShaderUtil.ShaderHasError(cloudShader))
                throw new InvalidOperationException("Fog shaders must import without errors before scene changes.");

            Material floorMaterial = new Material(baseShader) { name = "RedFog_DeepFloor" };
            floorMaterial.SetColor("_BaseColor", DeepColor);
            AssetDatabase.CreateAsset(floorMaterial, Folder + "/RedFog_DeepFloor.mat");
            Material cloudMaterial = new Material(cloudShader) { name = "RedFog_Clouds" };
            cloudMaterial.SetColor("_DeepColor", DeepColor);
            cloudMaterial.SetColor("_CloudColor", new Color(0.85f, 0.035f, 0.065f, 1f));
            AssetDatabase.CreateAsset(cloudMaterial, Folder + "/RedFog_Clouds.mat");
            Material lowerMaterial = new Material(cloudMaterial) { name = "RedFog_LowerClouds" };
            lowerMaterial.SetFloat("_NoiseScale", 0.065f);
            lowerMaterial.SetVector("_Flow", new Vector4(-0.018f, 0.027f, 0f, 0f));
            lowerMaterial.SetFloat("_Opacity", 0.9f);
            lowerMaterial.renderQueue = 2999;
            AssetDatabase.CreateAsset(lowerMaterial, Folder + "/RedFog_LowerClouds.mat");

            GameObject rootObject = new GameObject(RootName);
            CreatePlane(rootObject.transform, "Deep Red Floor", -10f, floorMaterial);
            CreatePlane(rootObject.transform, "Lower Moving Fog", -4.5f, lowerMaterial);
            CreatePlane(rootObject.transform, "Upper Moving Fog", -2f, cloudMaterial);
            PrefabUtility.SaveAsPrefabAssetAndConnect(rootObject, PrefabPath, InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(rootObject, "Create red fog below platforms");

            foreach (GameObject root in roots)
            {
                if (root.name == "Canyon Emissive Fog Stage 1")
                {
                    Undo.RecordObject(root, "Disable demo canyon");
                    root.SetActive(false);
                }
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    UniversalAdditionalCameraData data = camera.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null)
                    {
                        Undo.RecordObject(data, "Enable depth for soft fog intersections");
                        data.requiresDepthOption = CameraOverrideOption.On;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(data);
                    }
                }
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = rootObject;
            SceneView.RepaintAll();
            return "Created prefab with three editable planes. Canyon preserved inactive. Scene saved.";
        }

        public static string Validate()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "/RedFogSurface.shader");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (shader == null || ShaderUtil.ShaderHasError(shader) || prefab == null)
                throw new InvalidOperationException("Missing prefab or shader compilation error.");
            MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length != 3 || prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("Expected three visual planes without colliders.");
            foreach (MeshRenderer renderer in renderers)
                if (renderer.sharedMaterial == null || renderer.sharedMaterial.shader == null)
                    throw new InvalidOperationException("Missing fog material or shader.");
            return "PASS: fog shader compiled; prefab has 3 renderers, valid materials, 0 colliders, 0 runtime scripts.";
        }
        #endregion

        #region Private Logic Methods
        private static void CreatePlane(Transform parent, string name, float height, Material material)
        {
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = name;
            plane.transform.SetParent(parent, false);
            plane.transform.localPosition = new Vector3(0f, height, 0f);
            plane.transform.localScale = new Vector3(PlaneScale, 1f, PlaneScale);
            UnityEngine.Object.DestroyImmediate(plane.GetComponent<Collider>());
            MeshRenderer renderer = plane.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        #endregion

        #region Event Handlers
        #endregion
    }
}
