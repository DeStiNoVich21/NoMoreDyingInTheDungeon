using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Dice;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Gameplay.Rollback
{
    /// <summary>
    /// Спасбросок при 0 ХП: d20 + бонус против DC. Срабатывает из отката как перехватчик смерти,
    /// то есть ровно когда HealthComponent игрока дошёл до нуля (урон или падение).
    /// Успех — DC растёт, крит снимает черепок. Провал — черепок, на последнем черепке рестарт забега.
    /// Кубики броска (d20, второй d20 при преимуществе) летят в лоток DiceStage разом;
    /// если сцены кубика нет (тесты, голая сцена) — бросок числами.
    /// Вдохновение ГМ-бога (IInspirationSource на игроке, ранг стиля): d20 + фиксированный бонус ранга, на максимуме —
    /// преимущество (второй d20, берётся лучший). На спасброске вдохновение тратится.
    /// </summary>
    public sealed class SavingThrow : RollbackParticipant, IDeathInterceptor
    {
        [SerializeField, Min(1), Tooltip("Сложность на новом чекпоинте.")] private int _baseDc = 10;
        [SerializeField, Min(0), Tooltip("Рост сложности после успеха.")] private int _dcStep = 3;
        [SerializeField, Min(1), Tooltip("Сколько провалов перезапускают забег.")] private int _maxSkulls = 3;
        [SerializeField, Tooltip("Останавливать время мира, пока катится кубик.")] private bool _freezeWorld = true;
        [SerializeField, Min(0f), Tooltip("Пауза после результата, сек реального времени, чтобы игрок увидел число.")]
        private float _resultHold = 0.8f;

        public int Dc { get; private set; }
        public int Skulls { get; private set; }
        public int MaxSkulls => _maxSkulls;
        public int Priority => 0;

        /// <summary>Прибавка к броску (бонус ранга стиля). Выставляется снаружи.</summary>
        public int Bonus { get; set; }

        /// <summary>(выпало на кубике, итог с бонусом, DC, успех) — для HUD и звуков.</summary>
        public event Action<SavingThrowResult> Resolved;

        private bool _frozen;
        private IInspirationSource _inspiration;

        private void Awake()
        {
            Dc = _baseDc;
            _inspiration = GetComponent<IInspirationSource>();
        }

        public IEnumerator Resolve(DeathContext context)
        {
            DiceStage stage = DiceStage.Instance;
            int inspiration = _inspiration?.InspirationBonus ?? 0;
            bool advantage = _inspiration?.Advantage ?? false;

            DiceView.Current?.ShowSave(Dc, Bonus + inspiration, advantage);

            var sides = new List<int> { 20 };
            if (advantage) sides.Add(20);

            int[] results = null;
            try
            {
                if (stage && stage.RollMany(sides, values => results = values))
                {
                    if (_freezeWorld && !_frozen)
                    {
                        TimeManager.Freeze();
                        _frozen = true;
                    }

                    while (results == null && stage) yield return null;
                }
            }
            finally
            {
                Cleanup();
            }

            if (results == null || results.Length != sides.Count)
            {
                results = new int[sides.Count];
                for (int i = 0; i < sides.Count; i++) results[i] = Random.Range(1, sides[i] + 1);
            }

            int first = results[0];
            int second = advantage ? results[1] : 0;
            if (inspiration > 0 || advantage) _inspiration.SpendInspiration();

            Apply(first, second, inspiration, context);

            for (float t = 0f; stage && t < _resultHold; t += Time.unscaledDeltaTime)
                yield return null;
        }

        /// <summary>
        /// Снимает подписку и заморозку. Вызывается и из finally, и из колбэков отката:
        /// если откат прервал бросок по таймауту, корутина остановлена без finally.
        /// </summary>
        private void Cleanup()
        {
            if (!_frozen) return;
            _frozen = false;
            TimeManager.Unfreeze();
        }

        private void OnDisable() => Cleanup();

        private void Apply(int first, int second, int inspiration, DeathContext context)
        {
            int roll = Mathf.Max(first, second);
            int bonus = Bonus + inspiration;
            int total = roll + bonus;
            int dc = Dc;
            bool success = total >= dc;
            DiceView.Current?.ShowOutcome(roll, bonus, total, dc, success, roll == 20 && success);

            if (success)
            {
                Dc += _dcStep;
                if (roll == 20 && Skulls > 0) Skulls--;
            }
            else if (++Skulls >= _maxSkulls)
            {
                context.Outcome = RespawnKind.RestartRun;
            }

            Resolved?.Invoke(new SavingThrowResult(roll, total, dc, success, first, second, inspiration));
        }

        public override void OnCheckpointReached(SectionCheckpoint section) => Dc = _baseDc;

        public override void OnRespawn(DeathContext context) => Cleanup();

        public override void OnRunRestart()
        {
            Cleanup();
            Dc = _baseDc;
            Skulls = 0;
        }
    }

    public readonly struct SavingThrowResult
    {
        public readonly int Roll;
        public readonly int Total;
        public readonly int Dc;
        public readonly bool Success;
        /// <summary>Первый d20 и второй (0 — без преимущества). Roll = лучший из них.</summary>
        public readonly int FirstRoll;
        public readonly int SecondRoll;
        /// <summary>Фиксированный бонус вдохновения ранга (0 — не было).</summary>
        public readonly int InspirationBonus;

        public SavingThrowResult(int roll, int total, int dc, bool success,
            int firstRoll = 0, int secondRoll = 0, int inspirationBonus = 0)
        {
            Roll = roll;
            Total = total;
            Dc = dc;
            Success = success;
            FirstRoll = firstRoll == 0 ? roll : firstRoll;
            SecondRoll = secondRoll;
            InspirationBonus = inspirationBonus;
        }

        public bool HadAdvantage => SecondRoll > 0;
    }
}
