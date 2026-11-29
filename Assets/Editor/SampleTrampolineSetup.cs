using Game.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    internal static class SampleTrampolineSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ObjectName = "Trampoline";

        [MenuItem("Tools/Game/Add Trampoline to Sample Scene")]
        private static void AddFromMenu()
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                Debug.LogWarning("Открой SampleScene и повтори команду.");
                return;
            }

            AddToScene(SceneManager.GetActiveScene());
        }

        // Batch mode can save the same setup without changing the interactive editor selection.
        public static void SaveSampleScene()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            AddToScene(scene);
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new System.InvalidOperationException("Failed to save SampleScene.");
        }

        private static void AddToScene(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == ObjectName && root.TryGetComponent<Trampoline>(out _))
                {
                    Selection.activeGameObject = root;
                    return;
                }
            }

            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(pad, "Add trampoline");
            pad.name = ObjectName;
            pad.transform.position = new Vector3(0.35f, 0.35f, 4f);
            pad.transform.localScale = new Vector3(2.5f, 0.7f, 2.5f);
            pad.layer = LayerMask.NameToLayer("Ground");
            pad.AddComponent<Trampoline>();

            Rigidbody body = pad.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var trigger = new GameObject("Bounce Trigger");
            trigger.transform.SetParent(pad.transform, false);
            // Local dimensions account for the pad's 0.7-unit height.
            BoxCollider volume = trigger.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.center = new Vector3(0f, 0.625f, 0f);
            volume.size = new Vector3(1f, 0.25f, 1f);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = pad;
        }
    }
}
