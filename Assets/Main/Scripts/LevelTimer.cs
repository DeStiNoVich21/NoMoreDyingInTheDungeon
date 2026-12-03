using Game.Core;
using UnityEngine;

public sealed class LevelTimer : MonoBehaviour
{
    public float Elapsed { get; private set; }
    public bool Running { get; private set; }

    private void Start() => Running = true;

    private void Update()
    {
        if (Running && !TimeManager.IsFrozen)
            Elapsed += Time.unscaledDeltaTime;
    }

    public void Stop() => Running = false;

    public void Restart()
    {
        Elapsed = 0f;
        Running = true;
    }
}
