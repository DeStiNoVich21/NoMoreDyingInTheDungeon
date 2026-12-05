using Game.Level;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    public static class GoldenEggBuilder
    {
        private const string Folder = "Assets/Main/Models/EGG/";
        private const string PrefabPath = "Assets/Main/Prefabs/Golden Egg.prefab";
        private const float TargetHeight = 0.7f;
        private const float ColliderPadding = 1.2f;

        [MenuItem("Tools/Level/Create Golden Egg Prefab")]
        private static void Create()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Egg.fbx");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Egg.mat");
            var spirit = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "GoldenEggSpirit.png");
            if (!model)
            {
                Debug.LogError("GoldenEggBuilder: не найден " + Folder + "Egg.fbx");
                return;
            }

            var root = new GameObject("Golden Egg");
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.name = "Model";
                instance.transform.SetParent(root.transform, false);

                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (material)
                    foreach (Renderer renderer in renderers)
                    {
                        var materials = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                        for (int i = 0; i < materials.Length; i++) materials[i] = material;
                        renderer.sharedMaterials = materials;
                    }

                Bounds bounds = Measure(renderers, instance.transform.position);
                float scale = bounds.size.y > 0.0001f ? TargetHeight / bounds.size.y : 1f;
                instance.transform.localScale *= scale;
                bounds = Measure(renderers, instance.transform.position);
                instance.transform.localPosition -= bounds.center - root.transform.position;
                bounds = Measure(renderers, instance.transform.position);

                var collider = root.AddComponent<CapsuleCollider>();
                collider.direction = 1;
                collider.center = Vector3.zero;
                collider.radius = Mathf.Max(bounds.extents.x, bounds.extents.z) * ColliderPadding;
                collider.height = Mathf.Max(bounds.size.y * ColliderPadding, collider.radius * 2f);

                root.AddComponent<HealthComponent>();
                var egg = root.AddComponent<GoldenEgg>();
                var serialized = new SerializedObject(egg);
                serialized.FindProperty("_model").objectReferenceValue = instance.transform;
                serialized.FindProperty("_spirit").objectReferenceValue = spirit;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("GoldenEggBuilder: префаб сохранён в " + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Bounds Measure(Renderer[] renderers, Vector3 fallback)
        {
            bool found = false;
            Bounds bounds = new(fallback, Vector3.zero);
            foreach (Renderer renderer in renderers)
            {
                if (!renderer) continue;
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
            }

            return bounds;
        }
    }
}
