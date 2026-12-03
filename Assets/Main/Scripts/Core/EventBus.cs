using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>Global typed events: one channel per event struct, no allocations on raise.</summary>
    /// <example>
    /// EventBus.Subscribe&lt;KillEvent&gt;(OnKill);   // OnEnable
    /// EventBus.Unsubscribe&lt;KillEvent&gt;(OnKill); // OnDisable
    /// EventBus.Raise(new KillEvent(hit));
    /// </example>
    public static class EventBus
    {
        private static readonly List<Action> Clearers = new();

        public static void Subscribe<T>(Action<T> handler) where T : struct => Channel<T>.Handlers += handler;

        public static void Unsubscribe<T>(Action<T> handler) where T : struct => Channel<T>.Handlers -= handler;

        public static void Raise<T>(in T evt) where T : struct
        {
            Action<T> handlers = Channel<T>.Handlers;
            if (handlers == null) return;

            // One faulty listener must not stop the others.
            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(evt);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        // Subscriptions survive play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearAll()
        {
            foreach (Action clear in Clearers)
                clear();
        }

        private static class Channel<T> where T : struct
        {
            public static Action<T> Handlers;

            static Channel() => Clearers.Add(() => Handlers = null);
        }
    }
}
