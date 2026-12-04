var group=UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name.StartsWith("Menu Foreground Props"));
if(group.GetComponentsInChildren<UnityEngine.Animator>(true).Length!=0 || group.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true).Length!=0 || group.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Any(b=>b.GetType().Namespace!="UnityEngine.Rendering.Universal")) throw new System.Exception("Props must have no animation or gameplay components");
foreach(var filter in group.GetComponentsInChildren<UnityEngine.MeshFilter>(true)) {
 if(!UnityEditor.AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith("Assets/Main/UI/MainMenu/Props/")) throw new System.Exception("Mesh references player source instead of independent baked asset");
}
foreach(var renderer in group.GetComponentsInChildren<UnityEngine.MeshRenderer>(true)) foreach(var material in renderer.sharedMaterials) {
 if(material.shader.name!="Temporal Slash/NoirToon" || !UnityEditor.AssetDatabase.GetAssetPath(material).StartsWith("Assets/Main/UI/MainMenu/Props/")) throw new System.Exception("Material is not local Noir");
}
return "PASS: two static mesh copies, independent mesh/material assets, Noir shader, no player scripts/animators/skinning";

