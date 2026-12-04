using UnityEngine;

namespace Game.Level
{
    public static class PlayerLock
    {
        public static void Lock(Movement player)
        {
            if (!player) return;
            player.Frozen = true;
            if (player.TryGetComponent(out InputPlayer input)) input.enabled = false;
            player.Input.Clear();
        }

        public static void Unlock(Movement player)
        {
            if (!player) return;
            player.Input.Clear();
            player.Frozen = false;
            if (player.TryGetComponent(out InputPlayer input)) input.enabled = true;
        }

        public static Movement Find(Movement assigned) =>
            assigned ? assigned : Object.FindAnyObjectByType<Movement>();
    }
}
