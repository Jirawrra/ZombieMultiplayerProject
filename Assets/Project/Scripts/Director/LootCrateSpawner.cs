
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class LootCrateSpawner : NetworkBehaviour
{
    [System.Serializable]
    private class WeaponUnlock
    {
        public int WeaponIndex;

        [Min(1)]
        public int UnlockLevel = 1;
    }

    [Header("Crate Setup")]
    [SerializeField] private GameObject m_LootCratePrefab;
    [SerializeField, Min(1)] private int m_CrateCount = 5;
    [SerializeField, Min(1f)] private float m_RespawnInterval = 10f;

    [Header("Weapon Pool")]
    [SerializeField]
    private List<WeaponUnlock> m_WeaponUnlocks =
        new List<WeaponUnlock>();

    [Header("Spawn Area")]
    [SerializeField] private Transform m_SpawnAreaCenter;
    [SerializeField]
    private Vector3 m_SpawnAreaSize =
        new Vector3(30f, 0f, 30f);

    [Header("Spawn Validation")]
    [SerializeField] private float m_NavMeshSampleDistance = 3f;
    [SerializeField] private float m_MinimumCrateSpacing = 3f;
    [SerializeField] private int m_MaxSpawnAttempts = 30;

    private readonly List<LootCrate> m_ActiveCrates =
        new List<LootCrate>();

    private LevelProgressionManager m_LevelProgression;
    private Coroutine m_SpawnRoutine;



    public override void OnNetworkSpawn()
    {
        Debug.Log(
            $"LootCrateSpawner spawned. IsServer: {IsServer}"
        );

        if (!IsServer)
            return;

        if (!ValidateSetup())
            return;

        m_SpawnRoutine = StartCoroutine(WaitForLevelManager());
    }

    private IEnumerator WaitForLevelManager()
    {
        while (IsServer && IsSpawned)
        {
            if (m_LevelProgression == null)
            {
                m_LevelProgression =
                    FindFirstObjectByType<LevelProgressionManager>();
            }

            if (m_LevelProgression != null &&
                m_LevelProgression.IsSpawned)
            {
                Debug.Log(
                    "LootCrateSpawner: Level manager is ready. " +
                    "Starting loot spawning."
                );

                yield return StartCoroutine(LootSpawnLoop());
                yield break;
            }

            yield return null;
        }
    }


    public override void OnNetworkDespawn()
    {
        if (m_SpawnRoutine != null)
        {
            StopCoroutine(m_SpawnRoutine);
            m_SpawnRoutine = null;
        }

        m_ActiveCrates.Clear();
    }

    private bool ValidateSetup()
    {
        if (m_LootCratePrefab == null ||
            m_SpawnAreaCenter == null)
        {
            Debug.LogError(
                "LootCrateSpawner: Assign the crate prefab " +
                "and spawn area center."
            );
            return false;
        }

        if (m_LootCratePrefab.GetComponent<NetworkObject>() == null ||
            m_LootCratePrefab.GetComponent<LootCrate>() == null)
        {
            Debug.LogError(
                "LootCrateSpawner: Crate prefab requires " +
                "NetworkObject and LootCrate on its root."
            );
            return false;
        }

        if (m_CrateCount < 1 ||
            m_RespawnInterval <= 0f ||
            m_MaxSpawnAttempts < 1)
        {
            Debug.LogError(
                "LootCrateSpawner: Check crate count, " +
                "respawn interval, and spawn attempts."
            );
            return false;
        }

        return true;
    }

    private IEnumerator LootSpawnLoop()
    {
        while (IsServer && IsSpawned)
        {
            RemoveInactiveCrates();

            while (m_ActiveCrates.Count < m_CrateCount)
            {
                if (!TrySpawnCrate())
                    break;

                RemoveInactiveCrates();
            }

            yield return new WaitForSeconds(m_RespawnInterval);
        }
    }

    private bool TrySpawnCrate()
    {
        if (!TryGetSpawnPosition(out Vector3 spawnPosition))
            return false;

        GameObject crateObject = Instantiate(
            m_LootCratePrefab,
            spawnPosition,
            Quaternion.identity
        );

        LootCrate crate = crateObject.GetComponent<LootCrate>();
        NetworkObject networkObject =
            crateObject.GetComponent<NetworkObject>();

        crate.Initialize(this);
        networkObject.Spawn();

        m_ActiveCrates.Add(crate);

        Debug.Log(
            $"LootCrateSpawner: Spawned crate. " +
            $"Active crates: {m_ActiveCrates.Count}/{m_CrateCount}"
        );

        return true;
    }

    private void RemoveInactiveCrates()
    {
        m_ActiveCrates.RemoveAll(
            crate => crate == null || !crate.IsSpawned
        );
    }

    public bool IsWeaponUnlocked(
        int weaponIndex,
        int currentLevel)
    {
        foreach (WeaponUnlock unlock in m_WeaponUnlocks)
        {
            if (unlock == null ||
                unlock.WeaponIndex != weaponIndex)
                continue;

            return currentLevel >= unlock.UnlockLevel;
        }

        // Weapons not configured in this list are excluded.
        return false;
    }

    private bool TryGetSpawnPosition(out Vector3 spawnPosition)
    {
        for (int attempt = 0; attempt < m_MaxSpawnAttempts; attempt++)
        {
            Vector3 randomOffset = new Vector3(
                Random.Range(-m_SpawnAreaSize.x * 0.5f,
                             m_SpawnAreaSize.x * 0.5f),
                0f,
                Random.Range(-m_SpawnAreaSize.z * 0.5f,
                             m_SpawnAreaSize.z * 0.5f)
            );

            Vector3 candidate =
                m_SpawnAreaCenter.position + randomOffset;

            if (!NavMesh.SamplePosition(
                candidate,
                out NavMeshHit hit,
                m_NavMeshSampleDistance,
                NavMesh.AllAreas))
                continue;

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
