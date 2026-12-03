namespace Game.Gameplay.Rollback
{
    /// <summary>
    /// Вдохновение от ГМ-бога для спасброска (как Inspiration / Bardic Inspiration в D&D).
    /// SavingThrow ищет его на том же объекте: прибавляет кубик вдохновения, даёт преимущество и тратит.
    /// </summary>
    public interface IInspirationSource
    {
        /// <summary>Грани кубика вдохновения: 0 — нет, 4/6/8/10/12.</summary>
        int InspirationDie { get; }

        /// <summary>Бросок d20 с преимуществом (два, берётся лучший).</summary>
        bool Advantage { get; }

        /// <summary>Вдохновение потрачено на спасбросок.</summary>
        void SpendInspiration();
    }
}
