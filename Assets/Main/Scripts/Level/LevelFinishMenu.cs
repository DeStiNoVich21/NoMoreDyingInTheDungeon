using System.Collections.Generic;
using System.IO;
using Game.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Game.Level
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class LevelFinishMenu : MonoBehaviour
    {
        private const string HiddenClass = "hidden";
        private const string ShownClass = "finish--shown";

        [Header("Сцены")]
        [SerializeField, Tooltip("Следующий уровень. Пусто — следующая сцена по Build Settings.")]
        private string _nextScene;
        [SerializeField, Tooltip("Сцена главного меню для «Сохранить и выйти».")]
        private string _menuScene = "MainMenu";

        [Header("Поведение")]
        [SerializeField, Tooltip("Остановить время, пока открыто меню: враги и снаряды замирают.")]
        private bool _freezeWorld = true;
        [SerializeField, Min(0f), Tooltip("Задержка перед появлением меню, сек реального времени.")]
        private float _showDelay = 0.35f;

        private UIDocument _document;
        private VisualElement _panel;
        private Label _levelName, _time, _newBest, _best, _rollbacks, _style, _score, _boardEmpty;
        private VisualElement _board;
        private Button _next, _restart, _exit;
        private Movement _player;
        private bool _frozeTime;
        private bool _leaving;
        private string _resolvedNext;

        public bool IsOpen { get; private set; }

        private void Awake() => _document = GetComponent<UIDocument>();

        private void OnEnable()
        {
            Bind();
            _panel?.AddToClassList(HiddenClass);
        }

        private void OnDisable()
        {
            Unbind();
            ReleaseTime();
        }

        private void OnDestroy() => ReleaseTime();

        public void Show(LevelResult result, Movement player)
        {
            Bind();
            _player = player;
            PlayerLock.Lock(_player);
            if (_freezeWorld && !_frozeTime)
            {
                TimeManager.Freeze();
                _frozeTime = true;
            }

            _resolvedNext = ResolveNextScene();
            Fill(result);
            SetLeaderboard(System.Array.Empty<LeaderboardEntry>());
            IsOpen = true;

            if (_panel == null) return;
            _panel.RemoveFromClassList(HiddenClass);
            _panel.RemoveFromClassList(ShownClass);
            _panel.pickingMode = PickingMode.Position;
            _panel.schedule.Execute(Reveal).StartingIn((long)(_showDelay * 1000f));
        }

        public void SetLeaderboard(IReadOnlyList<LeaderboardEntry> entries)
        {
            if (_board == null) return;
            _board.Clear();
            int count = entries?.Count ?? 0;
            _boardEmpty?.EnableInClassList(HiddenClass, count > 0);
            for (int i = 0; i < count; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("board__row");
                row.Add(MakeLabel($"{i + 1}.", "board__place"));
                row.Add(MakeLabel(entries[i].Name, "board__name"));
                row.Add(MakeLabel(LevelProgress.FormatTime(entries[i].Time), "board__time"));
                _board.Add(row);
            }
        }

        public void NextLevel()
        {
            if (_leaving) return;
            if (string.IsNullOrEmpty(_resolvedNext))
            {
                SaveAndExit();
                return;
            }

            LevelProgress.SaveContinue(_resolvedNext);
            Leave(_resolvedNext);
        }

        public void RestartLevel()
        {
            if (_leaving) return;
            Leave(SceneManager.GetActiveScene().name);
        }

        public void SaveAndExit()
        {
            if (_leaving) return;
            LevelProgress.SaveContinue(string.IsNullOrEmpty(_resolvedNext) ? SceneManager.GetActiveScene().name : _resolvedNext);
            Leave(_menuScene);
        }

        private void Reveal()
        {
            _panel?.AddToClassList(ShownClass);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _next?.Focus();
        }

        private void Fill(LevelResult result)
        {
            if (_levelName != null) _levelName.text = result.Scene;
            if (_time != null) _time.text = LevelProgress.FormatTime(result.Time);
            _newBest?.EnableInClassList(HiddenClass, !result.NewBest);
            if (_best != null) _best.text = result.BestTime > 0f ? LevelProgress.FormatTime(result.BestTime) : "--:--.--";
            if (_rollbacks != null) _rollbacks.text = result.Rollbacks.ToString();
            if (_style != null) _style.text = result.StyleRank;
            if (_score != null) _score.text = Mathf.RoundToInt(result.StylePoints).ToString();
            if (_next != null) _next.text = string.IsNullOrEmpty(_resolvedNext) ? "MAIN MENU" : "NEXT LEVEL";
        }

        private string ResolveNextScene()
        {
            if (!string.IsNullOrEmpty(_nextScene))
                return Application.CanStreamedLevelBeLoaded(_nextScene) ? _nextScene : null;

            int index = SceneManager.GetActiveScene().buildIndex;
            if (index < 0 || index + 1 >= SceneManager.sceneCountInBuildSettings) return null;
            string next = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(index + 1));
            return next == _menuScene ? null : next;
        }

        private void Leave(string scene)
        {
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"LevelFinishMenu: сцена '{scene}' не добавлена в Build Settings.", this);
                return;
            }

            _leaving = true;
            ReleaseTime();
            SceneManager.LoadScene(scene);
        }

        private void ReleaseTime()
        {
            if (!_frozeTime) return;
            _frozeTime = false;
            TimeManager.Unfreeze();
        }

        private static Label MakeLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        private void Bind()
        {
            if (_panel != null || !_document || _document.rootVisualElement == null) return;
            VisualElement root = _document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q("finish");
            if (_panel == null) return;
            _levelName = root.Q<Label>("level-name");
            _time = root.Q<Label>("time");
            _newBest = root.Q<Label>("new-best");
            _best = root.Q<Label>("best");
            _rollbacks = root.Q<Label>("rollbacks");
            _style = root.Q<Label>("style");
            _score = root.Q<Label>("score");
            _board = root.Q("leaderboard");
            _boardEmpty = root.Q<Label>("leaderboard-empty");
            _next = root.Q<Button>("next");
            _restart = root.Q<Button>("restart");
            _exit = root.Q<Button>("exit");
            if (_next != null) _next.clicked += NextLevel;
            if (_restart != null) _restart.clicked += RestartLevel;
            if (_exit != null) _exit.clicked += SaveAndExit;
        }

        private void Unbind()
        {
            if (_next != null) _next.clicked -= NextLevel;
            if (_restart != null) _restart.clicked -= RestartLevel;
            if (_exit != null) _exit.clicked -= SaveAndExit;
            _panel = null;
            _next = null;
            _restart = null;
            _exit = null;
        }
    }
}
