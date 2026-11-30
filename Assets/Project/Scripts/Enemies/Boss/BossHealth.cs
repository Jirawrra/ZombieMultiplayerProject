
using Unity.Netcode;
using UnityEngine;
using System;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(BossBlackboard))]
[RequireComponent(typeof(BossCombat))]
public class BossHealth : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField, Min(1)]
    private int m_MaxHealth = 2000;

    [Header("Low Health")]
    [SerializeField, Range(0f, 1f)]
    private float m_LowHealthThreshold = 0.4f;

    [Header("Blocking")]
    [SerializeField, Range(0f, 1f)]
    private float m_BlockDamageReduction = 0.8f;

    private bool m_HasTriggeredLowHealth;
    private bool m_IsDead;

    private BossBlackboard m_Blackboard;
    private BossCombat m_Combat;

    private NetworkVariable<int> m_CurrentHealth =
        new NetworkVariable<int>(
            2000,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int CurrentHealth => m_CurrentHealth.Value;
    public int MaxHealth => m_MaxHealth;

    public float HealthPercentage =>
        m_MaxHealth > 0
            ? (float)CurrentHealth / m_MaxHealth
            : 0f;

    public event Action OnLowHealth;

    private void Awake()
    {
        m_Blackboard = GetComponent<BossBlackboard>();
        m_Combat = GetComponent<BossCombat>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
            return;

        m_CurrentHealth.Value = m_MaxHealth;
        m_HasTriggeredLowHealth = false;
        m_IsDead = false;
    }

    public void TakeDamage(int damage)
    {
        if (!IsServer || damage <= 0 || m_IsDead)
            return;

        // Reduce incoming damage while blocking.
        if (m_Blackboard.State == BossState.Blocking)
        {
            damage = Mathf.CeilToInt(
                damage * (1f - m_BlockDamageReduction)
            );

            Debug.Log(
                $"[BossHealth] Blocking! Reduced damage to {damage}."
            );
        }

        m_CurrentHealth.Value = Mathf.Max(
            0,
            m_CurrentHealth.Value - damage
        );

        if (m_CurrentHealth.Value <= 0)
        {
            Die();
            return;
        }

        CheckLowHealth();

        // Attempt to block after receiving damage.
        if (m_Blackboard.State != BossState.Blocking)
        {
            m_Combat.TryStartBlock();
        }
    }

    private void CheckLowHealth()
    {
        if (m_HasTriggeredLowHealth)
            return;

        if (HealthPercentage > m_LowHealthThreshold)
            return;

        m_HasTriggeredLowHealth = true;

        Debug.Log("[BossHealth] Boss entered low-health phase!");

        OnLowHealth?.Invoke();
    }

    private void Die()
    {
        if (m_IsDead)
            return;

        m_IsDead = true;
        m_Blackboard.State = BossState.Dead;

        Debug.Log("[BossHealth] Boss defeated!");

        NetworkObject.Despawn(true);
    }
}
