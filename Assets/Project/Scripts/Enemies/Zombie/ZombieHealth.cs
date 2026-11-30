
using Unity.Netcode;
using UnityEngine;

public class ZombieHealth : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField, Min(1)] private int m_MaxHealth = 100;

    [Header("Hit Effects")]
    [SerializeField] private DamageFlash m_DamageFlash;

    private bool m_IsDying;

    private NetworkVariable<int> m_CurrentHealth =
        new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int CurrentHealth => m_CurrentHealth.Value;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
            m_CurrentHealth.Value = m_MaxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (!IsServer)
            return;

        if (damage <= 0 || m_CurrentHealth.Value <= 0)
            return;

        m_CurrentHealth.Value = Mathf.Max(
            m_CurrentHealth.Value - damage,
            0
        );

        // Tell all clients to play the hit effect.
        PlayDamageFlashRpc();

        Debug.Log(
            $"Zombie health: {m_CurrentHealth.Value}/{m_MaxHealth}"
        );

        ZombieAnimation animation = GetComponent<ZombieAnimation>();

        // Lethal damage: start the death sequence.
        if (m_CurrentHealth.Value <= 0)
        {
            Die();
            return;
        }

        // Non-lethal damage: play the hit reaction.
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
                "DamageFlash is not assigned on the zombie prefab.",
                this
            );
        }
    }

    private void Die()
    {
        if (!IsServer || !NetworkObject.IsSpawned || m_IsDying)
            return;

        m_IsDying = true;

        ZombieBrain zombieBrain = GetComponent<ZombieBrain>();

        if (zombieBrain != null)
            zombieBrain.SetMovementLocked(true);

        ZombieAnimation animation = GetComponent<ZombieAnimation>();

        if (animation != null)
        {
            animation.PlayDeathAnimation();
            return;
        }

        FinishDeath();
    }

    public void FinishDeath()
    {
        if (!IsServer || !NetworkObject.IsSpawned)
            return;

        ZombieSpawner spawner =
            FindFirstObjectByType<ZombieSpawner>();

        if (spawner != null)
        {
            ZombieBrain zombieBrain = GetComponent<ZombieBrain>();
            spawner.NotifyZombieDied(zombieBrain);
        }

        NetworkObject.Despawn(true);
    }
}
