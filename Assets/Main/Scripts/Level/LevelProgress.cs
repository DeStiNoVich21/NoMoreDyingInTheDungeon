using UnityEngine;

namespace Game.Level
{
    public readonly struct LevelResult
    {
        public readonly string Scene;
        public readonly float Time;
        public readonly int Rollbacks;
        public readonly string StyleRank;
        public readonly string StyleLetter;
        public readonly float AverageRank;
        public readonly int Score;
        public readonly int BestScore;
        public readonly float BestTime;
        public readonly bool NewBest;
        public readonly int EggsCollected;
        public readonly int EggsTotal;
        public readonly int EggPoints;

        public LevelResult(string scene, float time, int rollbacks, string styleRank, string styleLetter, float averageRank,
            int score, int bestScore, float bestTime, bool newBest, int eggsCollected = 0, int eggsTotal = 0, int eggPoints = 0)
        {
            EggsCollected = eggsCollected;
            EggsTotal = eggsTotal;
            EggPoints = eggPoints;
            Scene = scene;
            Time = time;
            Rollbacks = rollbacks;
            StyleRank = styleRank;
            StyleLetter = styleLetter;
            AverageRank = averageRank;
            Score = score;
            BestScore = bestScore;
            BestTime = bestTime;
            NewBest = newBest;
        }
    }

    public readonly struct LeaderboardEntry
    {
        public readonly int Place;
        public readonly string Name;
        public readonly int Score;
        public readonly float Time;
        public readonly string Style;
        public readonly bool IsMine;

        public LeaderboardEntry(int place, string name, int score, float time, string style, bool isMine)
        {
            Place = place;
            Name = name;
            Score = score;
            Time = time;
            Style = style;
            IsMine = isMine;
        }
    }

    public static class LevelProgress
    {
        private const string ContinueKey = "Progress.ContinueScene";
        private const string BestPrefix = "Progress.Best.";
        private const string ScorePrefix = "Progress.Score.";

        public static string ContinueScene => PlayerPrefs.GetString(ContinueKey, string.Empty);

        public static void SaveContinue(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return;
            PlayerPrefs.SetString(ContinueKey, scene);
            PlayerPrefs.Save();
        }

        public static float GetBestTime(string scene) => PlayerPrefs.GetFloat(BestPrefix + scene, 0f);

        public static bool SubmitTime(string scene, float time)
        {
            float best = GetBestTime(scene);
            if (best > 0f && time >= best) return false;
            PlayerPrefs.SetFloat(BestPrefix + scene, time);
            PlayerPrefs.Save();
            return true;
        }

        public static int GetBestScore(string scene) => PlayerPrefs.GetInt(ScorePrefix + scene, 0);

        public static bool SubmitScore(string scene, int score)
        {
            if (score <= GetBestScore(scene)) return false;
            PlayerPrefs.SetInt(ScorePrefix + scene, score);
            PlayerPrefs.Save();
            return true;
        }

        public static string FormatTime(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int minutes = (int)(seconds / 60f);
            int whole = (int)seconds % 60;
            int hundredths = (int)(seconds * 100f) % 100;
            return $"{minutes:00}:{whole:00}.{hundredths:00}";
        }
    }
}
