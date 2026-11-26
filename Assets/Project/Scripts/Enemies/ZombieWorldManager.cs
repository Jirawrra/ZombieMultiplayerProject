
using Unity.Netcode;
using UnityEngine;

public class ZombieWorldManager : MonoBehaviour
{
    public static ZombieWorldManager Instance { get; private set; }

    [Header("Player Cache")]
    [SerializeField] private float m_PlayerRefreshInterval = 0.5f;

    [Header("Group Roaming")]
    [SerializeField] private Transform[] m_GroupAnchors;
    [SerializeField] private float m_GroupRoamRadius = 8f;

    private Transform[] m_Players = new Transform[8];
    private int m_PlayerCount;
    private float m_NextPlayerRefreshTime;

    public int PlayerCount => m_PlayerCount;

    public Transform GetPlayerAt(int index)
    {
        if (index < 0 || index >= m_PlayerCount)
            return null;

        return m_Players[index];
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("Only one ZombieWorldManager should exist.");
            enabled = false;
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (Time.time < m_NextPlayerRefreshTime) return;

        m_NextPlayerRefreshTime =
            Time.time + m_PlayerRefreshInterval;

        RefreshPlayers();
    }

    private void RefreshPlayers()
    {
        m_PlayerCount = 0;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsServer ||
            !networkManager.IsListening)
            return;

        foreach (NetworkClient client in
                 networkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null) continue;

            if (m_PlayerCount >= m_Players.Length)
                System.Array.Resize(
                    ref m_Players,
                    m_Players.Length * 2
                );

            m_Players[m_PlayerCount] =
                client.PlayerObject.transform;

            m_PlayerCount++;
        }
    }


    public Transform GetNearestPlayer(
        Vector3 position,
        float maxDistance)
    {
        Transform nearestPlayer = null;
        float closestDistanceSqr = maxDistance * maxDistance;

        for (int i = 0; i < m_PlayerCount; i++)
        {
            Transform player = m_Players[i];

            if (player == null || !player.gameObject.activeInHierarchy)
                continue;

            float distanceSqr =
                (player.position - position).sqrMagnitude;

            if (distanceSqr < closestDistanceSqr)
            {
                closestDistanceSqr = distanceSqr;
                nearestPlayer = player;
            }
        }

        return nearestPlayer;
    }

    // Add this method below the existing method.
    public Transform GetNearestPlayer(Vector3 position)
    {
        return GetNearestPlayer(position, float.PositiveInfinity);
    }


    public Vector3 GetGroupRoamDestination(int groupId)
    {
        if (m_GroupAnchors == null || m_GroupAnchors.Length == 0)
            return Vector3.zero;

        Transform anchor =
            m_GroupAnchors[Mathf.Abs(groupId) % m_GroupAnchors.Length];

        Vector2 offset = Random.insideUnitCircle * m_GroupRoamRadius;

        return anchor.position + new Vector3(offset.x, 0f, offset.y);
    }

    public bool HasGroupAnchors =>
    m_GroupAnchors != null && m_GroupAnchors.Length > 0;
}
