
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class ZombieSpawner : MonoBehaviour
{
    [System.Serializable]
    private class ZombieVariant
    {
        public NetworkObject Prefab;

        [Min(1)]
        public int UnlockLevel = 1;

        [Min(0)]
        public int SpawnWeight = 1;
    }

    [Header("Wave Scaling")]
    [SerializeField] private int m_StartingWaveSize = 20;
    [SerializeField] private int m_ZombiesAddedPerWave = 10;
    [SerializeField] private float m_TimeBetweenWaves = 5f;

    [Header("Zombie Variants")]
    [SerializeField]
    private List<ZombieVariant> m_ZombieVariants =
        new List<ZombieVariant>();

    [Header("Spawn Points")]
    [SerializeField] private Transform[] m_SpawnPoints;

    [Header("Performance")]
    [SerializeField] private int m_SpawnsPerFrame = 5;

    [Header("Horde Director")]
    [SerializeField] private int m_ForcedChasersPerRescue = 5;
    [SerializeField] private float m_DirectorCheckInterval = 2f;

    private readonly List<ZombieBrain> m_Zombies =
        new List<ZombieBrain>();

    private int m_CurrentWave;
    private int m_AliveZombies;

    private bool m_HasStarted;
    private bool m_IsSpawning;
    private bool m_IsSpawningReinforcements;

    private LevelProgressionManager m_LevelProgression;

    private void Update()
    {
        if (m_HasStarted)
            return;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null ||
            !networkManager.IsListening ||
            !networkManager.IsServer)
            return;

        if (!ValidateSetup())
            return;

        if (m_LevelProgression == null)
        {
            m_LevelProgression =
                FindFirstObjectByType<LevelProgressionManager>();
        }

        if (m_LevelProgression == null ||
            !m_LevelProgression.IsSpawned)
            return;

        m_HasStarted = true;

        Debug.Log(
            "[ZombieSpawner] Initialized with LevelProgressionManager."
        );

        StartCoroutine(WaveLoop());
    }

    private bool ValidateSetup()
    {
        if (m_ZombieVariants == null ||
            m_ZombieVariants.Count == 0)
        {
            Debug.LogError(
                "ZombieSpawner: Add at least one zombie variant."
            );

            return false;
        }

        int totalWeight = 0;

        foreach (ZombieVariant variant in m_ZombieVariants)
        {
            if (variant == null ||
                variant.Prefab == null ||
                variant.SpawnWeight <= 0)
                continue;

            if (variant.Prefab.GetComponent<ZombieBrain>() == null)
            {
                Debug.LogError(
                    $"ZombieSpawner: {variant.Prefab.name} " +
                    "is missing ZombieBrain on its root."
                );

                return false;
            }

            totalWeight += variant.SpawnWeight;
        }

        if (totalWeight <= 0)
        {
            Debug.LogError(
                "ZombieSpawner: At least one variant must have " +
                "a prefab and a positive spawn weight."
            );

            return false;
        }

        if (m_SpawnPoints == null ||
            m_SpawnPoints.Length == 0)
        {
            Debug.LogError(
                "ZombieSpawner: Assign spawn points."
            );

            return false;
        }

        foreach (Transform spawnPoint in m_SpawnPoints)
        {
            if (spawnPoint == null)
            {
                Debug.LogError(
                    "ZombieSpawner: A spawn point is missing."
                );

                return false;
            }
        }

        if (m_StartingWaveSize < 1 ||
            m_ZombiesAddedPerWave < 0 ||
            m_SpawnsPerFrame < 1)
        {
            Debug.LogError(
                "ZombieSpawner: Invalid wave settings."
            );

            return false;
        }

        return true;
    }

    private IEnumerator WaveLoop()
    {
        while (true)
        {
            while (m_AliveZombies > 0 ||
                   m_IsSpawning ||
                   m_IsSpawningReinforcements)
            {
                yield return null;
            }

            if (m_CurrentWave > 0)
            {
                yield return new WaitForSeconds(
                    m_TimeBetweenWaves
                );
            }

            m_CurrentWave++;

            int waveSize = m_StartingWaveSize +
                (m_CurrentWave - 1) * m_ZombiesAddedPerWave;

            Debug.Log(
                $"Starting Wave {m_CurrentWave}: " +
                $"{waveSize} zombies!"
            );

            yield return StartCoroutine(SpawnWave(waveSize));
        }
    }

    private IEnumerator SpawnWave(int count)
    {
        m_IsSpawning = true;

        int spawnedCount = 0;

        while (spawnedCount < count)
        {
            int batchCount = Mathf.Min(
                m_SpawnsPerFrame,
                count - spawnedCount
            );

            for (int i = 0; i < batchCount; i++)
            {
                NetworkObject prefab = GetRandomZombiePrefab();

                if (prefab == null)
                    continue;

                Transform spawnPoint = GetRandomSpawnPoint();

                NetworkObject zombieObject = Instantiate(
                    prefab,
                    spawnPoint.position,
                    spawnPoint.rotation
                );

                SpawnTrackedZombie(zombieObject);

                spawnedCount++;
            }

            yield return null;
        }

        m_IsSpawning = false;
    }

    // --------------------------------------------------
    // BOSS REINFORCEMENTS
    // --------------------------------------------------

    public void SpawnReinforcements(
        int count,
        Vector3 center,
        float minRadius,
        float maxRadius)
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null ||
            !networkManager.IsListening ||
            !networkManager.IsServer)
        {
            return;
        }

        if (!m_HasStarted ||
            m_LevelProgression == null ||
            !m_LevelProgression.IsSpawned)
        {
            Debug.LogWarning(
                "[ZombieSpawner] Cannot spawn reinforcements. " +
                "Spawner is not initialized.",
                this
            );

            return;
        }

        if (count <= 0 ||
            minRadius < 0f ||
            maxRadius < minRadius)
        {
            Debug.LogWarning(
                "[ZombieSpawner] Invalid reinforcement settings.",
                this
            );

            return;
        }

        if (m_IsSpawningReinforcements)
        {
            Debug.LogWarning(
                "[ZombieSpawner] Reinforcements are already spawning.",
                this
            );

            return;
        }

        StartCoroutine(
            SpawnReinforcementsRoutine(
                count,
                center,
                minRadius,
                maxRadius
            )
        );
    }


    private IEnumerator SpawnReinforcementsRoutine(
        int count,
        Vector3 center,
        float minRadius,
        float maxRadius)
    {
        m_IsSpawningReinforcements = true;

        int spawnedCount = 0;
        int failedAttempts = 0;

        int maxAttempts = count * 12;

        while (spawnedCount < count &&
               failedAttempts < maxAttempts)
        {
            int batchCount = Mathf.Min(
                m_SpawnsPerFrame,
                count - spawnedCount
            );

            for (int i = 0; i < batchCount; i++)
            {
                if (failedAttempts >= maxAttempts)
                    break;

                failedAttempts++;

                NetworkObject prefab = GetRandomZombiePrefab();

                if (prefab == null)
                {
                    Debug.LogWarning(
                        "[ZombieSpawner] No eligible zombie variants " +
                        "are available for reinforcements.",
                        this
                    );

                    failedAttempts = maxAttempts;
                    break;
                }

                if (!TryGetReinforcementPosition(
                    center,
                    minRadius,
                    maxRadius,
                    out Vector3 spawnPosition))
                {
                    continue;
                }

                Quaternion spawnRotation = Quaternion.Euler(
                    0f,
                    Random.Range(0f, 360f),
                    0f
                );

                NetworkObject zombieObject = Instantiate(
                    prefab,
                    spawnPosition,
                    spawnRotation
                );

                if (SpawnTrackedZombie(zombieObject))
                {
                    spawnedCount++;
                }
            }

            if (spawnedCount < count &&
                failedAttempts < maxAttempts)
            {
                yield return null;
            }
        }

        m_IsSpawningReinforcements = false;

        Debug.Log(
            $"[ZombieSpawner] Spawned {spawnedCount}/{count} " +
            "boss reinforcements."
        );
    }


    private bool TryGetReinforcementPosition(
        Vector3 center,
        float minRadius,
        float maxRadius,
        out Vector3 spawnPosition)
    {
        const int MaxAttempts = 12;
        const float SampleDistance = 3f;

        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            Vector2 direction = Random.insideUnitCircle.normalized;

            float radius = Random.Range(
                minRadius,
                maxRadius
            );

            Vector3 candidate = center + new Vector3(
                direction.x * radius,
                0f,
                direction.y * radius
            );

            if (NavMesh.SamplePosition(
                candidate,
                out NavMeshHit hit,
                SampleDistance,
                NavMesh.AllAreas))
            {
                spawnPosition = hit.position;
                return true;
            }
        }

        spawnPosition = Vector3.zero;
        return false;
    }

    // --------------------------------------------------
    // SHARED SPAWNING
    // --------------------------------------------------

    private bool SpawnTrackedZombie(NetworkObject zombieObject)
    {
        if (zombieObject == null)
            return false;

        ZombieBrain zombieBrain =
            zombieObject.GetComponent<ZombieBrain>();

        if (zombieBrain == null)
        {
            Debug.LogError(
                $"ZombieSpawner: {zombieObject.name} " +
                "has no ZombieBrain.",
                this
            );

            Destroy(zombieObject.gameObject);
            return false;
        }

        // Only the server spawns networked zombies.
        zombieObject.Spawn();

        m_Zombies.Add(zombieBrain);
        m_AliveZombies++;

        return true;
    }

    private NetworkObject GetRandomZombiePrefab()
    {
        int totalWeight = 0;

        foreach (ZombieVariant variant in m_ZombieVariants)
        {
            if (variant == null ||
                variant.Prefab == null ||
                variant.SpawnWeight <= 0)
                continue;

            if (m_LevelProgression.CurrentLevel <
                variant.UnlockLevel)
                continue;

            totalWeight += variant.SpawnWeight;
        }

        if (totalWeight <= 0)
            return null;

        int roll = Random.Range(0, totalWeight);

        foreach (ZombieVariant variant in m_ZombieVariants)
        {
            if (variant == null ||
                variant.Prefab == null ||
                variant.SpawnWeight <= 0)
                continue;

            if (m_LevelProgression.CurrentLevel <
                variant.UnlockLevel)
                continue;

            roll -= variant.SpawnWeight;

            if (roll < 0)
                return variant.Prefab;
        }

        return null;
    }

    private Transform GetRandomSpawnPoint()
    {
        return m_SpawnPoints[
            Random.Range(0, m_SpawnPoints.Length)
        ];
    }

    // --------------------------------------------------
    // HORDE DIRECTOR
    // --------------------------------------------------

    private IEnumerator HordeDirectorLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(
                m_DirectorCheckInterval
            );

            if (m_AliveZombies <= 0)
                continue;

            int chasingCount = 0;

            foreach (ZombieBrain zombie in m_Zombies)
            {
                if (zombie != null && zombie.IsChasing)
                    chasingCount++;
            }

            if (chasingCount > 0)
                continue;

            ZombieWorldManager manager =
                ZombieWorldManager.Instance;

            if (manager == null)
                continue;

            int forcedCount = 0;

            foreach (ZombieBrain zombie in m_Zombies)
            {
                if (zombie == null || zombie.IsChasing)
                    continue;

                Transform target = manager.GetNearestPlayer(
                    zombie.transform.position
                );

                if (target == null)
                    continue;

                zombie.ForceChase(target);
                forcedCount++;

                if (forcedCount >= m_ForcedChasersPerRescue)
                    break;
            }

            if (forcedCount > 0)
            {
                Debug.Log(
                    $"Horde Director assigned " +
                    $"{forcedCount} chasers."
                );
            }
        }
    }

    // --------------------------------------------------
    // ZOMBIE DEATH TRACKING
    // --------------------------------------------------

    public void NotifyZombieDied(ZombieBrain zombieBrain)
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        if (zombieBrain == null)
        {
            Debug.LogWarning(
                "[ZombieSpawner] Received a null zombie death notification."
            );

            return;
        }

        if (!m_Zombies.Remove(zombieBrain))
        {
            Debug.LogWarning(
                $"[ZombieSpawner] Zombie was not tracked: {zombieBrain.name}"
            );

            return;
        }

        m_AliveZombies = Mathf.Max(0, m_AliveZombies - 1);

        Debug.Log(
            $"[ZombieSpawner] Zombie died. " +
            $"Alive: {m_AliveZombies}"
        );

        if (m_LevelProgression == null ||
            !m_LevelProgression.IsSpawned)
        {
            Debug.LogError(
                "[ZombieSpawner] Level progression manager is unavailable."
            );

            return;
        }

        m_LevelProgression.RegisterZombieKill();
    }
}
