using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class BuildCavernSky
    {
        #region Variables & Serialized Fields
        private const string Folder = "Assets/Main/Environment/CavernSky";
        private const string MaterialPath = Folder + "/CavernSkybox.mat";
        private const string PanoramaPath = Folder + "/CavernPanorama.png";
        private const string ShaderPath = Folder + "/CavernSkybox.shader";
        private const string ProfilePath = Folder + "/CavernGlow.asset";
        private const string PrefabPath = Folder + "/CavernAtmosphere.prefab";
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
                throw new InvalidOperationException("Cavern material already exists. Edit it in Inspector.");
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(PanoramaPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(PanoramaPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Cavern sky shader must compile before setup.");

            Material sky = new Material(shader) { name = "CavernSkybox" };
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(PanoramaPath));
            sky.SetColor("_RockTint", new Color(0.17f, 0.21f, 0.3f, 1f));
            sky.SetColor("_GlowColor", new Color(0.09f, 0.42f, 1f, 1f));
            sky.SetFloat("_GlowStrength", 3.2f);
            AssetDatabase.CreateAsset(sky, MaterialPath);
            RenderSettings.skybox = sky;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.8f;
            bloom.intensity.value = 0.4f;
            bloom.scatter.value = 0.65f;
            AssetDatabase.AddObjectToAsset(bloom, profile);
            GameObject atmosphere = new GameObject("Cavern Atmosphere Glow");
            Volume volume = atmosphere.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            PrefabUtility.SaveAsPrefabAssetAndConnect(atmosphere, PrefabPath, InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(atmosphere, "Create cavern atmosphere");

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    Undo.RecordObject(camera, "Enable cavern skybox");
                    camera.clearFlags = CameraClearFlags.Skybox;
                    UniversalAdditionalCameraData data = camera.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null)
                    {
                        Undo.RecordObject(data, "Enable cavern bloom");
                        data.renderPostProcessing = true;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(data);
                    }
                    PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                }
                if (root.name != "Red Fog Below Platforms")
                    continue;
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material fog = new Material(renderer.sharedMaterial) { name = "Cavern_" + renderer.sharedMaterial.name };
                    if (fog.HasProperty("_DeepColor"))
                    {
                        fog.SetColor("_DeepColor", new Color(0.009f, 0.02f, 0.045f, 1f));
                        fog.SetColor("_CloudColor", new Color(0.035f, 0.22f, 0.5f, 1f));
                    }
                    else
                        fog.SetColor("_BaseColor", new Color(0.009f, 0.02f, 0.045f, 1f));
                    AssetDatabase.CreateAsset(fog, Folder + "/" + fog.name + ".mat");
                    Undo.RecordObject(renderer, "Assign cavern floor fog variant");
                    renderer.sharedMaterial = fog;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = sky;
            SceneView.RepaintAll();
            return Validate();
        }

        public static string Validate()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.GetTexture("_MainTex") == null || ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidOperationException("Skybox material, panorama or shader is invalid.");
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null || !profile.TryGet(out Bloom bloom) || !bloom.active)
                throw new InvalidOperationException("Missing active bloom override.");
            if (RenderSettings.skybox != material)
                throw new InvalidOperationException("Cavern skybox is not assigned to active scene.");
            return "PASS: assigned skybox, compiled shader, panorama, bloom profile and editable atmosphere prefab.";
        }

        public static string AddLowFog()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open SampleScene in Edit Mode.");
            GameObject atmosphere = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Cavern Atmosphere Glow")
                    atmosphere = root;
            if (atmosphere == null || atmosphere.transform.childCount != 0)
                throw new InvalidOperationException("Expected an empty cavern atmosphere root.");
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Main/Environment/RedFog/RedFogBelowPlatforms.prefab");
            GameObject fog = (GameObject)PrefabUtility.InstantiatePrefab(source, atmosphere.transform);
            fog.name = "Cavern Low Fog";
            fog.transform.localPosition = new Vector3(0f, -2f, 0f);
            foreach (MeshRenderer renderer in fog.GetComponentsInChildren<MeshRenderer>(true))
            {
                string path = Folder + "/Cavern_" + renderer.sharedMaterial.name + ".mat";
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (renderer.sharedMaterial == null)
                    throw new InvalidOperationException("Missing cavern fog material: " + path);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            PrefabUtility.SaveAsPrefabAssetAndConnect(atmosphere, PrefabPath, InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(fog, "Add cavern low fog");
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
                view.LookAt(new Vector3(0f, 2f, 0f), Quaternion.Euler(12f, 0f, 0f), 65f, false, true);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            SceneView.RepaintAll();
            return "Added editable low fog under platforms; original red fog remains inactive.";
        }

        public static string CapturePreview()
        {
            const int width = 1280;
            const int height = 720;
            const string path = "Temp/RedFogBackup/cavern-skybox.png";
            GameObject preview = new GameObject("Cavern preview") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf);
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Camera camera = preview.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.cullingMask = 0;
                camera.fieldOfView = 75f;
                camera.allowHDR = true;
                camera.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(preview);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
            return path;
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
