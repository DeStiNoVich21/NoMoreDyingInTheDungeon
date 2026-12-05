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
        private const string LeaderboardConfigPath = "Assets/Resources/" + LeaderboardConfig.ResourcePath + ".asset";

        private const string NicknameUxml = "Assets/Main/UI/Nickname/NicknamePrompt.uxml";
        private const string NicknamePath = "Assets/Resources/" + Game.UI.NicknamePrompt.ResourcePath + ".prefab";

        [MenuItem("Tools/Level/Leaderboard/Create Nickname Prompt Prefab")]
        private static void BuildNicknamePrompt()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(NicknameUxml);
            if (!panel || !tree)
            {
                Debug.LogError($"LevelFlowBuilder: не найдены {PanelPath} или {NicknameUxml}.");
                return;
            }

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(NicknamePath)!);
            var root = new GameObject("NicknamePrompt");
            try
            {
                SetupDocument(root.AddComponent<UIDocument>(), panel, tree, 100f);
                root.AddComponent<Game.UI.NicknamePrompt>();
                PrefabUtility.SaveAsPrefabAsset(root, NicknamePath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(NicknamePath));
            Debug.Log($"LevelFlowBuilder: создан {NicknamePath}. Окно ника теперь откроется на любой сцене, пока ник не задан.");
        }

        [MenuItem("Tools/Level/Add Trigger Bands In Scene")]
        private static void AddTriggerBands()
        {
            int added = 0;
            foreach (var section in Object.FindObjectsByType<Game.Gameplay.Rollback.SectionCheckpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                added += AddBand(section.gameObject, "CHECKPOINT", Game.Gameplay.Rollback.SectionCheckpoint.BandColor);
            foreach (var finish in Object.FindObjectsByType<LevelFinish>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                added += AddBand(finish.gameObject, "FINISH", LevelFinish.BandColor);
            Debug.Log($"LevelFlowBuilder: лент добавлено: {added}. Сохрани сцену.");
        }

        private static int AddBand(GameObject target, string label, Color color)
        {
            if (target.TryGetComponent(out TriggerBand _)) return 0;
            Undo.AddComponent<TriggerBand>(target).Configure(label, color);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(target.scene);
            return 1;
        }

        private const string LeaderboardFilesFolder = "Assets/Main/Leaderboards";

        [MenuItem("Tools/Level/Leaderboard/Generate Level Leaderboards")]
        private static void GenerateLevelLeaderboards()
        {
            BuildLeaderboardConfig();
            var config = AssetDatabase.LoadAssetAtPath<LeaderboardConfig>(LeaderboardConfigPath);
            System.IO.Directory.CreateDirectory(LeaderboardFilesFolder);
            var created = new System.Collections.Generic.List<string>();
            int existing = 0;
            foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
            {
                if (!buildScene.enabled) continue;
                string scene = System.IO.Path.GetFileNameWithoutExtension(buildScene.path);
                if (config.IsExcluded(scene)) continue;
                string id = config.KeyFor(scene);
                if (string.IsNullOrEmpty(id)) continue;
                string path = $"{LeaderboardFilesFolder}/{id}.lb";
                if (System.IO.File.Exists(path))
                {
                    existing++;
                    continue;
                }

                System.IO.File.WriteAllText(path, "{\n  \"SortOrder\": \"desc\",\n  \"UpdateType\": \"keepBest\",\n  \"Name\": \"" + scene + "\"\n}\n");
                created.Add(id);
            }

            AssetDatabase.Refresh();
            Debug.Log(created.Count > 0
                ? $"LevelFlowBuilder: созданы лидерборды {string.Join(", ", created)} (уже было: {existing}). Отправь их в Unity Cloud: Services > Deployment > Deploy All."
                : $"LevelFlowBuilder: новых уровней нет (файлов уже: {existing}). Уровни берутся из Build Settings.");
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(LeaderboardFilesFolder));
        }

        [MenuItem("Tools/Level/Leaderboard/Create Or Select Config")]
        private static void BuildLeaderboardConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<LeaderboardConfig>(LeaderboardConfigPath);
            if (!config)
            {
                System.IO.Directory.CreateDirectory("Assets/Resources");
                config = ScriptableObject.CreateInstance<LeaderboardConfig>();
                AssetDatabase.CreateAsset(config, LeaderboardConfigPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"LevelFlowBuilder: создан {LeaderboardConfigPath}. Впиши ID лидербордов из Unity Cloud.");
            }

            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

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
                finish.AddComponent<TriggerBand>().Configure("FINISH", LevelFinish.BandColor);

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
