using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Stores hit points and reports damage, health changes, and death.</summary>
public class HealthComponent : MonoBehaviour
{
    [SerializeField, Min(1f)] public float maxHealth = 100f;
    public float currentHealth;

    public Action<float> OnHealthValueChange;
    public event Action<float, Vector3> Damaged;
    public UnityEvent isDie = new();

    internal bool RoomDamageBlocked { get; set; }

    private void Awake() => currentHealth = maxHealth;

    private void Start() => OnHealthValueChange?.Invoke(currentHealth);

    /// <summary>Applies damage without a direction.</summary>
    public void GetDamage(float dmg) => GetDamage(dmg, Vector3.zero);

    /// <summary>Applies damage with a direction for damage feedback.</summary>
    public void GetDamage(float dmg, Vector3 directionToSource)
    {
        if (RoomDamageBlocked || dmg <= 0f || currentHealth <= 0f)
            return;

        ApplyHealthValue(currentHealth - dmg, directionToSource);
    }

    internal void ApplyHealthValue(float health, Vector3 directionToSource)
    {
        float previous = currentHealth;
        currentHealth = Mathf.Clamp(health, 0f, maxHealth);
        float lost = previous - currentHealth;
        if (lost > 0f) Damaged?.Invoke(lost, directionToSource);
        if (currentHealth == previous) return;

        OnHealthValueChange?.Invoke(currentHealth);
        if (currentHealth <= 0f && previous > 0f) isDie?.Invoke();
    }

    /// <summary>Restores hit points up to the configured maximum.</summary>
    public void AddHealth(float heal)
    {
        if (heal > 0f)
            ApplyHealthValue(currentHealth + heal, Vector3.zero);
    }

    private void OnDestroy()
    {
        OnHealthValueChange = null;
        Damaged = null;
    }
}
