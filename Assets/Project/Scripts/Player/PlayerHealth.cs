
using System;
using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField, Min(1)]
    private int m_MaxHealth = 100;

    private NetworkVariable<int> m_CurrentHealth =
        new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> m_IsDead =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int MaxHealth => m_MaxHealth;
    public int CurrentHealth => m_CurrentHealth.Value;
    public bool IsDead => m_IsDead.Value;

    public static event Action<PlayerHealth> LocalOwnerSpawned;
    public static event Action<PlayerHealth> LocalOwnerDespawned;

    public event Action<int, int> HealthChanged;
    public event Action Died;
    public event Action<bool> DeathStateChanged;

    public override void OnNetworkSpawn()
    {
        m_CurrentHealth.OnValueChanged += OnHealthValueChanged;
        m_IsDead.OnValueChanged += OnDeathStateChanged;

        if (IsServer)
        {
            m_CurrentHealth.Value = m_MaxHealth;
            m_IsDead.Value = false;
        }

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        DeathStateChanged?.Invoke(IsDead);

        if (IsDead)
            Died?.Invoke();

        if (IsOwner)
            LocalOwnerSpawned?.Invoke(this);
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
            LocalOwnerDespawned?.Invoke(this);

        m_CurrentHealth.OnValueChanged -= OnHealthValueChanged;
        m_IsDead.OnValueChanged -= OnDeathStateChanged;
    }

    public void TakeDamage(int damage)
    {
        if (!IsServer || damage <= 0 || IsDead)
            return;

        m_CurrentHealth.Value = Mathf.Max(
            0,
            m_CurrentHealth.Value - damage
        );

        if (m_CurrentHealth.Value <= 0)
            Die();
    }

    private void Die()
    {
        if (!IsServer || IsDead)
            return;

        m_IsDead.Value = true;

        Debug.Log($"Player {OwnerClientId} has died.");
    }

    /// <summary>
    /// Restores a dead player without despawning or respawning
    /// their NetworkObject.
    /// Must be called by the server.
    /// </summary>
    public void Revive(int healthAmount)
    {
        if (!IsServer || !IsSpawned || !IsDead)
            return;

        int restoredHealth = Mathf.Clamp(
            healthAmount,
            1,
            m_MaxHealth
        );

        // Restore health before clearing the dead state.
        m_CurrentHealth.Value = restoredHealth;
        m_IsDead.Value = false;

        Debug.Log(
            $"Player {OwnerClientId} has been revived with {restoredHealth} HP."
        );
    }

    public void Heal(int amount)
    {
        if (!IsServer || amount <= 0 || IsDead)
            return;

        m_CurrentHealth.Value = Mathf.Min(
            m_MaxHealth,
            m_CurrentHealth.Value + amount
        );
    }

    private void OnHealthValueChanged(
        int previousValue,
        int newValue)
    {
        HealthChanged?.Invoke(newValue, m_MaxHealth);
    }

    private void OnDeathStateChanged(
        bool previousValue,
        bool newValue)
    {
        DeathStateChanged?.Invoke(newValue);

        if (newValue)
            Died?.Invoke();
    }
}
