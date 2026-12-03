using System;
using Game.Enemies;
using UnityEditor;
using UnityEngine;

public static class EnemyPlaceholderMenu
{
    private const string MaterialFolder = "Assets/Main/Materials/Enemies";

    [MenuItem("Tools/Enemies/Skeleton Archer")]
    private static void SkeletonArcher() => Create<SkeletonArcher>("Skeleton Archer", 3f, false, 2f, 0.4f, root =>
    {
        Visual(root, PrimitiveType.Capsule, new Vector3(0f, 1f, 0f), new Vector3(0.8f, 1f, 0.8f), Vector3.zero, "Skeleton", new Color(0.86f, 0.83f, 0.72f));
        Visual(root, PrimitiveType.Cube, new Vector3(0.35f, 1.3f, 0.35f), new Vector3(0.08f, 0.9f, 0.08f), new Vector3(0f, 0f, 20f), "Bow", new Color(0.45f, 0.3f, 0.15f));
    });

    [MenuItem("Tools/Enemies/Shroom")]
    private static void Shroom() => Create<Shroom>("Shroom", 5f, false, 1.4f, 0.5f, root =>
    {
        Visual(root, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.45f, 0.45f), Vector3.zero, "ShroomStem", new Color(0.92f, 0.88f, 0.78f));
        Visual(root, PrimitiveType.Sphere, new Vector3(0f, 1.05f, 0f), new Vector3(1.3f, 0.7f, 1.3f), Vector3.zero, "ShroomCap", new Color(0.75f, 0.2f, 0.25f));
    });

    [MenuItem("Tools/Enemies/Beholder")]
    private static void Beholder() => Create<Beholder>("Beholder", 8f, true, 1.6f, 0.8f, root =>
    {
        Visual(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 1.6f, Vector3.zero, "Beholder", new Color(0.5f, 0.25f, 0.6f));
        Transform eye = Visual(root, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.7f), Vector3.one * 0.5f, Vector3.zero, "BeholderEye", new Color(1f, 0.95f, 0.75f));
        Assign(root.GetComponent<EnemyVision>(), "_eye", eye);
        Assign(root.GetComponent<Beholder>(), "_eye", eye);
    });

    [MenuItem("Tools/Enemies/Crystalite")]
    private static void Crystalite() => Create<Crystalite>("Crystalite", 2f, true, 0.9f, 0.4f, root =>
    {
        Visual(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.6f, new Vector3(45f, 0f, 45f), "Crystalite", new Color(0.35f, 0.9f, 1f));
    });

    [MenuItem("Tools/Enemies/Lava Worm")]
    private static void LavaWorm() => Create<LavaWorm>("Lava Worm", 4f, false, 1.6f, 0.45f, root =>
    {
        Visual(root, PrimitiveType.Capsule, new Vector3(0f, 0.8f, 0f), new Vector3(0.9f, 0.8f, 0.9f), Vector3.zero, "LavaWorm", new Color(0.85f, 0.3f, 0.1f));
        Visual(root, PrimitiveType.Sphere, new Vector3(0f, 1.25f, 0.35f), Vector3.one * 0.35f, Vector3.zero, "LavaWormMouth", new Color(1f, 0.75f, 0.2f));
    });

    private static void Create<T>(string name, float health, bool flying, float height, float radius, Action<GameObject> build)
        where T : Enemy
    {
        var root = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(root, "Create " + name);

        Transform parent = Selection.activeTransform;
        if (parent) root.transform.SetParent(parent, false);
        SceneView view = SceneView.lastActiveSceneView;
        root.transform.position = (view ? view.pivot : Vector3.zero) + (flying ? Vector3.up * 2.5f : Vector3.zero);

        var controller = root.AddComponent<CharacterController>();
        controller.height = height;
        controller.radius = radius;
        controller.center = flying ? Vector3.zero : Vector3.up * (height * 0.5f);

        var healthComponent = root.AddComponent<HealthComponent>();
        var healthObject = new SerializedObject(healthComponent);
        healthObject.FindProperty("maxHealth").floatValue = health;
        healthObject.FindProperty("_team").enumValueIndex = (int)Game.Combat.Team.Enemy;
        healthObject.ApplyModifiedPropertiesWithoutUndo();

        var motor = root.AddComponent<EnemyMotor>();
        var motorObject = new SerializedObject(motor);
        motorObject.FindProperty("_flying").boolValue = flying;
        motorObject.ApplyModifiedPropertiesWithoutUndo();

        var vision = root.AddComponent<EnemyVision>();
        var visionObject = new SerializedObject(vision);
        visionObject.FindProperty("_eyeHeight").floatValue = flying ? 0f : height * 0.85f;
        visionObject.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<T>();
        build(root);
        Selection.activeGameObject = root;
    }

    private static Transform Visual(GameObject root, PrimitiveType type, Vector3 position, Vector3 scale, Vector3 euler,
        string materialName, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = materialName;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(root.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.transform.localEulerAngles = euler;
        part.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(materialName, color);
        return part.transform;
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
