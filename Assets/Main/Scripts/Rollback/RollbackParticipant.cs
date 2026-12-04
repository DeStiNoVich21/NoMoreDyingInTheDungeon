using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Receives rollback callbacks when attached to the controlled player's hierarchy.</summary>
    public abstract class RollbackParticipant : MonoBehaviour
    {
        public virtual int Order => 0;
        public virtual void OnCheckpointReached(SectionCheckpoint section) { }
        public virtual void OnRespawn(DeathContext context) { }
        public virtual void OnRunRestart() { }
    }
}
