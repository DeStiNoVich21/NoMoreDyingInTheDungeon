var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var menu=UnityEngine.Object.FindAnyObjectByType<Game.UI.MainMenuController>();
var so=new UnityEditor.SerializedObject(menu);
foreach(var field in new[]{"_document","_configuration","_menuCamera","_flightTarget","_windSource"}) if(so.FindProperty(field).objectReferenceValue==null) throw new System.Exception("Missing reference: "+field);
var config=UnityEditor.AssetDatabase.LoadAssetAtPath<Game.UI.MainMenuConfig>("Assets/Main/UI/MainMenu/MainMenuConfiguration.asset");
var shader=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Shader>("Assets/Main/UI/MainMenu/Noir/NoirToon.shadergraph");
int missing=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<UnityEngine.Transform>(true)).Sum(t=>UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
if(missing!=0 || UnityEditor.ShaderUtil.ShaderHasError(shader)) throw new System.Exception("Missing script or shader error");
return new {scene=scene.path,playing=UnityEditor.EditorApplication.isPlaying,missingScripts=missing,shader=shader.name,duration=config.FlightDuration,fadeStart=config.FadeStart,destination=config.DestinationScene,buildFirst=UnityEditor.EditorBuildSettings.scenes[0].path};
