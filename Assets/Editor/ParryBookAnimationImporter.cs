using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

internal sealed class ParryBookAnimationImporter : AssetPostprocessor
{
    private const string ModelPath = "Assets/Main/Models/ParryBook.fbx";
    private const string PlayerBookPath = "Assets/Main/Models/Book.fbx";
    private const string ArmaturePath = "BookArmature";
    private const string ReferencePagePath = ArmaturePath + "/LastPage";

    private static readonly string[] MotionProperties =
    {
        "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
        "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w"
    };

    public override uint GetVersion() => 3;

    private void OnPreprocessAsset()
    {
        if (assetPath == ModelPath) context.DependsOnArtifact(PlayerBookPath);
    }

    private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (assetPath != ModelPath) return;
        if (clip.name != "BookParry" && clip.name != "BookArmature|BookParry") return;

        GameObject playerBook = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerBookPath);
        Transform targetArmature = playerBook ? playerBook.transform.Find(ArmaturePath) : null;
        Transform targetPage = playerBook ? playerBook.transform.Find(ReferencePagePath) : null;
        if (!targetArmature || !targetPage || !root.transform.Find(ReferencePagePath))
        {
            context.LogImportError($"Cannot retarget {clip.name}: the book armature or reference page is missing.");
            return;
        }

        GameObject sample = Object.Instantiate(root);
        try
        {
            RetargetSweep(sample, targetArmature, targetPage, clip);
        }
        finally
        {
            Object.DestroyImmediate(sample);
        }
    }

    private static void RetargetSweep(GameObject sample, Transform targetArmature, Transform targetPage,
        AnimationClip clip)
    {
        Transform sourcePage = sample.transform.Find(ReferencePagePath);
        clip.SampleAnimation(sample, 0f);
        Vector3 sourceStartPosition = sourcePage.localPosition;
        Quaternion sourceStartRotation = sourcePage.localRotation;
        Quaternion axes = targetPage.localRotation * Quaternion.Inverse(sourceStartRotation);
        Quaternion inverseAxes = Quaternion.Inverse(axes);
        Vector3 pivot = Vector3.Scale(targetArmature.localScale, targetPage.localPosition);

        var motion = new AnimationCurve[MotionProperties.Length];
        for (int i = 0; i < motion.Length; i++) motion[i] = new AnimationCurve();

        int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate));
        for (int frame = 0; frame <= frames; frame++)
        {
            float time = clip.length * frame / frames;
            clip.SampleAnimation(sample, time);
            Vector3 travel = Vector3.Scale(targetArmature.localScale,
                axes * (sourcePage.localPosition - sourceStartPosition));
            Quaternion turn = axes * sourcePage.localRotation * Quaternion.Inverse(sourceStartRotation) * inverseAxes;
            Vector3 position = targetArmature.localPosition +
                targetArmature.localRotation * (travel + pivot - turn * pivot);
            Quaternion rotation = targetArmature.localRotation * turn;

            motion[0].AddKey(time, position.x);
            motion[1].AddKey(time, position.y);
            motion[2].AddKey(time, position.z);
            motion[3].AddKey(time, rotation.x);
            motion[4].AddKey(time, rotation.y);
            motion[5].AddKey(time, rotation.z);
            motion[6].AddKey(time, rotation.w);
        }

        // Animate the shared parent so the cover and every page keep their spacing and scale.
        var bindings = new List<EditorCurveBinding>();
        var curves = new List<AnimationCurve>();
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.type != typeof(Transform)) continue;
            bindings.Add(binding);
            curves.Add(null);
        }

        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
        bindings.Clear();
        for (int i = 0; i < MotionProperties.Length; i++)
            bindings.Add(EditorCurveBinding.FloatCurve(ArmaturePath, typeof(Transform), MotionProperties[i]));

        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), motion);
        clip.EnsureQuaternionContinuity();
    }
}
