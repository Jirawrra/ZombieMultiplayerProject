
using System;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(PlayerHealth))]
public class PlayerKillTracker : NetworkBehaviour
{
    public static event Action<PlayerKillTracker> LocalOwnerSpawned;
    public static event Action<PlayerKillTracker> LocalOwnerDespawned;

    public event Action<int> KillsChanged;

    private readonly NetworkVariable<int> m_TotalKills =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private PlayerHealth m_PlayerHealth;

    public int TotalKills => m_TotalKills.Value;

    private void Awake()
    {
        m_PlayerHealth = GetComponent<PlayerHealth>();
    }

    public override void OnNetworkSpawn()
    {
        m_TotalKills.OnValueChanged += OnTotalKillsChanged;

        if (IsOwner)
            LocalOwnerSpawned?.Invoke(this);

        KillsChanged?.Invoke(m_TotalKills.Value);
    }

    public override void OnNetworkDespawn()
    {
        m_TotalKills.OnValueChanged -= OnTotalKillsChanged;

        if (IsOwner)
            LocalOwnerDespawned?.Invoke(this);
    }

    public void RegisterKill()
    {
        if (!IsServer ||
            !IsSpawned ||
            m_PlayerHealth == null ||
            m_PlayerHealth.IsDead)
        {
            return;
        }

        m_TotalKills.Value++;
    }

    private void OnTotalKillsChanged(
        int previousValue,
        int newValue)
    {
        KillsChanged?.Invoke(newValue);
    }
}
