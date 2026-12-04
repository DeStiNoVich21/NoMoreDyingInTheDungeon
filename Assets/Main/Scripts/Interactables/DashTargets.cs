using UnityEngine;

namespace Game.Interactables
{
    public enum ImpactKind { Dash, Fall, Rise, Explosion }

    public readonly struct DashHit
    {
        public readonly GameObject Attacker;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly float Speed;
        public readonly ImpactKind Kind;

        public DashHit(GameObject attacker, Vector3 point, Vector3 direction, float speed, ImpactKind kind = ImpactKind.Dash)
        {
            Kind = kind;
            Attacker = attacker;
            Point = point;
            Direction = direction;
            Speed = speed;
        }
    }

    public interface IDashTarget
    {
        void OnDashHit(in DashHit hit);
    }

    public readonly struct DashSmashEvent
    {
        public readonly GameObject Target;
        public readonly Vector3 Point;
        public readonly bool Door;

        public DashSmashEvent(GameObject target, Vector3 point, bool door)
        {
            Target = target;
            Point = point;
            Door = door;
        }
    }
}
