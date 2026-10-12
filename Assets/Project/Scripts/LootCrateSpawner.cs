
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class LootCrateSpawner : NetworkBehaviour
{
    [Header("Crate Setup")]
    [SerializeField] private GameObject m_LootCratePrefab;
    [SerializeField] private int m_CrateCount = 5;

    [Header("Spawn Area")]
    [SerializeField] private Transform m_SpawnAreaCenter;
    [SerializeField]
    private Vector3 m_SpawnAreaSize =
        new Vector3(30f, 0f, 30f);

    [Header("Spawn Validation")]
    [SerializeField] private float m_NavMeshSampleDistance = 3f;
    [SerializeField] private float m_MinimumCrateSpacing = 3f;
    [SerializeField] private int m_MaxSpawnAttempts = 30;

    private void Start()
    {
        // Wait for NGO to spawn this NetworkBehaviour.
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
            return;

        SpawnCrates();
    }

    private void SpawnCrates()
    {
        if (m_LootCratePrefab == null ||
            m_SpawnAreaCenter == null)
        {
            Debug.LogWarning(
                "LootCrateSpawner: Assign the crate prefab and spawn area center."
            );
            return;
        }

        int spawnedCount = 0;

        for (int i = 0; i < m_CrateCount; i++)
        {
            if (TryGetSpawnPosition(out Vector3 spawnPosition))
            {
                GameObject crate = Instantiate(
                    m_LootCratePrefab,
                    spawnPosition,
                    Quaternion.identity
                );

                NetworkObject networkObject =
                    crate.GetComponent<NetworkObject>();

                if (networkObject == null)
                {
                    Debug.LogError(
                        "Loot crate prefab is missing NetworkObject."
                    );

                    Destroy(crate);
                    continue;
                }

                networkObject.Spawn();
                spawnedCount++;
            }
        }

        if (spawnedCount < m_CrateCount)
        {
            Debug.LogWarning(
                $"LootCrateSpawner: Spawned {spawnedCount} of " +
                $"{m_CrateCount} requested crates. Check your NavMesh " +
                "and spawn area settings."
            );
        }
    }

    private bool TryGetSpawnPosition(out Vector3 spawnPosition)
    {
        for (int attempt = 0; attempt < m_MaxSpawnAttempts; attempt++)
        {
            Vector3 randomOffset = new Vector3(
                Random.Range(
                    -m_SpawnAreaSize.x * 0.5f,
                    m_SpawnAreaSize.x * 0.5f
                ),
                0f,
                Random.Range(
                    -m_SpawnAreaSize.z * 0.5f,
                    m_SpawnAreaSize.z * 0.5f
                )
            );

            Vector3 candidate =
                m_SpawnAreaCenter.position + randomOffset;

            if (!NavMesh.SamplePosition(
                candidate,
                out NavMeshHit hit,
                m_NavMeshSampleDistance,
                NavMesh.AllAreas))
            {
                continue;
            }

            if (!IsFarEnoughFromOtherCrates(hit.position))
                continue;

            spawnPosition = hit.position;
            return true;
        }

        spawnPosition = Vector3.zero;
        return false;
    }

    private bool IsFarEnoughFromOtherCrates(Vector3 position)
    {
        Collider[] colliders = Physics.OverlapSphere(
            position,
            m_MinimumCrateSpacing
        );

        foreach (Collider otherCollider in colliders)
        {
            if (otherCollider.GetComponentInParent<LootCrate>() != null)
                return false;
        }

        return true;
    }


    private void OnDrawGizmosSelected()
    {
        if (m_SpawnAreaCenter == null)
            return;

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireCube(
            m_SpawnAreaCenter.position,
            m_SpawnAreaSize
        );
    }

}
