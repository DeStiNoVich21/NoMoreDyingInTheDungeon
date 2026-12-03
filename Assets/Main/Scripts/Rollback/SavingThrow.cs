using System;
using System.Collections;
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
    /// Кубик берётся из DiceStage; если сцены кубика нет (тесты, голая сцена) — бросок числом.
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

        private DiceStage _stage;
        private int _roll;
        private bool _frozen;

        private void Awake() => Dc = _baseDc;

        public IEnumerator Resolve(DeathContext context)
        {
            _roll = 0;
            DiceStage stage = DiceStage.Instance;

            try
            {
                if (stage)
                {
                    _stage = stage;
                    stage.OnComplete += OnDiceComplete;
                }

                if (stage && stage.Roll())
                {
                    if (_freezeWorld && !_frozen)
                    {
                        TimeManager.Freeze();
                        _frozen = true;
                    }

                    while (_roll == 0) yield return null;
                }
                else
                {
                    _roll = Random.Range(1, 21);
                }
            }
            finally
            {
                Cleanup();
            }

            Apply(_roll, context);

            for (float t = 0f; stage && t < _resultHold; t += Time.unscaledDeltaTime)
                yield return null;
        }

        private void OnDiceComplete(int value) => _roll = value;

        /// <summary>
        /// Снимает подписку и заморозку. Вызывается и из finally, и из колбэков отката:
        /// если откат прервал бросок по таймауту, корутина остановлена без finally.
        /// </summary>
        private void Cleanup()
        {
            if (_stage) _stage.OnComplete -= OnDiceComplete;
            _stage = null;
            if (!_frozen) return;
            _frozen = false;
            TimeManager.Unfreeze();
        }

        private void OnDisable() => Cleanup();

        private void Apply(int roll, DeathContext context)
        {
            int total = roll + Bonus;
            int dc = Dc;
            bool success = total >= dc;

            if (success)
            {
                Dc += _dcStep;
                if (roll == 20 && Skulls > 0) Skulls--;
            }
            else if (++Skulls >= _maxSkulls)
            {
                context.Outcome = RespawnKind.RestartRun;
            }

            Resolved?.Invoke(new SavingThrowResult(roll, total, dc, success));
        }

        public override void OnCheckpointReached(LevelSection section) => Dc = _baseDc;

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

        public SavingThrowResult(int roll, int total, int dc, bool success)
        {
            Roll = roll;
            Total = total;
            Dc = dc;
            Success = success;
        }
    }
}
