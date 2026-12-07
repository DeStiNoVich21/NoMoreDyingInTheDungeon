using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class MagicCirclePresets
{
    private const string MaterialPath = "Assets/Main/Materials/MagicCircleGlow.mat";
    private const string PrefabFolder = "Assets/Main/Prefabs/MagicCircles";

    [MenuItem("Tools/Magic Circles/Create Presets")]
    private static void CreatePresets()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Debug.LogError($"Magic circle material not found at {MaterialPath}");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Main/Prefabs", "MagicCircles");

        Save("MagicCircle_Ground", new Vector3(90f, 0f, 0f), 1f, 2f, false, material, GroundFigures());
        Save("MagicCircle_Cast", Vector3.zero, 0.5f, 4f, true, material, CastFigures());

        AssetDatabase.SaveAssets();
    }

    private static BaseCircleFigure[] GroundFigures()
    {
        Color main = new Color(0.4f, 0.8f, 1f, 1f);
        Color soft = new Color(0.4f, 0.8f, 1f, 0.35f);

        var root = new RootMesh
        {
            Tweens = new BaseTween[]
            {
                new ScaleToTween { from = new Vector3(0.6f, 0.6f, 1f), target = Vector3.one, duration = 0.4f, curve = EaseOut() },
                new RotateToTween { from = Vector3.zero, target = new Vector3(0f, 0f, 90f), duration = 2f, curve = EaseOut() }
            }
        };

        var outerRing = Hidden(new RingFigure { innerRadius = 1.9f, outerRadius = 2f, segments = 96 }, main, RevealMode.Up, 2f);
        outerRing.Tweens = new BaseTween[] { Reveal(0f, 0.5f) };

        var runeBand = Hidden(new RingFigure { innerRadius = 1.55f, outerRadius = 1.85f, segments = 96 }, soft, RevealMode.Up, 1.85f);
        runeBand.Tweens = new BaseTween[] { Reveal(0.1f, 0.5f) };

        var innerRing = Hidden(new RingFigure { innerRadius = 1.45f, outerRadius = 1.52f, segments = 96 }, main, RevealMode.Down, 1.52f);
        innerRing.Tweens = new BaseTween[] { Reveal(0.2f, 0.5f) };

        var hexagram = Hidden(new StarFigure { outerRadius = 1.45f, innerRadius = 0.84f, points = 6, rotation = 90f }, soft, RevealMode.RadialOut, 1.45f);
        hexagram.Tweens = new BaseTween[]
        {
            Reveal(0.35f, 0.5f),
            new RotateToTween { from = Vector3.zero, target = new Vector3(0f, 0f, -120f), duration = 2f, curve = EaseOut() }
        };

        var centerRing = Hidden(new RingFigure { innerRadius = 0.45f, outerRadius = 0.5f, segments = 48 }, main, RevealMode.Up, 0.5f);
        centerRing.Tweens = new BaseTween[] { Reveal(0.45f, 0.4f) };

        var center = Hidden(new CircleFigure { radius = 0.3f, segments = 48 }, main, RevealMode.RadialOut, 0.3f);
        center.Tweens = new BaseTween[] { Reveal(0.5f, 0.4f) };

        var children = new BaseCircleFigure[12];
        children[0] = outerRing;
        children[1] = runeBand;
        children[2] = innerRing;
        children[3] = hexagram;
        children[4] = centerRing;
        children[5] = center;

        for (int i = 0; i < 6; i++)
        {
            float angle = (i * 60f + 30f) * Mathf.Deg2Rad;
            var dot = new CircleFigure { radius = 0.07f, segments = 16 };
            dot.runtime.color = main;
            dot.runtime.emissionIntensity = 2f;
            dot.transform.position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 1.7f;
            dot.transform.scale = Vector3.zero;
            dot.Tweens = new BaseTween[]
            {
                new ScaleToTween { from = Vector3.zero, target = Vector3.one, duration = 0.25f, delay = 0.45f + i * 0.05f, curve = EaseOut() }
            };
            children[6 + i] = dot;
        }

        root.childs = children;
        return new BaseCircleFigure[] { root };
    }

    private static BaseCircleFigure[] CastFigures()
    {
        Color main = new Color(1f, 0.55f, 0.2f, 1f);
        Color soft = new Color(1f, 0.55f, 0.2f, 0.45f);

        var root = new RootMesh
        {
            Tweens = new BaseTween[]
            {
                new RotateToTween { from = Vector3.zero, target = new Vector3(0f, 0f, 360f), duration = 4f }
            }
        };

        var outerRing = Visible(new RingFigure { innerRadius = 0.95f, outerRadius = 1f, segments = 96 }, main);
        outerRing.Tweens = new BaseTween[]
        {
            new EmissionIntensityTween { from = 1.5f, target = 3f, duration = 4f, curve = Pulse() }
        };

        var pentagram = Visible(new StarFigure { outerRadius = 0.75f, innerRadius = 0.29f, points = 5, rotation = 90f }, soft);

        var innerRing = Visible(new RingFigure { innerRadius = 0.3f, outerRadius = 0.33f, segments = 48 }, main);

        var center = Visible(new CircleFigure { radius = 0.12f, segments = 32 }, main);
        center.runtime.emissionIntensity = 2.5f;

        var children = new BaseCircleFigure[8];
        children[0] = outerRing;
        children[1] = pentagram;
        children[2] = innerRing;
        children[3] = center;

        for (int i = 0; i < 4; i++)
        {
            var arc = Visible(new RingArcFigure { innerRadius = 0.8f, outerRadius = 0.86f, startAngle = i * 90f, endAngle = i * 90f + 70f, segments = 24 }, main);
            arc.Tweens = new BaseTween[]
            {
                new RotateToTween { from = Vector3.zero, target = new Vector3(0f, 0f, -720f), duration = 4f }
            };
            children[4 + i] = arc;
        }

        root.childs = children;
        return new BaseCircleFigure[] { root };
    }

    private static T Hidden<T>(T figure, Color color, RevealMode mode, float maxRadius) where T : BaseCircleFigure
    {
        figure.runtime.color = color;
        figure.runtime.emissionIntensity = 2f;
        figure.runtime.revealProgress = 0f;
        figure.runtime.revealMode = mode;
        figure.runtime.revealMaxRadius = maxRadius;
        figure.runtime.edgeColor = color;
        return figure;
    }

    private static T Visible<T>(T figure, Color color) where T : BaseCircleFigure
    {
        figure.runtime.color = color;
        figure.runtime.emissionIntensity = 1.5f;
        figure.runtime.revealProgress = 1.1f;
        figure.runtime.edgeColor = color;
        return figure;
    }

    private static RevealProgressTween Reveal(float delay, float duration)
    {
        return new RevealProgressTween { from = 0f, target = 1.1f, delay = delay, duration = duration, curve = EaseOut() };
    }

    private static AnimationCurve EaseOut()
    {
        return new AnimationCurve(new Keyframe(0f, 0f, 0f, 2f), new Keyframe(1f, 1f, 0f, 0f));
    }

    private static AnimationCurve Pulse()
    {
        return new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
    }

    private static void Save(string name, Vector3 circleRotation, float scale, float duration, bool loop, Material material, BaseCircleFigure[] figures)
    {
        var root = new GameObject(name);
        var holder = new GameObject("Circle");
        holder.SetActive(false);
        holder.transform.SetParent(root.transform, false);
        holder.transform.localEulerAngles = circleRotation;
        holder.transform.localScale = Vector3.one * scale;

        var filter = holder.AddComponent<MeshFilter>();
        var meshRenderer = holder.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        var circle = holder.AddComponent<MagicCircle>();
        var serialized = new SerializedObject(circle);
        serialized.FindProperty("_meshFilter").objectReferenceValue = filter;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        circle._figures = figures;
        circle.duration = duration;
        circle.loop = loop;

        holder.SetActive(true);
        filter.sharedMesh = null;

        PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
        Object.DestroyImmediate(root);
    }
}
