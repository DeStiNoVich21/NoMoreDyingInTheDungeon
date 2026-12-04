using UnityEngine;

namespace Game.Level
{
    public readonly struct LevelResult
    {
        public readonly string Scene;
        public readonly float Time;
        public readonly int Rollbacks;
        public readonly string StyleRank;
        public readonly float StylePoints;
        public readonly float BestTime;
        public readonly bool NewBest;

        public LevelResult(string scene, float time, int rollbacks, string styleRank, float stylePoints, float bestTime, bool newBest)
        {
            Scene = scene;
            Time = time;
            Rollbacks = rollbacks;
            StyleRank = styleRank;
            StylePoints = stylePoints;
            BestTime = bestTime;
            NewBest = newBest;
        }
    }

    public readonly struct LeaderboardEntry
    {
        public readonly string Name;
        public readonly float Time;

        public LeaderboardEntry(string name, float time)
        {
            Name = name;
            Time = time;
        }
    }

    public static class LevelProgress
    {
        private const string ContinueKey = "Progress.ContinueScene";
        private const string BestPrefix = "Progress.Best.";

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
