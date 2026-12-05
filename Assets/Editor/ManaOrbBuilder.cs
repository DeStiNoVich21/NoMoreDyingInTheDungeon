using Game.Gameplay.Rollback;
using Game.Spells;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    public static class ManaOrbBuilder
    {
        private const string Folder = "Assets/Main/Prefabs/Mana Orb";
        private const string PrefabPath = "Assets/Main/Prefabs/Mana Orb.prefab";

        [MenuItem("Tools/Level/Create Mana Orb Prefab")]
        private static void Create()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Main/Prefabs", "Mana Orb");

            Texture2D glowTexture = LoadOrCreate(Folder + "/Mana Glow.asset", () => ManaOrbBurst.CreateSoftTexture(128));
            Material glow = LoadOrCreate(Folder + "/Mana Glow.mat", () => new Material(Shader.Find("Sprites/Default")));
            glow.mainTexture = glowTexture;
            Material shell = LoadOrCreate(Folder + "/Mana Shell.mat", () => new Material(Shader.Find("Sprites/Default")));
            Material core = LoadOrCreate(Folder + "/Mana Core.mat", () =>
                new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")));
            core.SetFloat("_Smoothness", 0.9f);
            core.SetColor("_BaseColor", new Color(0.6f, 0.85f, 1f));
            core.SetColor("_EmissionColor", new Color(0.8f, 0.95f, 1f) * 3f);
            core.EnableKeyword("_EMISSION");
            core.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(glow);
            EditorUtility.SetDirty(shell);
            EditorUtility.SetDirty(core);
            AssetDatabase.SaveAssets();

            var root = new GameObject("Mana Orb");
            try
            {
                root.AddComponent<SphereCollider>().isTrigger = true;
                var crystal = root.AddComponent<ManaCrystal>();
                var crystalData = new SerializedObject(crystal);
                crystalData.FindProperty("_respawnTime").floatValue = 5f;
                crystalData.ApplyModifiedPropertiesWithoutUndo();
                root.AddComponent<ResettableObject>();
                var orb = root.AddComponent<ManaOrb>();
                var serialized = new SerializedObject(orb);
                serialized.FindProperty("_sphereMesh").objectReferenceValue = BuiltinSphere();
                serialized.FindProperty("_coreMaterial").objectReferenceValue = core;
                serialized.FindProperty("_glowMaterial").objectReferenceValue = glow;
                serialized.FindProperty("_shellMaterial").objectReferenceValue = shell;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("ManaOrbBuilder: префаб сохранён в " + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Mesh BuiltinSphere()
        {
            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        private static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
