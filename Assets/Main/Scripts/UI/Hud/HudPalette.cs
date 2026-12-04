using UnityEngine;

namespace Game.UI
{
    public enum HudColor
    {
        Outline,
        ManaFull,
        ManaEdge,
        ManaEmpty,
        ManaCharge,
        HeartFull,
        HeartEmpty,
        Bone,
        BoneGhost,
        Socket,
        DieFace,
        DieSuccess,
        DieFail,
        DieCrit,
        BarBack,
        BarHatch,
        CrosshairIdle,
        CrosshairEnemy,
        HitMarker,
        HitLethal,
    }

    public static class HudPalette
    {
        public static Color Get(HudColor color) => color switch
        {
            HudColor.Outline => new Color(0.07f, 0.07f, 0.09f),
            HudColor.ManaFull => new Color(0.24f, 0.33f, 1f),
            HudColor.ManaEdge => new Color(0.62f, 0.72f, 1f),
            HudColor.ManaEmpty => new Color(0.36f, 0.36f, 0.39f),
            HudColor.ManaCharge => new Color(0.2f, 0.26f, 0.62f),
            HudColor.HeartFull => new Color(0.93f, 0.14f, 0.2f),
            HudColor.HeartEmpty => new Color(0.2f, 0.2f, 0.22f, 0.85f),
            HudColor.Bone => new Color(0.93f, 0.91f, 0.86f),
            HudColor.BoneGhost => new Color(1f, 1f, 1f, 0.16f),
            HudColor.Socket => new Color(0.07f, 0.07f, 0.09f),
            HudColor.DieFace => new Color(0.46f, 0.46f, 0.48f),
            HudColor.DieSuccess => new Color(0.3f, 0.74f, 0.36f),
            HudColor.DieFail => new Color(0.84f, 0.2f, 0.2f),
            HudColor.DieCrit => new Color(1f, 0.8f, 0.25f),
            HudColor.BarBack => new Color(0f, 0f, 0f, 0.45f),
            HudColor.BarHatch => new Color(0f, 0f, 0f, 0.25f),
            HudColor.CrosshairIdle => new Color(0.96f, 0.95f, 0.92f, 0.9f),
            HudColor.CrosshairEnemy => new Color(1f, 0.18f, 0.18f),
            HudColor.HitMarker => new Color(1f, 1f, 1f),
            HudColor.HitLethal => new Color(1f, 0.2f, 0.15f),
            _ => Color.magenta,
        };

        public static Color Rank(int rank) => rank switch
        {
            <= 0 => new Color(0.6f, 0.6f, 0.62f),
            1 => new Color(0.92f, 0.92f, 0.92f),
            2 => new Color(0.45f, 0.86f, 0.5f),
            3 => new Color(0.36f, 0.62f, 1f),
            4 => new Color(0.72f, 0.42f, 1f),
            5 => new Color(1f, 0.78f, 0.26f),
            _ => new Color(1f, 0.36f, 0.24f),
        };
    }
}
