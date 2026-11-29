using Game.Gameplay.Rollback;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    internal static class RollbackSampleSetup
    {
        private const string SourcePath = "Assets/Scenes/SampleScene.unity";
        private const string TargetPath = "Assets/Scenes/RollbackSample.unity";

        [MenuItem("Tools/Game/Create Rollback Sample")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetPath))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(TargetPath);
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene source = EditorSceneManager.OpenScene(SourcePath);
            if (!EditorSceneManager.SaveScene(source, TargetPath, true))
                throw new System.InvalidOperationException("Could not create the rollback sample scene.");

            Scene scene = EditorSceneManager.OpenScene(TargetPath);
            Movement player = Object.FindFirstObjectByType<Movement>();
            if (!player)
                throw new System.InvalidOperationException("SampleScene must contain a player.");

            var systems = new GameObject("Rollback Systems");
            var sections = new GameObject("Sections");
            var service = systems.AddComponent<RollbackService>();
            var health = player.GetComponent<HealthComponent>();
            if (!health) health = player.gameObject.AddComponent<HealthComponent>();
            health.maxHealth = 3f;
            if (!player.TryGetComponent<SavingThrow>(out _)) player.gameObject.AddComponent<SavingThrow>();

            SetReference(service, "_player", player);
            SetReference(service, "_sectionsRoot", sections.transform);
            SetReference(service, "_fader", CreateFade(systems.transform));

            for (int index = 0; index < 3; index++)
                CreateSection(sections.transform, index);

            var zone = new GameObject("KillZone");
            zone.transform.position = new Vector3(0f, -7f, 15f);
            var killZone = zone.AddComponent<KillZone>();
            ConfigureTrigger(zone, new Vector3(300f, 4f, 300f));
            SetReference(killZone, "_service", service);

            var transient = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            transient.name = "Transient Projectile";
            transient.transform.SetPositionAndRotation(new Vector3(1f, 1.7f, 3f), Quaternion.identity);
            transient.transform.localScale = Vector3.one * 0.25f;
            transient.AddComponent<Rigidbody>().useGravity = false;
            SetReference(transient.AddComponent<TransientObject>(), "_service", service);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.InvalidOperationException("Could not save the rollback sample scene.");
        }

        private static void CreateSection(Transform parent, int index)
        {
            float z = index * 12f;
            var section = new GameObject($"Section_{index:00}");
            section.transform.SetParent(parent);
            section.transform.position = new Vector3(0f, 1f, z);
            var component = section.AddComponent<LevelSection>();
            ConfigureTrigger(section, new Vector3(7f, 3f, 3f));

            var spawn = new GameObject("SpawnPoint");
            spawn.transform.SetParent(section.transform);
            spawn.transform.position = new Vector3(0f, 1.3f, z);
            SetReference(component, "_spawnPoint", spawn.transform);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Section Platform";
            floor.transform.SetParent(section.transform);
            floor.transform.position = new Vector3(0f, -0.25f, z);
            floor.transform.localScale = new Vector3(8f, 0.5f, 12f);

            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "Resettable Target";
            target.transform.SetParent(section.transform);
            target.transform.position = new Vector3(-2f, 0.6f, z + 2f);
            target.AddComponent<ResettableObject>();
            var health = target.AddComponent<HealthComponent>();
            UnityEventTools.AddBoolPersistentListener(health.isDie, target.SetActive, false);
        }

        private static ScreenFader CreateFade(Transform parent)
        {
            var overlay = new GameObject("Rollback Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            overlay.transform.SetParent(parent, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var group = overlay.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var image = new GameObject("Black", typeof(RectTransform), typeof(Image));
            image.transform.SetParent(overlay.transform, false);
            var rect = (RectTransform)image.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image.GetComponent<Image>().color = Color.black;
            image.GetComponent<Image>().raycastTarget = false;
            return overlay.AddComponent<ScreenFader>();
        }

        private static void ConfigureTrigger(GameObject gameObject, Vector3 size)
        {
            BoxCollider collider = gameObject.GetComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = size;
            Rigidbody body = gameObject.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
