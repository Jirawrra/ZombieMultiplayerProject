
using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(BossBlackboard))]
[RequireComponent(typeof(BossCombat))]
[RequireComponent(typeof(BossBrain))]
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

    [Header("Death Animation")]
    [SerializeField] private BossAnimation m_Animation;

    [SerializeField, Min(0f)]
    private float m_DeathDespawnDelay = 0.5f;

    [SerializeField, Min(1f)]
    private float m_DeathAnimationTimeout = 5f;

    private bool m_HasTriggeredLowHealth;
    private bool m_IsDead;
    private bool m_HasFinishedDeathAnimation;

    private BossBlackboard m_Blackboard;
    private BossCombat m_Combat;
    private BossBrain m_Brain;
    private ZombieSpawner m_Spawner;

    private Coroutine m_DeathTimeoutRoutine;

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

    public bool IsDead => m_IsDead;

    public event Action OnLowHealth;

    private void Awake()
    {
        m_Blackboard = GetComponent<BossBlackboard>();
        m_Combat = GetComponent<BossCombat>();
        m_Brain = GetComponent<BossBrain>();

        if (m_Animation == null)
            m_Animation = GetComponentInChildren<BossAnimation>();

        m_Spawner = FindFirstObjectByType<ZombieSpawner>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
            return;

        m_CurrentHealth.Value = m_MaxHealth;

        m_HasTriggeredLowHealth = false;
        m_IsDead = false;
        m_HasFinishedDeathAnimation = false;
    }

    // =========================================================
    // DAMAGE
    // =========================================================

    public void TakeDamage(int damage)
    {
        if (!IsServer ||
            !IsSpawned ||
            damage <= 0 ||
            m_IsDead)
        {
            return;
        }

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

        if (m_Blackboard.State != BossState.Blocking)
        {
            m_Combat.TryStartBlock();
        }
    }

    // =========================================================
    // LOW HEALTH
    // =========================================================

    private void CheckLowHealth()
    {
        if (m_HasTriggeredLowHealth)
            return;

        if (HealthPercentage > m_LowHealthThreshold)
            return;

        m_HasTriggeredLowHealth = true;

        Debug.Log(
            "[BossHealth] Boss entered low-health phase!"
        );

        OnLowHealth?.Invoke();
    }

    // =========================================================
    // DEATH
    // =========================================================

    private void Die()
    {
        if (m_IsDead)
            return;

        m_IsDead = true;

        m_Blackboard.State = BossState.Dead;

        Debug.Log("[BossHealth] Boss defeated!");

        // Register death immediately with the spawner.
        NotifySpawnerOfDeath();

        // Trigger synchronized death animation.
        m_Animation?.PlayDeath();

        // Fallback in case the animation event never fires.
        m_DeathTimeoutRoutine = StartCoroutine(
            DeathAnimationTimeoutRoutine()
        );
    }

    private void NotifySpawnerOfDeath()
    {
        if (!IsServer)
            return;

        if (m_Spawner == null)
            m_Spawner = FindFirstObjectByType<ZombieSpawner>();

        if (m_Spawner == null)
        {
            Debug.LogError(
                "[BossHealth] Could not find ZombieSpawner."
            );

            return;
        }

        if (m_Brain == null)
        {
            Debug.LogError(
                "[BossHealth] BossBrain reference is missing."
            );

            return;
        }

        m_Spawner.NotifyBossDied(m_Brain);
    }

    // Called by BossAnimation when the death animation finishes.
    public void OnDeathAnimationFinished()
    {
        if (!IsServer ||
            !m_IsDead ||
            m_HasFinishedDeathAnimation)
        {
            return;
        }

        m_HasFinishedDeathAnimation = true;

        Debug.Log(
            "[BossHealth] Death animation finished."
        );

        if (m_DeathTimeoutRoutine != null)
        {
            StopCoroutine(m_DeathTimeoutRoutine);
            m_DeathTimeoutRoutine = null;
        }

        StartCoroutine(DespawnAfterDeath());
    }

    private IEnumerator DeathAnimationTimeoutRoutine()
    {
        yield return new WaitForSeconds(
            m_DeathAnimationTimeout
        );

        if (m_HasFinishedDeathAnimation)
            yield break;

        Debug.LogWarning(
            "[BossHealth] Death animation event timed out. " +
            "Using fallback despawn."
        );

        m_HasFinishedDeathAnimation = true;

        StartCoroutine(DespawnAfterDeath());
    }

    private IEnumerator DespawnAfterDeath()
    {
        yield return new WaitForSeconds(
            m_DeathDespawnDelay
        );

        if (IsServer &&
            NetworkObject != null &&
            NetworkObject.IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }
}
