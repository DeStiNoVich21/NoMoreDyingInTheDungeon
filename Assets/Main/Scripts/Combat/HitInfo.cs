using UnityEngine;

namespace Game.Combat
{
    /// <summary>Who may hurt whom. Neutral attackers (hazards, falls) hurt everyone.</summary>
    public enum Team { Neutral, Player, Enemy }

    /// <summary>What caused the damage; style scoring and feedback branch on it.</summary>
    public enum DamageType { Generic, Fall, Projectile, Explosion, Fire, Wind, Stone, Lightning }

    /// <summary>One hit travelling from the attacker through hitboxes to health, then out to events.</summary>
    public struct HitInfo
    {
        public float Damage;
        public DamageType Type;
        public Team AttackerTeam;
        public GameObject Attacker;
        /// <summary>World hit point; zero when unknown.</summary>
        public Vector3 Point;
        /// <summary>Normalized direction the hit travels (attacker → target); zero when unknown.</summary>
        public Vector3 Direction;
        public bool IsStoneSlam;
        public Vector3? ParryOrigin { get; private set; }

        /// <summary>Set by the receiver.</summary>
        public HealthComponent Target { get; internal set; }
        /// <summary>Set by the receiver: damage actually removed after clamping.</summary>
        public float DamageDealt { get; internal set; }
        /// <summary>Set by the receiver: this hit killed the target.</summary>
        public bool IsLethal { get; internal set; }

        public HitInfo(float damage, DamageType type, GameObject attacker = null, Team attackerTeam = Team.Neutral)
        {
            Damage = damage;
            Type = type;
            Attacker = attacker;
            AttackerTeam = attackerTeam;
            Point = Vector3.zero;
            Direction = Vector3.zero;
            IsStoneSlam = false;
            ParryOrigin = null;
            Target = null;
            DamageDealt = 0f;
            IsLethal = false;
        }

        public HitInfo ParryFrom(Vector3 origin)
        {
            ParryOrigin = origin;
            return this;
        }

        public HitInfo At(Vector3 point, Vector3 direction)
        {
            Point = point;
            Direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.zero;
            return this;
        }

        /// <summary>Hit point, falling back to the attacker or target position.</summary>
        public Vector3 GetPosition()
        {
            if (Point != Vector3.zero) return Point;
            if (Target) return Target.transform.position;
            return Attacker ? Attacker.transform.position : Vector3.zero;
        }
    }

    /// <summary>Raised after any damage is applied (including the lethal hit).</summary>
    public readonly struct DamageEvent
    {
        public readonly HitInfo Hit;
        public DamageEvent(in HitInfo hit) => Hit = hit;
    }

    /// <summary>Raised once when a health owner dies.</summary>
    public readonly struct KillEvent
    {
        public readonly HitInfo Hit;
        public KillEvent(in HitInfo hit) => Hit = hit;
    }
}
