
using Unity.Netcode;
using UnityEngine;

public class ZombieHealth : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField, Min(1)] private int m_MaxHealth = 100;

    [Header("Hit Effects")]
    [SerializeField] private DamageFlash m_DamageFlash;

    [Header("Death Settings")]
    [SerializeField, Min(0.1f)]
    private float m_DeathDespawnDelay = 3f;

    private bool m_IsDying;
    private bool m_HasFinishedDeath;
    private float m_DeathTimer;

    private ulong m_LastAttackerClientId;
    private bool m_HasAttacker;

    private NetworkVariable<int> m_CurrentHealth =
        new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int CurrentHealth => m_CurrentHealth.Value;
    public bool IsDying => m_IsDying;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            m_CurrentHealth.Value = m_MaxHealth;
            m_IsDying = false;
            m_HasFinishedDeath = false;
            m_DeathTimer = 0f;
        }
    }

    private void Update()
    {
        if (!IsServer || !m_IsDying || m_HasFinishedDeath)
            return;

        m_DeathTimer -= Time.deltaTime;

        // Failsafe: despawn even if the death animation
        // event never gets called.
        if (m_DeathTimer <= 0f)
        {
            Debug.LogWarning(
                $"[{name}] Death animation timed out. " +
                "Forcing zombie despawn.",
                this
            );

            FinishDeath();
        }
    }

    public void TakeDamage(int damage)
    {
        if (!IsServer ||
            !IsSpawned ||
            m_IsDying ||
            damage <= 0 ||
            m_CurrentHealth.Value <= 0)
            return;

        m_CurrentHealth.Value = Mathf.Max(
            m_CurrentHealth.Value - damage,
            0
        );

        PlayDamageFlashRpc();

        Debug.Log(
            $"[{name}] Zombie health: " +
            $"{m_CurrentHealth.Value}/{m_MaxHealth}"
        );

        if (m_CurrentHealth.Value <= 0)
        {
            Die();
            return;
        }

        ZombieAnimation animation =
            GetComponent<ZombieAnimation>();

        if (animation != null)
            animation.PlayHitReaction();
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayDamageFlashRpc()
    {
        if (m_DamageFlash != null)
        {
            m_DamageFlash.PlayFlash();
        }
        else
        {
            Debug.LogWarning(
                $"[{name}] DamageFlash is not assigned.",
                this
            );
        }
    }

    private void Die()
    {
        if (!IsServer ||
            !IsSpawned ||
            m_IsDying ||
            m_HasFinishedDeath)
            return;

        m_IsDying = true;

        // Start the failsafe countdown immediately.
        m_DeathTimer = m_DeathDespawnDelay;

        ZombieBrain zombieBrain =
            GetComponent<ZombieBrain>();

        if (zombieBrain != null)
            zombieBrain.SetMovementLocked(true);

        ZombieAnimation animation =
            GetComponent<ZombieAnimation>();

        if (animation != null)
        {
            animation.PlayDeathAnimation();
        }
        else
        {
            FinishDeath();
        }
    }

    public void FinishDeath()
    {
        if (!IsServer ||
            !IsSpawned ||
            m_HasFinishedDeath)
            return;

        // Mark finished before notifying the spawner.
        // This prevents duplicate kill registration.
        m_HasFinishedDeath = true;

        ZombieBrain zombieBrain =
            GetComponent<ZombieBrain>();

        ZombieSpawner spawner =
            FindFirstObjectByType<ZombieSpawner>();

        if (spawner != null)
        {
            spawner.NotifyZombieDied(zombieBrain);
        }
        else
        {
            Debug.LogError(
                $"[{name}] Could not find ZombieSpawner. " +
                "Zombie kill was not registered.",
                this
            );
        }
        Debug.Log($"[{name}] Despawning zombie.");

        if (m_HasAttacker &&
     NetworkManager.Singleton.ConnectedClients.TryGetValue(
         m_LastAttackerClientId,
         out NetworkClient attacker))
        {
            if (attacker.PlayerObject != null)
            {
                PlayerKillTracker tracker =
                    attacker.PlayerObject.GetComponent<PlayerKillTracker>();

                if (tracker != null)
                    tracker.RegisterKill();
            }
        }

        NetworkObject.Despawn(true);
    }

    public void TakeDamage(int damage, ulong attackerClientId)
    {
        if (!IsServer ||
            !IsSpawned ||
            m_IsDying ||
            damage <= 0 ||
            m_CurrentHealth.Value <= 0)
            return;

        m_LastAttackerClientId = attackerClientId;
        m_HasAttacker = true;

        Debug.Log(
            $"[ZombieHealth] Received damage from Client {attackerClientId}. " +
            $"Damage: {damage}"
        );

        TakeDamage(damage);
    }
}
