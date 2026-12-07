using System;
using Game.Core;
using UnityEngine;

public sealed class LevelTimer : MonoBehaviour
{
    public float Elapsed { get; private set; }
    public bool Running { get; private set; }
    public event Action RunStarted;
    public event Action RunHeld;

    private bool _held;

    private void Start()
    {
        if (!_held && !Running) Restart();
    }

    private void Update()
    {
        if (Running && !TimeManager.IsFrozen)
            Elapsed += Time.unscaledDeltaTime;
    }

    public void Stop() => Running = false;

    public void Hold()
    {
        _held = true;
        Elapsed = 0f;
        Running = false;
        RunHeld?.Invoke();
    }

    public void Restart()
    {
        _held = false;
        Elapsed = 0f;
        Running = true;
        RunStarted?.Invoke();
    }
}
