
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

    [System.Serializable]
    private class BossSpawnEntry
    {
        public NetworkObject Prefab;

        [Min(1)]
        public int SpawnLevel = 4;

        [Min(1)]
        public int SpawnCount = 1;
    }

    [Header("Wave Scaling")]
    [SerializeField] private int m_StartingWaveSize = 20;
    [SerializeField] private int m_ZombiesAddedPerWave = 10;
    [SerializeField] private float m_TimeBetweenWaves = 5f;

    [Header("Zombie Variants")]
    [SerializeField]
    private List<ZombieVariant> m_ZombieVariants =
        new List<ZombieVariant>();

    [Header("Boss Spawn Entries")]
    [SerializeField]
    private List<BossSpawnEntry> m_BossSpawnEntries =
        new List<BossSpawnEntry>();

    [Header("Spawn Points")]
    [SerializeField] private Transform[] m_SpawnPoints;

    [Header("Spawn Performance")]
    [SerializeField, Min(0.01f)]
    private float m_SpawnInterval = 0.15f;

    [Header("Horde Director")]
    [SerializeField] private int m_ForcedChasersPerRescue = 5;
    [SerializeField] private float m_DirectorCheckInterval = 2f;

    private readonly List<ZombieBrain> m_Zombies =
        new List<ZombieBrain>();

    private readonly List<BossBrain> m_Bosses =
        new List<BossBrain>();

    // Prevents boss requirements from being configured more than once
    // for the same level.
    private readonly HashSet<int> m_BossConfiguredLevels =
        new HashSet<int>();

    private int m_CurrentWave;
    private int m_AliveZombies;
    private int m_AliveBosses;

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

    // --------------------------------------------------
    // VALIDATION
    // --------------------------------------------------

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
                "ZombieSpawner: At least one zombie variant must have " +
                "a prefab and a positive spawn weight."
            );

            return false;
        }

        // Validate boss entries separately.
        HashSet<int> configuredBossLevels = new HashSet<int>();

        foreach (BossSpawnEntry entry in m_BossSpawnEntries)
        {
            if (entry == null)
                continue;

            if (entry.Prefab == null)
            {
                Debug.LogError(
                    "ZombieSpawner: A boss spawn entry has no prefab."
                );

                return false;
            }

            if (entry.Prefab.GetComponent<BossBrain>() == null)
            {
                Debug.LogError(
                    $"ZombieSpawner: {entry.Prefab.name} " +
                    "is missing BossBrain on its root."
                );

                return false;
            }

            if (entry.SpawnLevel < 1 || entry.SpawnCount < 1)
            {
                Debug.LogError(
                    $"ZombieSpawner: Invalid boss settings for " +
                    $"{entry.Prefab.name}."
                );

                return false;
            }

            if (!configuredBossLevels.Add(entry.SpawnLevel))
            {
                Debug.LogError(
                    $"ZombieSpawner: Multiple boss entries use Level " +
                    $"{entry.SpawnLevel}. Use only one entry per level."
                );

                return false;
            }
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
            m_SpawnInterval < 0.01f)
        {
            Debug.LogError(
                "ZombieSpawner: Invalid wave or spawn settings."
            );

            return false;
        }

        return true;
    }

    // --------------------------------------------------
    // WAVE LOOP
    // --------------------------------------------------

    private IEnumerator WaveLoop()
    {
        while (true)
        {
            // Wait until all zombies, bosses, and spawning
            // operations from the previous wave are finished.
            while (m_AliveZombies > 0 ||
                   m_AliveBosses > 0 ||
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
            m_LevelProgression.SetCurrentWave(m_CurrentWave);

            int waveSize = m_StartingWaveSize +
                (m_CurrentWave - 1) * m_ZombiesAddedPerWave;

            Debug.Log(
                $"Starting Wave {m_CurrentWave}: " +
                $"{waveSize} zombies!"
            );

            yield return StartCoroutine(SpawnWave(waveSize));
        }
    }

    // --------------------------------------------------
    // GRADUAL WAVE SPAWNING
    // --------------------------------------------------

    private IEnumerator SpawnWave(int count)
    {
        m_IsSpawning = true;

        int currentLevel = m_LevelProgression.CurrentLevel;

        // Configure the boss requirement once for each level.
        if (m_BossConfiguredLevels.Add(currentLevel))
        {
            BossSpawnEntry bossEntry =
                GetBossSpawnEntryForLevel(currentLevel);

            int successfullySpawnedBosses = 0;

            if (bossEntry != null)
            {
                Debug.Log(
                    $"[ZombieSpawner] Level {currentLevel} boss wave! " +
                    $"Spawning {bossEntry.SpawnCount} boss(es)."
                );

                for (int i = 0; i < bossEntry.SpawnCount; i++)
                {
                    if (SpawnBoss(bossEntry.Prefab))
                    {
                        successfullySpawnedBosses++;

                        Debug.Log(
                            $"[ZombieSpawner] Spawned boss " +
                            $"{successfullySpawnedBosses}/" +
                            $"{bossEntry.SpawnCount}."
                        );
                    }

                    // Wait before spawning the next boss.
                    if (i < bossEntry.SpawnCount - 1)
                    {
                        yield return new WaitForSeconds(
                            m_SpawnInterval
                        );
                    }
                }
            }

            // Levels without bosses receive a requirement of zero.
            m_LevelProgression.SetBossKillRequirement(
                successfullySpawnedBosses
            );

            Debug.Log(
                $"[ZombieSpawner] Level {currentLevel} requires " +
                $"{successfullySpawnedBosses} boss kills."
            );
        }

        // Spawn regular zombies one at a time.
        int spawnedCount = 0;

        while (spawnedCount < count)
        {
            NetworkObject prefab = GetRandomZombiePrefab();

            if (prefab == null)
            {
                Debug.LogError(
                    "[ZombieSpawner] No eligible zombie prefab " +
                    "for the current level. Check your UnlockLevel settings.",
                    this
                );

                m_IsSpawning = false;
                yield break;
            }

            Transform spawnPoint = GetRandomSpawnPoint();

            NetworkObject zombieObject = Instantiate(
                prefab,
                spawnPoint.position,
                spawnPoint.rotation
            );

            if (SpawnTrackedZombie(zombieObject))
            {
                spawnedCount++;

                if (spawnedCount % 10 == 0 ||
                    spawnedCount == count)
                {
                    Debug.Log(
                        $"[ZombieSpawner] Wave {m_CurrentWave}: " +
                        $"Spawned {spawnedCount}/{count} zombies."
                    );
                }
            }

            // Wait before spawning the next zombie.
            if (spawnedCount < count)
            {
                yield return new WaitForSeconds(
                    m_SpawnInterval
                );
            }
        }

        m_IsSpawning = false;

        Debug.Log(
            $"[ZombieSpawner] Wave {m_CurrentWave} finished spawning."
        );
    }

    private BossSpawnEntry GetBossSpawnEntryForLevel(int level)
    {
        foreach (BossSpawnEntry entry in m_BossSpawnEntries)
        {
            if (entry == null || entry.Prefab == null)
                continue;

            if (entry.SpawnLevel == level)
                return entry;
        }

        return null;
    }

    // --------------------------------------------------
    // BOSS SPAWNING
    // --------------------------------------------------

    private bool SpawnBoss(NetworkObject bossPrefab)
    {
        if (bossPrefab == null)
            return false;

        if (bossPrefab.GetComponent<BossBrain>() == null)
        {
            Debug.LogError(
                "[ZombieSpawner] Boss prefab is missing BossBrain."
            );

            return false;
        }

        Transform spawnPoint = GetRandomSpawnPoint();

        NetworkObject bossObject = Instantiate(
            bossPrefab,
            spawnPoint.position,
            spawnPoint.rotation
        );

        BossBrain bossBrain =
            bossObject.GetComponent<BossBrain>();

        if (bossBrain == null)
        {
            Destroy(bossObject.gameObject);
            return false;
        }

        // Only the server spawns networked bosses.
        bossObject.Spawn();

        m_Bosses.Add(bossBrain);
        m_AliveBosses++;

        Debug.Log(
            $"[ZombieSpawner] Boss spawned. " +
            $"Alive bosses: {m_AliveBosses}"
        );

        return true;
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
            failedAttempts++;

            NetworkObject prefab = GetRandomZombiePrefab();

            if (prefab == null)
            {
                Debug.LogWarning(
                    "[ZombieSpawner] No eligible zombie variants " +
                    "are available for reinforcements.",
                    this
                );

                break;
            }

            if (TryGetReinforcementPosition(
                center,
                minRadius,
                maxRadius,
                out Vector3 spawnPosition))
            {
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

                    Debug.Log(
                        $"[ZombieSpawner] Reinforcements: " +
                        $"{spawnedCount}/{count} spawned."
                    );
                }
            }

            // Wait before attempting the next reinforcement.
            if (spawnedCount < count &&
                failedAttempts < maxAttempts)
            {
                yield return new WaitForSeconds(
                    m_SpawnInterval
                );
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
    // SHARED ZOMBIE SPAWNING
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
                    $"Horde Director assigned {forcedCount} chasers."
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

    // --------------------------------------------------
    // BOSS DEATH TRACKING
    // --------------------------------------------------

    public void NotifyBossDied(BossBrain bossBrain)
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        if (bossBrain == null)
        {
            Debug.LogWarning(
                "[ZombieSpawner] Received a null boss death notification."
            );

            return;
        }

        // Remove also prevents duplicate death notifications.
        if (!m_Bosses.Remove(bossBrain))
        {
            Debug.LogWarning(
                $"[ZombieSpawner] Boss was not tracked: {bossBrain.name}"
            );

            return;
        }

        m_AliveBosses = Mathf.Max(0, m_AliveBosses - 1);

        Debug.Log(
            $"[ZombieSpawner] Boss died. " +
            $"Alive bosses: {m_AliveBosses}"
        );

        if (m_LevelProgression != null &&
            m_LevelProgression.IsSpawned)
        {
            m_LevelProgression.RegisterBossKill();
        }
        else
        {
            Debug.LogError(
                "[ZombieSpawner] Cannot register boss kill. " +
                "LevelProgressionManager is unavailable."
            );
        }
    }
}
