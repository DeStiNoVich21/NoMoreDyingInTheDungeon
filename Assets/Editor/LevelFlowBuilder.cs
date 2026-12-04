using Game.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.EditorTools
{
    public static class LevelFlowBuilder
    {
        private const string Folder = "Assets/Main/Prefabs/Level";
        private const string CountdownPath = Folder + "/Countdown.prefab";
        private const string FinishPath = Folder + "/Level Finish.prefab";
        private const string PanelPath = "Assets/Main/UI/HudPanelSettings.asset";
        private const string CountdownUxml = "Assets/Main/UI/Level/Countdown.uxml";
        private const string FinishUxml = "Assets/Main/UI/Level/FinishMenu.uxml";
        private const string VaneModel = "Assets/Main/Models/Fluger/Vane.fbx";
        private const string VanePath = Folder + "/Weathervane.prefab";
        private const string PauseUxml = "Assets/Main/UI/Level/PauseMenu.uxml";
        private const string PausePath = Folder + "/Pause Menu.prefab";

        [MenuItem("Tools/Level/Create Pause Menu Prefab")]
        private static void BuildPauseMenu()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PauseUxml);
            if (!panel || !tree)
            {
                Debug.LogError($"LevelFlowBuilder: не найдены {PanelPath} или {PauseUxml}.");
                return;
            }

            System.IO.Directory.CreateDirectory(Folder);
            var root = new GameObject("Pause Menu");
            try
            {
                SetupDocument(root.AddComponent<UIDocument>(), panel, tree, 40f);
                root.AddComponent<PauseMenu>();
                PrefabUtility.SaveAsPrefabAsset(root, PausePath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(PausePath));
            Debug.Log($"LevelFlowBuilder: создан {PausePath}. Перетащи его в сцену уровня.");
        }

        [MenuItem("Tools/Level/Create Weathervane Prefab")]
        private static void BuildWeathervane()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(VaneModel);
            if (!model)
            {
                Debug.LogError($"LevelFlowBuilder: не найдена модель {VaneModel}.");
                return;
            }

            System.IO.Directory.CreateDirectory(Folder);
            var root = new GameObject("Weathervane");
            try
            {
                var rotor = (GameObject)PrefabUtility.InstantiatePrefab(model);
                rotor.transform.SetParent(root.transform, false);
                var vane = root.AddComponent<Weathervane>();
                var serialized = new SerializedObject(vane);
                serialized.FindProperty("_rotor").objectReferenceValue = rotor.transform;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, VanePath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(VanePath));
            Debug.Log($"LevelFlowBuilder: создан {VanePath}. Положи его внутрь нужной Section_XX.");
        }

        [MenuItem("Tools/Level/Create Countdown And Finish Prefabs")]
        private static void Build()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            var countdownTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(CountdownUxml);
            var finishTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(FinishUxml);
            if (!panel || !countdownTree || !finishTree)
            {
                Debug.LogError($"LevelFlowBuilder: не найдены {PanelPath}, {CountdownUxml} или {FinishUxml}.");
                return;
            }

            System.IO.Directory.CreateDirectory(Folder);

            var countdown = new GameObject("Countdown");
            try
            {
                SetupDocument(countdown.AddComponent<UIDocument>(), panel, countdownTree, 20f);
                countdown.AddComponent<LevelCountdown>();
                PrefabUtility.SaveAsPrefabAsset(countdown, CountdownPath);
            }
            finally
            {
                Object.DestroyImmediate(countdown);
            }

            var finish = new GameObject("Level Finish");
            try
            {
                var box = finish.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(6f, 4f, 2f);
                box.center = new Vector3(0f, 2f, 0f);
                var body = finish.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var trigger = finish.AddComponent<LevelFinish>();

                var menuObject = new GameObject("Finish Menu");
                menuObject.transform.SetParent(finish.transform, false);
                SetupDocument(menuObject.AddComponent<UIDocument>(), panel, finishTree, 30f);
                var menu = menuObject.AddComponent<LevelFinishMenu>();

                var serialized = new SerializedObject(trigger);
                serialized.FindProperty("_menu").objectReferenceValue = menu;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(finish, FinishPath);
            }
            finally
            {
                Object.DestroyImmediate(finish);
            }

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(FinishPath));
            Debug.Log($"LevelFlowBuilder: созданы {CountdownPath} и {FinishPath}.");
        }

        private static void SetupDocument(UIDocument document, PanelSettings panel, VisualTreeAsset tree, float order)
        {
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            document.sortingOrder = order;
        }
    }
}
