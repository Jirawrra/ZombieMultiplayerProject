
using System;
using Unity.Netcode;
using UnityEngine;

public class LevelProgressionManager : NetworkBehaviour
{
    public static event Action<LevelProgressionManager> ManagerSpawned;
    public static event Action<LevelProgressionManager> ManagerDespawned;

    public event Action StateChanged;

    [Header("Kill Progression")]
    [SerializeField, Min(1)]
    private int m_StartingKillTarget = 20;

    [SerializeField, Min(0)]
    private int m_KillsAddedPerLevel = 10;

    [Header("Boss Progression")]
    private int m_BossesRequiredThisLevel;
    private int m_BossesDefeatedThisLevel;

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

    private readonly NetworkVariable<int> m_CurrentWave =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public int CurrentLevel => m_CurrentLevel.Value;
    public int KillsThisLevel => m_KillsThisLevel.Value;
    public int CurrentWave => m_CurrentWave.Value;

    public int KillTarget =>
        m_StartingKillTarget +
        (CurrentLevel - 1) * m_KillsAddedPerLevel;

    public int BossesRequiredThisLevel =>
        m_BossesRequiredThisLevel;

    public int BossesDefeatedThisLevel =>
        m_BossesDefeatedThisLevel;

    public bool AreBossesDefeated =>
        m_BossesDefeatedThisLevel >=
        m_BossesRequiredThisLevel;

    public bool HasMetKillRequirement =>
        KillsThisLevel >= KillTarget;

    public bool CanAdvanceLevel =>
        HasMetKillRequirement && AreBossesDefeated;

    public override void OnNetworkSpawn()
    {
        m_CurrentLevel.OnValueChanged += OnProgressChanged;
        m_KillsThisLevel.OnValueChanged += OnProgressChanged;
        m_CurrentWave.OnValueChanged += OnProgressChanged;

        if (IsServer)
        {
            m_CurrentLevel.Value = 1;
            m_KillsThisLevel.Value = 0;
            m_CurrentWave.Value = 0;

            m_BossesRequiredThisLevel = 0;
            m_BossesDefeatedThisLevel = 0;

            Debug.Log("Level progression started. Level 1.");
        }

        ManagerSpawned?.Invoke(this);
        StateChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        m_CurrentLevel.OnValueChanged -= OnProgressChanged;
        m_KillsThisLevel.OnValueChanged -= OnProgressChanged;
        m_CurrentWave.OnValueChanged -= OnProgressChanged;

        ManagerDespawned?.Invoke(this);
    }

    private void OnProgressChanged(int previousValue, int newValue)
    {
        StateChanged?.Invoke();
    }

    // --------------------------------------------------
    // WAVE
    // --------------------------------------------------

    public void SetCurrentWave(int wave)
    {
        if (!IsServer || !IsSpawned)
            return;

        m_CurrentWave.Value = Mathf.Max(0, wave);
    }

    // --------------------------------------------------
    // ZOMBIE KILLS
    // --------------------------------------------------

    public void RegisterZombieKill()
    {
        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning(
                "[LevelProgressionManager] Zombie kill rejected."
            );

            return;
        }

        m_KillsThisLevel.Value++;

        Debug.Log(
            $"[LevelProgressionManager] " +
            $"Level {CurrentLevel}: " +
            $"{KillsThisLevel}/{KillTarget} zombie kills."
        );

        TryAdvanceLevel();
    }

    // --------------------------------------------------
    // BOSS REQUIREMENT
    // --------------------------------------------------

    public void SetBossKillRequirement(int bossCount)
    {
        if (!IsServer || !IsSpawned)
            return;

        m_BossesRequiredThisLevel = Mathf.Max(0, bossCount);
        m_BossesDefeatedThisLevel = 0;

        Debug.Log(
            $"[LevelProgressionManager] Level {CurrentLevel}: " +
            $"Boss requirement set to " +
            $"{m_BossesRequiredThisLevel}."
        );

        StateChanged?.Invoke();

        TryAdvanceLevel();
    }

    public void RegisterBossKill()
    {
        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning(
                "[LevelProgressionManager] Boss kill rejected."
            );

            return;
        }

        if (m_BossesDefeatedThisLevel >=
            m_BossesRequiredThisLevel)
        {
            Debug.LogWarning(
                "[LevelProgressionManager] No remaining boss " +
                "kill requirement."
            );

            return;
        }

        m_BossesDefeatedThisLevel++;

        Debug.Log(
            $"[LevelProgressionManager] " +
            $"Level {CurrentLevel}: " +
            $"{m_BossesDefeatedThisLevel}/" +
            $"{m_BossesRequiredThisLevel} bosses defeated."
        );

        StateChanged?.Invoke();

        TryAdvanceLevel();
    }

    // --------------------------------------------------
    // LEVEL ADVANCEMENT
    // --------------------------------------------------

    private void TryAdvanceLevel()
    {
        if (!IsServer || !IsSpawned)
            return;

        if (!CanAdvanceLevel)
            return;

        AdvanceLevel();
    }

    private void AdvanceLevel()
    {
        m_CurrentLevel.Value++;
        m_KillsThisLevel.Value = 0;

        m_BossesRequiredThisLevel = 0;
        m_BossesDefeatedThisLevel = 0;

        StateChanged?.Invoke();

        Debug.Log(
            $"Advanced to Level {CurrentLevel}! " +
            $"Next target: {KillTarget} zombie kills."
        );
    }
}
