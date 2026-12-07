namespace Game.Style
{
    /// <summary>За что ГМ-бог даёт очки стиля.</summary>
    public enum StyleAction
    {
        Kill,
        AirKill,
        MultiKill,
        Ricochet,
        BoostedRicochet,
        ChainJump,
        TeleportFinisher,
        StoneImpact,
        RocketJump,
        AirCrystal,
        WallRun,
        WallToWall,
        HighSpeed,
        BackwardWalk,
        BackwardJump,
        BackwardWallRun,
        CoinShot,
        CombatDodge,
        GestureJump,
        ArcaneParry,
        CounterSpell,
        CounterBoost,
    }

    /// <summary>Действие засчитано — для ленты «+RICOCHET x3» в HUD и звука.</summary>
    public readonly struct StyleActionEvent
    {
        public readonly StyleAction Action;
        public readonly string Label;
        public readonly float Points;
        public readonly int Combo;

        public StyleActionEvent(StyleAction action, string label, float points, int combo)
        {
            Action = action;
            Label = label;
            Points = points;
            Combo = combo;
        }
    }

    /// <summary>Ранг (бонус вдохновения) вырос или упал.</summary>
    public readonly struct StyleRankChangedEvent
    {
        public readonly int Rank;
        public readonly int Previous;
        /// <summary>Бонус к спасброску на новом ранге (0 — нет).</summary>
        public readonly int Bonus;
        public readonly bool Advantage;
        /// <summary>Реплика ГМ-бога.</summary>
        public readonly string Line;

        public StyleRankChangedEvent(int rank, int previous, int bonus, bool advantage, string line)
        {
            Rank = rank;
            Previous = previous;
            Bonus = bonus;
            Advantage = advantage;
            Line = line;
        }

        public bool Up => Rank > Previous;
    }
}
