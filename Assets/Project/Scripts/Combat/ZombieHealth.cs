
using Unity.Netcode;
using UnityEngine;

public class ZombieHealth : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int m_MaxHealth = 100;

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
        {
            m_CurrentHealth.Value = m_MaxHealth;
        }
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

        Debug.Log(
            $"Zombie health: {m_CurrentHealth.Value}/{m_MaxHealth}"
        );

        if (m_CurrentHealth.Value <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        if (!IsServer || !NetworkObject.IsSpawned)
            return;

        ZombieSpawner spawner =
            FindFirstObjectByType<ZombieSpawner>();

        if (spawner != null)
        {
            spawner.NotifyZombieDied(GetComponent<ZombieAI>());
        }

        NetworkObject.Despawn(true);
    }
}
