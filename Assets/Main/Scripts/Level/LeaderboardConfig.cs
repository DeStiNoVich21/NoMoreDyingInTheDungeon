using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Level
{
    [CreateAssetMenu(fileName = "LeaderboardConfig", menuName = "Game/Leaderboard Config")]
    public sealed class LeaderboardConfig : ScriptableObject
    {
        public const string ResourcePath = "LeaderboardConfig";

        [Serializable]
        private struct Board
        {
            [Tooltip("Имя сцены уровня.")] public string Scene;
            [Tooltip("ID лидерборда из Unity Cloud (Leaderboards).")] [FormerlySerializedAs("PublicKey")] public string LeaderboardId;
        }

        [SerializeField, Tooltip("Онлайн-лидерборды включены.")]
        private bool _enabled = true;
        [SerializeField, Tooltip("Свой лидерборд на каждый уровень: ID = префикс + _ + имя сцены. Файлы создаёт Tools/Level/Leaderboard/Generate Level Leaderboards.")]
        private bool _perLevel = true;
        [SerializeField, Tooltip("Префикс ID для лидербордов уровней.")]
        private string _idPrefix = "SpeedRunBoard";
        [SerializeField, Tooltip("Сцены без лидерборда (меню, тестовые).")]
        private string[] _excludedScenes = { "MainMenu", "Dice" };
        [SerializeField, FormerlySerializedAs("_defaultPublicKey"), Tooltip("ID лидерборда Unity Cloud для уровней, которых нет в списке. Пусто — у таких уровней онлайн-таблицы нет.")]
        private string _defaultLeaderboardId;
        [SerializeField, Tooltip("Отдельный лидерборд на каждый уровень.")]
        private Board[] _boards = Array.Empty<Board>();
        [SerializeField, Range(3, 50), Tooltip("Сколько верхних строк показывать.")]
        private int _take = 10;

        private static LeaderboardConfig _instance;
        private static bool _loaded;

        public int Take => _take;
        public bool PerLevel => _perLevel;

        public static LeaderboardConfig Instance
        {
            get
            {
                if (_loaded) return _instance;
                _loaded = true;
                _instance = Resources.Load<LeaderboardConfig>(ResourcePath);
                return _instance;
            }
        }

        public string KeyFor(string scene)
        {
            if (!_enabled) return null;
            foreach (Board board in _boards)
                if (board.Scene == scene && !string.IsNullOrWhiteSpace(board.LeaderboardId))
                    return board.LeaderboardId.Trim();
            if (_perLevel && !IsExcluded(scene)) return LevelId(scene);
            return string.IsNullOrWhiteSpace(_defaultLeaderboardId) ? null : _defaultLeaderboardId.Trim();
        }

        public bool IsExcluded(string scene) => string.IsNullOrEmpty(scene) || Array.IndexOf(_excludedScenes, scene) >= 0;

        public string LevelId(string scene)
        {
            var builder = new System.Text.StringBuilder();
            string prefix = string.IsNullOrWhiteSpace(_idPrefix) ? "Board" : _idPrefix.Trim();
            foreach (char c in prefix + "_" + scene)
                builder.Append(char.IsLetterOrDigit(c) && c < 128 || c == '-' || c == '_' ? c : '_');
            return builder.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _loaded = false;
        }
    }
}
