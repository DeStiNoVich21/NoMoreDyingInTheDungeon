using UnityEditor;
using UnityEngine;

public sealed class NegativeBlendDrawer : MaterialPropertyDrawer
{
    public override void OnGUI(Rect position, MaterialProperty prop, GUIContent label, MaterialEditor editor)
    {
        EditorGUI.BeginChangeCheck();
        EditorGUI.showMixedValue = prop.hasMixedValue;
        bool negative = EditorGUI.Toggle(position, label, prop.floatValue > 0.5f);
        EditorGUI.showMixedValue = false;
        if (!EditorGUI.EndChangeCheck()) return;

        prop.floatValue = negative ? 1f : 0f;
        foreach (Object target in prop.targets)
            if (target is Material material)
            {
                material.SetFloat("_SrcBlend", negative ? 4f : 5f);
                material.SetFloat("_DstBlend", negative ? 6f : 10f);
            }
    }
}
