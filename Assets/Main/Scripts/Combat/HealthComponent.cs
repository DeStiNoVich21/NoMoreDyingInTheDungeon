using System;
using Game.Combat;
using Game.Core;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Hit points for the player, enemies and destructibles; reports hits and death locally and on the EventBus.</summary>
public class HealthComponent : MonoBehaviour
{
    [SerializeField, Min(1f)] public float maxHealth = 100f;
    public float currentHealth;
    [SerializeField, Tooltip("Свои не наносят урон своим. Neutral получает урон от всех.")]
    private Team _team = Team.Neutral;

    [Tooltip("После любого урона, включая смертельный.")] public UnityEvent onHit = new();
    public UnityEvent isDie = new();

    public Action<float> OnHealthValueChange;
    public event Action<HitInfo> Hit;
    public event Action<HitInfo> Died;

    public Team Team => _team;
    public bool IsAlive => currentHealth > 0f;
    public HitInfo LastHit { get; private set; }

    /// <summary>Ignores hits while set (i-frames, dashes).</summary>
    public bool Invulnerable { get; set; }

    /// <summary>Timed i-frames, separate from <see cref="Invulnerable"/> so spells holding the flag are not overwritten.</summary>
    public bool IsTemporarilyInvulnerable => Time.time < _invulnerableUntil;

    private float _invulnerableUntil = -1f;

    public void GrantInvulnerability(float duration) =>
        _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + duration);

    public void ClearTemporaryInvulnerability() => _invulnerableUntil = -1f;

    /// <summary>Set by rollback while the player is frozen between death and respawn.</summary>
    internal bool RoomDamageBlocked { get; set; }

    private void Awake() => currentHealth = maxHealth;

    private void Start() => OnHealthValueChange?.Invoke(currentHealth);

    /// <summary>Whether a hit from this team can hurt this object right now.</summary>
    public bool CanBeHitBy(Team attacker) =>
        IsAlive && !Invulnerable && !IsTemporarilyInvulnerable && !RoomDamageBlocked &&
        (attacker == Team.Neutral || attacker != _team);

    public bool TakeHit(HitInfo hit)
    {
        if (hit.Damage <= 0f || !CanBeHitBy(hit.AttackerTeam))
            return false;

        if (hit.AttackerTeam == Team.Enemy && hit.ParryOrigin is Vector3 origin &&
            TryGetComponent(out Game.Spells.Counterspell counter) && counter.TryParryAttack(hit.Attacker, origin))
            return false;

        return ApplyHit(hit);
    }

    internal bool TakeCounterspellHit(GameObject attacker, DamageType type, Vector3 point, Vector3 direction)
    {
        if (_team != Team.Enemy || !IsAlive || RoomDamageBlocked) return false;
        return ApplyHit(new HitInfo(currentHealth, type, attacker, Team.Player).At(point, direction));
    }

    private bool ApplyHit(HitInfo hit)
    {
        float previous = currentHealth;
        currentHealth = Mathf.Max(0f, previous - hit.Damage);

        hit.Target = this;
        hit.DamageDealt = previous - currentHealth;
        hit.IsLethal = currentHealth <= 0f;
        LastHit = hit;

        OnHealthValueChange?.Invoke(currentHealth);
        Hit?.Invoke(hit);
        onHit?.Invoke();
        EventBus.Raise(new DamageEvent(hit));

        if (hit.IsLethal)
            RaiseDeath(hit);
        return true;
    }

    /// <summary>Convenience for untyped damage from a neutral source.</summary>
    public bool GetDamage(float damage) => TakeHit(new HitInfo(damage, DamageType.Generic));

    /// <summary>Restores hit points up to the maximum.</summary>
    public void AddHealth(float heal)
    {
        if (heal > 0f && IsAlive)
            SetHealth(currentHealth + heal);
    }

    /// <summary>Sets health directly (respawn, reset). Dropping to zero still counts as death.</summary>
    public void SetHealth(float health)
    {
        float previous = currentHealth;
        currentHealth = Mathf.Clamp(health, 0f, maxHealth);
        if (Mathf.Approximately(previous, currentHealth)) return;

        OnHealthValueChange?.Invoke(currentHealth);
        if (previous > 0f && currentHealth <= 0f)
            RaiseDeath(new HitInfo { Target = this, DamageDealt = previous, IsLethal = true });
    }

    private void RaiseDeath(HitInfo hit)
    {
        Died?.Invoke(hit);
        isDie?.Invoke();
        EventBus.Raise(new KillEvent(hit));
    }

    private void OnDestroy()
    {
        OnHealthValueChange = null;
        Hit = null;
        Died = null;
    }
}
