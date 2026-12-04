using System.Linq;
using Game.Animations;
using Game.Combat;
using Game.Enemies;
using Game.Interactables;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    public static class EnemyModelBuilder
    {
        private const string SnakeFbx = "Assets/Main/Models/Snake/Snake.fbx";
        private const string ChestFbx = "Assets/Main/Models/Chest/Chest.fbx";
        private const string LavaWormPrefab = "Assets/Main/Prefabs/Enemies/Lava Worm.prefab";
        private const string ModelName = "Snake Model";
        private const float ModelYaw = 90f;
        private const string ChestPrefab = "Assets/Main/Prefabs/Interactables/MimicChest.prefab";

        [MenuItem("Tools/Enemies/Apply Snake Model And Build Mimic")]
        private static void BuildAll()
        {
            BuildLavaWorm();
            BuildChest();
            AssetDatabase.SaveAssets();
            Debug.Log("EnemyModelBuilder: готово — модель змеи на Lava Worm.prefab и MimicChest.prefab.");
        }

        private static void BuildLavaWorm()
        {
            AnimatorController controller = PrepareModel(SnakeFbx, out string idle, out string attack);
            if (!controller) return;

            GameObject root = PrefabUtility.LoadPrefabContents(LavaWormPrefab);
            try
            {
                Transform old = root.transform.Find(ModelName);
                if (old) Object.DestroyImmediate(old.gameObject);
                Transform visual = root.transform.Find("Visual");
                if (visual) visual.gameObject.SetActive(false);

                GameObject model = AddModel(root, SnakeFbx, controller);
                model.name = ModelName;
                Bounds bounds = ModelBounds(model, root.transform);
                if (root.TryGetComponent(out CharacterController body))
                {
                    body.height = Mathf.Max(bounds.size.y, body.radius * 2f);
                    body.center = new Vector3(0f, bounds.min.y + body.height * 0.5f, 0f);
                }

                if (!root.TryGetComponent(out ModelAnimator animator)) animator = root.AddComponent<ModelAnimator>();
                SetStrings(animator, idle, attack);
                var worm = root.GetComponent<LavaWorm>();
                Transform mouth = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "UpperJaw");
                if (worm)
                {
                    if (mouth) SetObject(worm, "_mouth", mouth);
                    SetObject(worm, "_animator", animator);
                }

                if (root.TryGetComponent(out EnemyVision vision)) SetFloat(vision, "_eyeHeight", Mathf.Max(0.3f, bounds.max.y * 0.8f));
                PrefabUtility.SaveAsPrefabAsset(root, LavaWormPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void BuildChest()
        {
            AnimatorController controller = PrepareModel(ChestFbx, out string idle, out string attack);
            if (!controller) return;

            var root = new GameObject("Mimic Chest");
            GameObject model = AddModel(root, ChestFbx, controller);
            Bounds bounds = ModelBounds(model, root.transform);

            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;

            var health = root.AddComponent<HealthComponent>();
            SetFloat(health, "maxHealth", 1f);
            SetEnum(health, "_team", (int)Team.Neutral);

            var animator = root.AddComponent<ModelAnimator>();
            SetStrings(animator, idle, attack);
            var mimic = root.AddComponent<MimicChest>();
            SetObject(mimic, "_animator", animator);
            root.AddComponent<DamageFlash>();

            Save(root, ChestPrefab);
        }

        private static AnimatorController PrepareModel(string fbx, out string idle, out string attack)
        {
            idle = attack = null;
            if (AssetImporter.GetAtPath(fbx) is not ModelImporter importer)
            {
                Debug.LogError($"EnemyModelBuilder: нет модели {fbx}.");
                return null;
            }

            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
                clip.loopTime = clip.name.Contains("Idle");
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            ConvertMaterials(fbx);

            AnimationClip[] animations = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            string path = System.IO.Path.ChangeExtension(fbx, ".controller");
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            foreach (AnimationClip clip in animations)
            {
                string name = StateName(clip.name);
                AnimatorState state = machine.AddState(name);
                state.motion = clip;
                if (name.Contains("Idle"))
                {
                    machine.defaultState = state;
                    idle = name;
                }
                else if (name.Contains("Attack")) attack = name;
            }

            if (idle == null && animations.Length > 0) idle = StateName(animations[0].name);
            return controller;
        }

        private static string StateName(string clip)
        {
            int bar = clip.LastIndexOf('|');
            return bar >= 0 ? clip[(bar + 1)..] : clip;
        }

        private static void ConvertMaterials(string fbx)
        {
            Shader toon = Shader.Find("Game/Toon");
            if (!toon) return;
            string folder = System.IO.Path.GetDirectoryName(fbx)!.Replace('\\', '/');
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!material || material.shader == toon) continue;
                GameToonConverter.Convert(material, toon);
                material.SetFloat("_OutlineSize", 4f);
                material.SetFloat("_AmbientStrength", 0.4f);
                EditorUtility.SetDirty(material);
            }
        }

        private static GameObject AddModel(GameObject root, string fbx, AnimatorController controller)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
            Animator animator = model.GetComponentInChildren<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return model;
        }

        private static Bounds ModelBounds(GameObject model, Transform root)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(Vector3.up * 0.5f, Vector3.one);
            Bounds world = renderers[0].bounds;
            foreach (Renderer r in renderers) world.Encapsulate(r.bounds);
            return new Bounds(root.InverseTransformPoint(world.center), world.size);
        }

        private static void SetStrings(ModelAnimator animator, string idle, string attack)
        {
            var so = new SerializedObject(animator);
            so.FindProperty("_idle").stringValue = idle ?? "";
            so.FindProperty("_action").stringValue = attack ?? "";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string name, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string name, int value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            if (p == null) return;
            p.enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObject(Object target, string name, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Save(GameObject root, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
