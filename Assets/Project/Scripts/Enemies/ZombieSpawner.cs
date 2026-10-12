
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class ZombieSpawner : MonoBehaviour
{
    [Header("Wave Scaling")]
    [SerializeField] private int m_StartingWaveSize = 20;
    [SerializeField] private int m_ZombiesAddedPerWave = 10;
    [SerializeField] private float m_TimeBetweenWaves = 5f;

    [Header("Zombie")]
    [SerializeField] private NetworkObject m_ZombiePrefab;

    [Header("Spawn Points")]
    [SerializeField] private Transform[] m_SpawnPoints;

    [Header("Performance")]
    [SerializeField] private int m_SpawnsPerFrame = 5;

    [Header("Horde Director")]
    [SerializeField] private int m_ForcedChasersPerRescue = 5;
    [SerializeField] private float m_DirectorCheckInterval = 2f;

    private readonly List<ZombieAI> m_Zombies =
        new List<ZombieAI>();

    private int m_CurrentWave;
    private int m_AliveZombies;

    private bool m_HasStarted;
    private bool m_IsSpawning;

    private void Update()
    {
        if (m_HasStarted) return;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null ||
            !networkManager.IsListening ||
            !networkManager.IsServer)
            return;

        if (!ValidateSetup()) return;

        m_HasStarted = true;
        StartCoroutine(WaveLoop());
        StartCoroutine(HordeDirectorLoop());
    }

    private bool ValidateSetup()
    {
        if (m_ZombiePrefab == null)
        {
            Debug.LogError("ZombieSpawner: Assign a zombie prefab.");
            return false;
        }

        if (m_SpawnPoints == null || m_SpawnPoints.Length == 0)
        {
            Debug.LogError("ZombieSpawner: Assign spawn points.");
            return false;
        }

        if (m_StartingWaveSize < 1 ||
            m_ZombiesAddedPerWave < 0 ||
            m_SpawnsPerFrame < 1)
        {
            Debug.LogError("ZombieSpawner: Invalid wave settings.");
            return false;
        }

        return true;
    }

    private IEnumerator WaveLoop()
    {
        while (true)
        {
            // Wait until every zombie from the current wave is dead.
            while (m_AliveZombies > 0 || m_IsSpawning)
                yield return null;

            if (m_CurrentWave > 0)
                yield return new WaitForSeconds(m_TimeBetweenWaves);

            m_CurrentWave++;

            int waveSize = m_StartingWaveSize +
                (m_CurrentWave - 1) * m_ZombiesAddedPerWave;

            Debug.Log(
                $"Starting Wave {m_CurrentWave}: {waveSize} zombies!"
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
                Transform spawnPoint = GetRandomSpawnPoint();

                NetworkObject zombieObject = Instantiate(
                    m_ZombiePrefab,
                    spawnPoint.position,
                    spawnPoint.rotation
                );

                ZombieAI zombieAI =
                    zombieObject.GetComponent<ZombieAI>();

                zombieObject.Spawn();

                if (zombieAI != null)
                {
                    m_Zombies.Add(zombieAI);
                }
                else
                {
                    Debug.LogError(
                        "Zombie prefab is missing ZombieAI."
                    );
                }

                m_AliveZombies++;
                spawnedCount++;
            }

            yield return null;
        }

        m_IsSpawning = false;
    }

    private IEnumerator HordeDirectorLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(
                m_DirectorCheckInterval
            );

            if (m_AliveZombies <= 0) continue;

            int chasingCount = 0;

            foreach (ZombieAI zombie in m_Zombies)
            {
                if (zombie != null && zombie.IsChasing)
                    chasingCount++;
            }

            // If nobody is chasing, force some zombies to pursue players.
            if (chasingCount > 0) continue;

            ZombieWorldManager manager =
                ZombieWorldManager.Instance;

            if (manager == null) continue;

            int forcedCount = 0;

            foreach (ZombieAI zombie in m_Zombies)
            {
                if (zombie == null || zombie.IsChasing)
                    continue;

                Transform target = manager.GetNearestPlayer(
                    zombie.transform.position
                );

                if (target == null) continue;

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

    private Transform GetRandomSpawnPoint()
    {
        return m_SpawnPoints[
            Random.Range(0, m_SpawnPoints.Length)
        ];
    }

    public void NotifyZombieDied(ZombieAI zombieAI)
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
            return;

        if (zombieAI != null && m_Zombies.Remove(zombieAI))
        {
            m_AliveZombies = Mathf.Max(
                0,
                m_AliveZombies - 1
            );
        }
    }
}
