using System;
using System.Collections.Generic;
using Game.Core;
using Game.Gameplay.Rollback;
using Game.Level;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class LevelTimer : MonoBehaviour
{
    public float Elapsed { get; private set; }
    public bool Running { get; private set; }
    public event Action RunStarted;
    public event Action RunHeld;

    /// <summary>Checkpoint times of the current pass (since the start or the last restart after defeat).</summary>
    public IReadOnlyList<(int index, float time)> Splits => _splits;

    /// <summary>Timer value at the start of the current pass: 0, or the moment of a restart after defeat.</summary>
    public float PassStart { get; private set; }

    /// <summary>Timer value at the finish, or null while the level is not finished.</summary>
    public float? FinishTime { get; private set; }

    private readonly List<(int index, float time)> _splits = new();
    private RollbackService _rollback;
    private bool _held;

    private void Start()
    {
        _rollback = FindAnyObjectByType<RollbackService>();
        if (_rollback) _rollback.CheckpointReached += OnCheckpointReached;
        if (!_held && !Running) Restart();
    }

    private void OnDestroy()
    {
        if (_rollback) _rollback.CheckpointReached -= OnCheckpointReached;
    }

    private void Update()
    {
        if (Running && !TimeManager.IsFrozen)
            Elapsed += Time.unscaledDeltaTime;
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        FinishTime = Elapsed;
        OnlineLeaderboard.ReportFinish(Elapsed);
    }

    public void Hold()
    {
        _held = true;
        Elapsed = 0f;
        Running = false;
        // The countdown is running: sign in to the services now so the run start is not delayed.
        OnlineLeaderboard.Prewarm();
        RunHeld?.Invoke();
    }

    public void Restart()
    {
        _held = false;
        Elapsed = 0f;
        Running = true;
        FinishTime = null;
        PassStart = 0f;
        _splits.Clear();
        // The run starts on the server in the same frame: the server keeps its own clock, receives every
        // checkpoint and the finish, and does not accept a result without them.
        LeaderboardConfig config = LeaderboardConfig.Instance;
        OnlineLeaderboard.BeginRun(config ? config.KeyFor(SceneManager.GetActiveScene().name) : null);
        RunStarted?.Invoke();
    }

    private void OnCheckpointReached(SectionCheckpoint section)
    {
        // RollbackService also activates the first section when the level loads, before the timer starts: skip it.
        if (!Running || !section) return;
        if (section.Index == 0)
        {
            // Restart after defeat: the timer keeps going, checkpoints start over.
            PassStart = Elapsed;
            _splits.Clear();
        }
        else
        {
            _splits.Add((section.Index, Elapsed));
        }

        OnlineLeaderboard.ReportCheckpoint(section.Index, Elapsed);
    }
}
