using System;
using Game.Enemies;
using UnityEditor;
using UnityEngine;

public static class EnemyPlaceholderMenu
{
    private const string MaterialFolder = "Assets/Main/Materials/Enemies";
    private const string PrefabFolder = "Assets/Main/Prefabs/Enemies";

    [MenuItem("Tools/Enemies/Skeleton Archer")]
    private static void SpawnSkeletonArcher() => Spawn(BuildSkeletonArcher);

    [MenuItem("Tools/Enemies/Shroom")]
    private static void SpawnShroom() => Spawn(BuildShroom);

    [MenuItem("Tools/Enemies/Beholder")]
    private static void SpawnBeholder() => Spawn(BuildBeholder);

    [MenuItem("Tools/Enemies/Crystalite")]
    private static void SpawnCrystalite() => Spawn(BuildCrystalite);

    [MenuItem("Tools/Enemies/Lava Worm")]
    private static void SpawnLavaWorm() => Spawn(BuildLavaWorm);

    [MenuItem("Tools/Enemies/Build Missing Prefabs")]
    public static void BuildMissingPrefabs()
    {
        GetPrefab(BuildSkeletonArcher);
        GetPrefab(BuildShroom);
        GetPrefab(BuildBeholder);
        GetPrefab(BuildCrystalite);
        GetPrefab(BuildLavaWorm);
    }

    private static GameObject BuildSkeletonArcher()
    {
        GameObject root = Create<SkeletonArcher>("Skeleton Archer", 3f, false, 2f, 0.4f, out Transform visual);
        Visual(visual, PrimitiveType.Capsule, new Vector3(0f, 1f, 0f), new Vector3(0.8f, 1f, 0.8f), Vector3.zero, "Skeleton", new Color(0.86f, 0.83f, 0.72f));
        Visual(visual, PrimitiveType.Cube, new Vector3(0.35f, 1.3f, 0.35f), new Vector3(0.08f, 0.9f, 0.08f), new Vector3(0f, 0f, 20f), "Bow", new Color(0.45f, 0.3f, 0.15f));
        Assign(root.GetComponent<SkeletonArcher>(), "_muzzle", Point(root, "Muzzle", new Vector3(0.35f, 1.4f, 0.6f)));
        return root;
    }

    private static GameObject BuildShroom()
    {
        GameObject root = Create<Shroom>("Shroom", 5f, false, 1.4f, 0.5f, out Transform visual);
        Visual(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.45f, 0.45f), Vector3.zero, "ShroomStem", new Color(0.92f, 0.88f, 0.78f));
        Visual(visual, PrimitiveType.Sphere, new Vector3(0f, 1.05f, 0f), new Vector3(1.3f, 0.7f, 1.3f), Vector3.zero, "ShroomCap", new Color(0.75f, 0.2f, 0.25f));
        return root;
    }

    private static GameObject BuildBeholder()
    {
        GameObject root = Create<Beholder>("Beholder", 8f, true, 1.6f, 0.8f, out Transform visual);
        Visual(visual, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 1.6f, Vector3.zero, "Beholder", new Color(0.5f, 0.25f, 0.6f));
        Visual(visual, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.7f), Vector3.one * 0.5f, Vector3.zero, "BeholderEye", new Color(1f, 0.95f, 0.75f));
        Transform eye = Point(root, "Eye", new Vector3(0f, 0.1f, 0.9f));
        Assign(root.GetComponent<EnemyVision>(), "_eye", eye);
        Assign(root.GetComponent<Beholder>(), "_eye", eye);
        return root;
    }

    private static GameObject BuildCrystalite()
    {
        GameObject root = Create<Crystalite>("Crystalite", 2f, true, 0.9f, 0.4f, out Transform visual);
        Visual(visual, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.6f, new Vector3(45f, 0f, 45f), "Crystalite", new Color(0.35f, 0.9f, 1f));
        return root;
    }

    private static GameObject BuildLavaWorm()
    {
        GameObject root = Create<LavaWorm>("Lava Worm", 4f, false, 1.6f, 0.45f, out Transform visual);
        Visual(visual, PrimitiveType.Capsule, new Vector3(0f, 0.8f, 0f), new Vector3(0.9f, 0.8f, 0.9f), Vector3.zero, "LavaWorm", new Color(0.85f, 0.3f, 0.1f));
        Visual(visual, PrimitiveType.Sphere, new Vector3(0f, 1.25f, 0.35f), Vector3.one * 0.35f, Vector3.zero, "LavaWormMouth", new Color(1f, 0.75f, 0.2f));
        Assign(root.GetComponent<LavaWorm>(), "_mouth", Point(root, "Mouth", new Vector3(0f, 1.25f, 0.6f)));
        return root;
    }

    private static void Spawn(Func<GameObject> build)
    {
        GameObject prefab = GetPrefab(build);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(instance, "Spawn " + prefab.name);

        Transform parent = Selection.activeTransform;
        if (parent) instance.transform.SetParent(parent, false);
        SceneView view = SceneView.lastActiveSceneView;
        bool flying = instance.GetComponent<EnemyMotor>().Flying;
        instance.transform.position = (view ? view.pivot : Vector3.zero) + (flying ? Vector3.up * 2.5f : Vector3.zero);
        Selection.activeGameObject = instance;
    }

    private static GameObject GetPrefab(Func<GameObject> build)
    {
        GameObject root = build();
        string path = $"{PrefabFolder}/{root.name}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing)
        {
            UnityEngine.Object.DestroyImmediate(root);
            return existing;
        }

        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Main/Prefabs", "Enemies");
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject Create<T>(string name, float health, bool flying, float height, float radius, out Transform visual)
        where T : Enemy
    {
        var root = new GameObject(name);

        var controller = root.AddComponent<CharacterController>();
        controller.height = height;
        controller.radius = radius;
        controller.center = flying ? Vector3.zero : Vector3.up * (height * 0.5f);

        var healthObject = new SerializedObject(root.AddComponent<HealthComponent>());
        healthObject.FindProperty("maxHealth").floatValue = health;
        healthObject.FindProperty("_team").enumValueIndex = (int)Game.Combat.Team.Enemy;
        healthObject.ApplyModifiedPropertiesWithoutUndo();

        var motorObject = new SerializedObject(root.AddComponent<EnemyMotor>());
        motorObject.FindProperty("_flying").boolValue = flying;
        motorObject.ApplyModifiedPropertiesWithoutUndo();

        var visionObject = new SerializedObject(root.AddComponent<EnemyVision>());
        visionObject.FindProperty("_eyeHeight").floatValue = flying ? 0f : height * 0.85f;
        visionObject.FindProperty("_viewAngle").floatValue = 360f;
        visionObject.FindProperty("_viewDistance").floatValue = 15f;
        visionObject.FindProperty("_trackDistance").floatValue = 20f;
        visionObject.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<T>();

        visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        return root;
    }

    private static Transform Point(GameObject root, string name, Vector3 position)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(root.transform, false);
        point.localPosition = position;
        return point;
    }

    private static void Visual(Transform visual, PrimitiveType type, Vector3 position, Vector3 scale, Vector3 euler,
        string materialName, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = materialName;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(visual, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.transform.localEulerAngles = euler;
        part.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(materialName, color);
    }

    private static Material GetMaterial(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Main/Materials", "Enemies");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        material = new Material(shader);
        material.SetColor("_BaseColor", color);
        material.color = color;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void Assign(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
