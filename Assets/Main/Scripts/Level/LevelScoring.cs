using System;
using UnityEngine;

namespace Game.Level
{
    [Serializable]
    public struct ScoreRules
    {
        [Min(1f), Tooltip("Эталонное время уровня, сек. Пройти за него — половина очков скорости, вдвое быстрее — 3/4, вдвое медленнее — ноль.")]
        public float ParTime;
        [Min(0f), Tooltip("Максимум очков за стиль: средний ранг SSS за весь уровень.")]
        public float StyleWeight;
        [Min(0f), Tooltip("Максимум очков за скорость: мгновенное прохождение. Меньше стиля — ранг важнее, но ненамного.")]
        public float SpeedWeight;

        public static ScoreRules Default => new() { ParTime = 120f, StyleWeight = 6000f, SpeedWeight = 5000f };
    }

    public static class LevelScoring
    {
        public static float StyleFactor(float averageRank, int maxRank) =>
            maxRank > 0 ? Mathf.Clamp01(averageRank / maxRank) : 0f;

        public static float SpeedFactor(float time, float parTime) =>
            Mathf.Clamp01(1f - Mathf.Max(0f, time) / (2f * Mathf.Max(1f, parTime)));

        public static int Compute(float averageRank, int maxRank, float time, ScoreRules rules) =>
            Mathf.RoundToInt(rules.StyleWeight * StyleFactor(averageRank, maxRank) +
                             rules.SpeedWeight * SpeedFactor(time, rules.ParTime));
    }
}
