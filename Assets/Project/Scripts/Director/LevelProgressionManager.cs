
using Unity.Netcode;
using UnityEngine;

public class LevelProgressionManager : NetworkBehaviour
{
    [Header("Kill Progression")]
    [SerializeField, Min(1)]
    private int m_StartingKillTarget = 20;

    [SerializeField, Min(0)]
    private int m_KillsAddedPerLevel = 10;

    private readonly NetworkVariable<int> m_CurrentLevel =
        new NetworkVariable<int>(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<int> m_KillsThisLevel =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int CurrentLevel => m_CurrentLevel.Value;

    public int KillsThisLevel => m_KillsThisLevel.Value;

    public int KillTarget =>
        m_StartingKillTarget +
        (CurrentLevel - 1) * m_KillsAddedPerLevel;

    public override void OnNetworkSpawn()
    {
        Debug.Log(
            $"[LevelProgressionManager] OnNetworkSpawn called. " +
            $"IsServer: {IsServer}, IsSpawned: {IsSpawned}"
        );

        if (!IsServer)
            return;

        m_CurrentLevel.Value = 1;
        m_KillsThisLevel.Value = 0;

        Debug.Log("Level progression started. Level 1.");
    }

    public void RegisterZombieKill()
    {
        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning(
                "[LevelProgressionManager] Kill rejected. " +
                $"IsServer: {IsServer}, IsSpawned: {IsSpawned}"
            );
            return;
        }

        m_KillsThisLevel.Value++;

        Debug.Log(
            $"[LevelProgressionManager] " +
            $"Level {CurrentLevel}: {KillsThisLevel}/{KillTarget} kills"
        );

        if (KillsThisLevel >= KillTarget)
            AdvanceLevel();
    }

    private void AdvanceLevel()
    {
        m_CurrentLevel.Value++;
        m_KillsThisLevel.Value = 0;

        Debug.Log(
            $"Advanced to Level {CurrentLevel}! " +
            $"Next target: {KillTarget} kills."
        );
    }
}
