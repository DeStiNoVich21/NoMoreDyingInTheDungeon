namespace Game.Gameplay.Rollback
{
    /// <summary>
    /// Вдохновение от ГМ-бога для спасброска (как Inspiration / Bardic Inspiration в D&D).
    /// SavingThrow ищет его на том же объекте: прибавляет фиксированный бонус ранга, даёт преимущество и тратит.
    /// </summary>
    public interface IInspirationSource
    {
        /// <summary>Фиксированная прибавка к d20 на спасброске: 0 — нет.</summary>
        int InspirationBonus { get; }

        /// <summary>Бросок d20 с преимуществом (два, берётся лучший).</summary>
        bool Advantage { get; }

        /// <summary>Вдохновение потрачено на спасбросок.</summary>
        void SpendInspiration();
    }
}
