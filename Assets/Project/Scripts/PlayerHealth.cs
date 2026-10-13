
using System;
using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int m_MaxHealth = 100;

    private NetworkVariable<int> m_CurrentHealth =
        new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int MaxHealth => m_MaxHealth;
    public int CurrentHealth => m_CurrentHealth.Value;

    public event Action<int, int> HealthChanged;

    public override void OnNetworkSpawn()
    {
        m_CurrentHealth.OnValueChanged += OnHealthValueChanged;

        if (IsServer)
            m_CurrentHealth.Value = m_MaxHealth;

        HealthChanged?.Invoke(
            m_CurrentHealth.Value,
            m_MaxHealth
        );
    }

    public override void OnNetworkDespawn()
    {
        m_CurrentHealth.OnValueChanged -= OnHealthValueChanged;
    }

    public void TakeDamage(int damage)
    {
        if (!IsServer || damage <= 0)
            return;

        if (m_CurrentHealth.Value <= 0)
            return;

        m_CurrentHealth.Value = Mathf.Max(
            0,
            m_CurrentHealth.Value - damage
        );
        Debug.Log($"Player HP: {CurrentHealth}/{MaxHealth}");
    }

    public void Heal(int amount)
    {
        if (!IsServer || amount <= 0)
            return;

        if (m_CurrentHealth.Value <= 0)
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
}
