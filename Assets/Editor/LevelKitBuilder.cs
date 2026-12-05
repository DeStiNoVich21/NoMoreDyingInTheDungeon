using System.Collections.Generic;
using Game.Gameplay.Rollback;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class LevelKitBuilder
    {
        private const string KitPath = "Assets/Main/Prefabs/Level Kit.prefab";
        private static readonly string[] Parts = { "Rollback Systems", "Player", "KillZone", "Global Volume", "Directional Light" };

        [MenuItem("Tools/Level/Create Level Kit Prefab From Open Scene")]
        private static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            var found = new List<(Transform Item, Transform Parent, int Index)>();
            foreach (string name in Parts)
            {
                Transform item = FindRoot(scene, name);
                if (item) found.Add((item, item.parent, item.GetSiblingIndex()));
                else Debug.LogWarning($"LevelKitBuilder: на сцене нет объекта '{name}', пропущен.");
            }

            if (found.Count == 0) return;

            bool wasDirty = scene.isDirty;
            var root = new GameObject("Level Kit");
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                foreach ((Transform item, _, _) in found) item.SetParent(root.transform, true);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(KitPath)!);
                PrefabUtility.SaveAsPrefabAsset(root, KitPath);
            }
            finally
            {
                foreach ((Transform item, Transform parent, int index) in found)
                {
                    item.SetParent(parent, true);
                    item.SetSiblingIndex(index);
                }

                Object.DestroyImmediate(root);
                if (!wasDirty) EditorSceneManager.MarkSceneDirty(scene);
            }

            AddSectionTemplate();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
            Debug.Log($"LevelKitBuilder: готово — {KitPath}. Сцену сохранять не нужно, объекты возвращены на место.");
        }

        private static void AddSectionTemplate()
        {
            GameObject kit = PrefabUtility.LoadPrefabContents(KitPath);
            try
            {
                Transform player = kit.transform.Find("Player");
                Vector3 spawn = player ? player.position : Vector3.zero;
                Quaternion facing = player ? Quaternion.Euler(0f, player.eulerAngles.y, 0f) : Quaternion.identity;

                var sections = new GameObject("Sections").transform;
                sections.SetParent(kit.transform, false);
                var section = new GameObject("Section_00");
                section.transform.SetParent(sections, false);
                var point = new GameObject("SpawnPoint").transform;
                point.SetParent(section.transform, false);
                point.SetPositionAndRotation(spawn, facing);

                var levelSection = section.AddComponent<SectionCheckpoint>();
                SetReference(levelSection, "_spawnPoint", point);
                section.AddComponent<Game.Level.TriggerBand>().Configure("CHECKPOINT", SectionCheckpoint.BandColor);

                var service = kit.GetComponentInChildren<RollbackService>(true);
                if (service) SetReference(service, "_sectionsRoot", sections);

                PrefabUtility.SaveAsPrefabAsset(kit, KitPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(kit);
            }
        }

        private static Transform FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == name) return go.transform;
            return null;
        }

        private static void SetReference(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
