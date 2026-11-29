using System.Collections;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Resolves lethal deaths with a d20 saving throw and restarts after three failures.</summary>
    public sealed class SavingThrow : RollbackParticipant, IDeathInterceptor
    {
        [SerializeField, Min(1), Tooltip("Сложность на новом чекпоинте.")] private int _baseDc = 10;
        [SerializeField, Min(0), Tooltip("Рост сложности после успеха.")] private int _dcStep = 3;
        [SerializeField, Min(1), Tooltip("Сколько провалов перезапускают забег.")] private int _maxSkulls = 3;

        public int Dc { get; private set; }
        public int Skulls { get; private set; }
        public int Priority => 0;

        private void Awake() => Dc = _baseDc;

        public IEnumerator Resolve(DeathContext context)
        {
            int roll = Random.Range(1, 21);
            if (roll >= Dc)
            {
                Dc += _dcStep;
                if (roll == 20 && Skulls > 0) Skulls--;
            }
            else if (++Skulls >= _maxSkulls)
            {
                context.Outcome = RespawnKind.RestartRun;
            }
            yield break;
        }

        public override void OnCheckpointReached(LevelSection section) => Dc = _baseDc;

        public override void OnRunRestart()
        {
            Dc = _baseDc;
            Skulls = 0;
        }
    }
}
