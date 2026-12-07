using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core
{
    /// <summary>
    /// Запускается сам до первой сцены, откуда бы ни стартовала игра: спавнит префаб Resources/Bootstrap/GameBootstrap.
    /// На каждой загрузке уровня (не главного меню) спавнит геймплейные префабы и догружает аддитивные сцены.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Serializable]
        private struct AdditiveScene
        {
            [Tooltip("Имя сцены. Сцена должна быть в Build Settings.")]
            public string Name;
            [Tooltip("Своя физика: сцена не сталкивается с уровнем, её симуляцией управляет сама сцена.")]
            public bool LocalPhysics;
        }

        private const string PrefabPath = "Bootstrap/GameBootstrap";

        [SerializeField, Tooltip("Сцены без геймплея: главное меню и тестовые. В них ничего не догружаем.")]
        private string[] _nonGameplayScenes = { "MainMenu" };
        [SerializeField, Tooltip("Догружаются аддитивно на каждом уровне.")]
        private AdditiveScene[] _additiveScenes = Array.Empty<AdditiveScene>();
        [SerializeField, Tooltip("Спавнятся один раз и живут между уровнями. В меню выключаются.")]
        private GameObject[] _gameplayPrefabs = Array.Empty<GameObject>();

        private readonly List<GameObject> _spawned = new();
        private bool _loading;
        private string _previousLevelPath;

        public static GameBootstrap Instance { get; private set; }

        /// <summary>Сейчас уровень, а не меню.</summary>
        public bool InGameplay { get; private set; }

        public bool IsLevelReload { get; private set; }

        /// <summary>Аддитивные сцены текущего уровня загружены.</summary>
        public event Action GameplayReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Instance) return;

            var prefab = Resources.Load<GameBootstrap>(PrefabPath);
            if (!prefab)
            {
                Debug.LogWarning($"GameBootstrap: нет префаба Resources/{PrefabPath}, бутстрап пропущен.");
                return;
            }

            Instantiate(prefab).name = "[GameBootstrap]";
        }

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Аддитивные сцены (в том числе наши) не меняют режим.
            if (mode == LoadSceneMode.Additive) return;

            InGameplay = IsGameplayScene(scene);
            IsLevelReload = InGameplay && !string.IsNullOrEmpty(scene.path) &&
                string.Equals(_previousLevelPath, scene.path, StringComparison.Ordinal);
            _previousLevelPath = InGameplay ? scene.path : null;
            if (InGameplay)
            {
                SpawnGameplayPrefabs();
                if (!_loading) StartCoroutine(LoadAdditiveScenes());
            }

            foreach (GameObject spawned in _spawned)
                if (spawned) spawned.SetActive(InGameplay);

            Game.UI.NicknamePrompt.ShowIfNeeded();
        }

        private bool IsGameplayScene(Scene scene)
        {
            // Сцены тест-раннера Unity.
            if (scene.name.StartsWith("InitTestScene", StringComparison.Ordinal)) return false;
            return Array.IndexOf(_nonGameplayScenes, scene.name) < 0;
        }

        private void SpawnGameplayPrefabs()
        {
            if (_spawned.Count > 0) return;

            foreach (GameObject prefab in _gameplayPrefabs)
            {
                if (!prefab) continue;
                GameObject instance = Instantiate(prefab, transform);
                instance.name = prefab.name;
                _spawned.Add(instance);
            }
        }

        private IEnumerator LoadAdditiveScenes()
        {
            _loading = true;
            foreach (AdditiveScene additive in _additiveScenes)
            {
                if (string.IsNullOrEmpty(additive.Name) || SceneManager.GetSceneByName(additive.Name).isLoaded)
                    continue;

                if (!Application.CanStreamedLevelBeLoaded(additive.Name))
                {
                    Debug.LogError($"GameBootstrap: сцены '{additive.Name}' нет в Build Settings.", this);
                    continue;
                }

                var parameters = new LoadSceneParameters(LoadSceneMode.Additive,
                    additive.LocalPhysics ? LocalPhysicsMode.Physics3D : LocalPhysicsMode.None);
                AsyncOperation operation = SceneManager.LoadSceneAsync(additive.Name, parameters);
                while (operation != null && !operation.isDone)
                    yield return null;
            }

            _loading = false;
            GameplayReady?.Invoke();
        }
    }
}
