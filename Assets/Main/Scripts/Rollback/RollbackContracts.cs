using System.Collections;

namespace Game.Gameplay.Rollback
{
    /// <summary>Identifies the source of a rollback request.</summary>
    public enum DeathCause { Fall, Damage, Manual }

    /// <summary>Determines how much progress is reset.</summary>
    public enum RespawnKind { Checkpoint, RestartRun }

    /// <summary>Resolution data shared with rollback participants and death interceptors.</summary>
    public sealed class DeathContext
    {
        public DeathCause Cause { get; }
        public bool Lethal { get; }
        public RespawnKind Outcome { get; set; }
        public bool RestoreVitals { get; set; }

        internal DeathContext(DeathCause cause, bool lethal)
        {
            Cause = cause;
            Lethal = lethal;
            RestoreVitals = lethal;
        }
    }

    /// <summary>Captures and restores a piece of authored section content.</summary>
    public interface IResettable
    {
        int ResetOrder => 0;
        void CaptureInitialState();
        void ResetState();
    }

    /// <summary>Runs during lethal rollback and can update the chosen outcome.</summary>
    public interface IDeathInterceptor
    {
        int Priority { get; }
        IEnumerator Resolve(DeathContext context);
    }
}
