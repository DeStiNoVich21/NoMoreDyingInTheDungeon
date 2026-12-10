namespace Game.Dev
{
    /// <summary>
    /// Compiled in every build, including release. The dev console marks the current run as
    /// "dirty" here, and OnlineLeaderboard does not submit such a run.
    /// In a release build the console does not exist, so the flag is always false.
    /// </summary>
    public static class DevCheats
    {
        /// <summary>A cheat was used in the current run.</summary>
        public static bool RunTainted { get; private set; }

        /// <summary>The last cheat that marked the run (for the message).</summary>
        public static string Reason { get; private set; }

        public static void Taint(string reason)
        {
            if (!RunTainted)
                Reason = reason;
            RunTainted = true;
        }

        /// <summary>Called when a new run starts (OnlineLeaderboard.BeginRun).</summary>
        public static void ResetRun()
        {
            RunTainted = false;
            Reason = null;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ResetRun();
    }
}
