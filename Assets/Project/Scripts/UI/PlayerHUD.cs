
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHUD : MonoBehaviour
{
    [Header("Gameplay HUD")]
    [SerializeField] private GameObject m_GameplayHUDRoot;
    private PlayerHealth m_PlayerHealth;

    [Header("Weapon UI")]
    [SerializeField] private TMP_Text m_WeaponNameText;
    [SerializeField] private TMP_Text m_AmmoText;
    [SerializeField] private Image m_WeaponIconImage;

    [Header("Player Stats")]
    [SerializeField] private TMP_Text m_ZombieKillsText;

    [Header("Match Progress")]
    [SerializeField] private TMP_Text m_LevelText;

    private PlayerWeaponManager m_WeaponManager;
    private PlayerKillTracker m_KillTracker;
    private LevelProgressionManager m_LevelProgression;

    private void OnEnable()
    {
        PlayerWeaponManager.LocalOwnerSpawned += OnLocalWeaponManagerSpawned;
        PlayerWeaponManager.LocalOwnerDespawned += OnLocalWeaponManagerDespawned;

        PlayerKillTracker.LocalOwnerSpawned += OnLocalKillTrackerSpawned;
        PlayerKillTracker.LocalOwnerDespawned += OnLocalKillTrackerDespawned;

        LevelProgressionManager.ManagerSpawned += OnLevelManagerSpawned;
        LevelProgressionManager.ManagerDespawned += OnLevelManagerDespawned;

        PlayerHealth.LocalOwnerSpawned += OnLocalPlayerSpawned;
        PlayerHealth.LocalOwnerDespawned += OnLocalPlayerDespawned;

        FindExistingReferences();
    }

    private void OnDisable()
    {
        PlayerWeaponManager.LocalOwnerSpawned -= OnLocalWeaponManagerSpawned;
        PlayerWeaponManager.LocalOwnerDespawned -= OnLocalWeaponManagerDespawned;

        PlayerKillTracker.LocalOwnerSpawned -= OnLocalKillTrackerSpawned;
        PlayerKillTracker.LocalOwnerDespawned -= OnLocalKillTrackerDespawned;

        LevelProgressionManager.ManagerSpawned -= OnLevelManagerSpawned;
        LevelProgressionManager.ManagerDespawned -= OnLevelManagerDespawned;

        PlayerHealth.LocalOwnerSpawned -= OnLocalPlayerSpawned;
        PlayerHealth.LocalOwnerDespawned -= OnLocalPlayerDespawned;

        UnbindWeaponManager();
        UnbindKillTracker();
        UnbindLevelProgression();
    }

    // --------------------------------------------------
    // INITIAL REFERENCES
    // --------------------------------------------------

    private void FindExistingReferences()
    {
        PlayerWeaponManager[] weaponManagers =
            FindObjectsByType<PlayerWeaponManager>(
                FindObjectsSortMode.None
            );

        foreach (PlayerWeaponManager manager in weaponManagers)
        {
            if (manager.IsSpawned && manager.IsOwner)
            {
                SetWeaponManager(manager);
                break;
            }
        }

        PlayerKillTracker[] killTrackers =
            FindObjectsByType<PlayerKillTracker>(
                FindObjectsSortMode.None
            );

        foreach (PlayerKillTracker tracker in killTrackers)
        {
            if (tracker.IsSpawned && tracker.IsOwner)
            {
                SetKillTracker(tracker);
                break;
            }
        }

        LevelProgressionManager progression =
            FindFirstObjectByType<LevelProgressionManager>();

        if (progression != null && progression.IsSpawned)
            SetLevelProgression(progression);
    }

    // --------------------------------------------------
    // WEAPON EVENTS
    // --------------------------------------------------

    private void OnLocalWeaponManagerSpawned(
        PlayerWeaponManager manager)
    {
        SetWeaponManager(manager);
    }

    private void OnLocalWeaponManagerDespawned(
        PlayerWeaponManager manager)
    {
        if (m_WeaponManager != manager)
            return;

        UnbindWeaponManager();
        ClearWeaponUI();
    }

    private void SetWeaponManager(PlayerWeaponManager manager)
    {
        if (m_WeaponManager == manager)
        {
            UpdateWeaponUI();
            return;
        }

        UnbindWeaponManager();

        m_WeaponManager = manager;
        m_WeaponManager.WeaponStateChanged += UpdateWeaponUI;

        UpdateWeaponUI();
    }

    private void UnbindWeaponManager()
    {
        if (m_WeaponManager == null)
            return;

        m_WeaponManager.WeaponStateChanged -= UpdateWeaponUI;
        m_WeaponManager = null;
    }

    private void UpdateWeaponUI()
    {
        if (m_WeaponManager == null ||
            !m_WeaponManager.IsSpawned)
        {
            ClearWeaponUI();
            return;
        }

        WeaponData weaponData =
            m_WeaponManager.EquippedWeaponData;

        if (weaponData == null)
        {
            if (m_WeaponNameText != null)
                m_WeaponNameText.text = "No Weapon";

            if (m_AmmoText != null)
                m_AmmoText.text = "--";

            if (m_WeaponIconImage != null)
            {
                m_WeaponIconImage.sprite = null;
                m_WeaponIconImage.enabled = false;
            }

            return;
        }

        if (m_WeaponNameText != null)
            m_WeaponNameText.text = weaponData.WeaponName;

        if (m_AmmoText != null)
        {
            m_AmmoText.text =
                $"{m_WeaponManager.EquippedAmmo} / " +
                $"{weaponData.MaxAmmo}";
        }

        if (m_WeaponIconImage != null)
        {
            m_WeaponIconImage.sprite = weaponData.WeaponIcon;
            m_WeaponIconImage.enabled =
                weaponData.WeaponIcon != null;
        }
    }

    private void ClearWeaponUI()
    {
        if (m_WeaponNameText != null)
            m_WeaponNameText.text = "No Weapon";

        if (m_AmmoText != null)
            m_AmmoText.text = "--";

        if (m_WeaponIconImage != null)
        {
            m_WeaponIconImage.sprite = null;
            m_WeaponIconImage.enabled = false;
        }
    }

    // --------------------------------------------------
    // PLAYER KILL EVENTS
    // --------------------------------------------------

    private void OnLocalKillTrackerSpawned(
        PlayerKillTracker tracker)
    {
        SetKillTracker(tracker);
    }

    private void OnLocalKillTrackerDespawned(
        PlayerKillTracker tracker)
    {
        if (m_KillTracker != tracker)
            return;

        UnbindKillTracker();
        UpdateKillsUI(0);
    }

    private void SetKillTracker(PlayerKillTracker tracker)
    {
        if (m_KillTracker == tracker)
        {
            UpdateKillsUI(tracker.TotalKills);
            return;
        }

        UnbindKillTracker();

        m_KillTracker = tracker;
        m_KillTracker.KillsChanged += UpdateKillsUI;

        UpdateKillsUI(m_KillTracker.TotalKills);
    }

    private void UnbindKillTracker()
    {
        if (m_KillTracker == null)
            return;

        m_KillTracker.KillsChanged -= UpdateKillsUI;
        m_KillTracker = null;
    }

    private void UpdateKillsUI(int kills)
    {
        if (m_ZombieKillsText != null)
            m_ZombieKillsText.text = $"KILLS: {kills}";
    }

    // --------------------------------------------------
    // LEVEL AND WAVE EVENTS
    // --------------------------------------------------

    private void OnLevelManagerSpawned(
        LevelProgressionManager manager)
    {
        SetLevelProgression(manager);
    }

    private void OnLevelManagerDespawned(
        LevelProgressionManager manager)
    {
        if (m_LevelProgression != manager)
            return;

        UnbindLevelProgression();
        ClearProgressUI();
    }

    private void SetLevelProgression(
        LevelProgressionManager manager)
    {
        if (m_LevelProgression == manager)
        {
            UpdateProgressUI();
            return;
        }

        UnbindLevelProgression();

        m_LevelProgression = manager;
        m_LevelProgression.StateChanged += UpdateProgressUI;

        UpdateProgressUI();
    }

    private void UnbindLevelProgression()
    {
        if (m_LevelProgression == null)
            return;

        m_LevelProgression.StateChanged -= UpdateProgressUI;
        m_LevelProgression = null;
    }

    private void UpdateProgressUI()
    {
        if (m_LevelProgression == null ||
            !m_LevelProgression.IsSpawned)
        {
            ClearProgressUI();
            return;
        }

        int level = m_LevelProgression.CurrentLevel;

        if (m_LevelText != null)
            m_LevelText.text = $"LEVEL {level}";
    }

    private void ClearProgressUI()
    {
        if (m_LevelText != null)
            m_LevelText.text = "LEVEL --";
    }

    private void OnLocalPlayerSpawned(PlayerHealth playerHealth)
    {
        if (m_PlayerHealth == playerHealth)
            return;

        if (m_PlayerHealth != null)
            m_PlayerHealth.DeathStateChanged -= OnPlayerDeathStateChanged;

        m_PlayerHealth = playerHealth;
        m_PlayerHealth.DeathStateChanged += OnPlayerDeathStateChanged;

        SetGameplayHUDVisible(!m_PlayerHealth.IsDead);
    }

    private void OnLocalPlayerDespawned(PlayerHealth playerHealth)
    {
        if (m_PlayerHealth != playerHealth)
            return;

        m_PlayerHealth.DeathStateChanged -= OnPlayerDeathStateChanged;
        m_PlayerHealth = null;
    }

    private void OnPlayerDeathStateChanged(bool isDead)
    {
        SetGameplayHUDVisible(!isDead);
    }

    private void SetGameplayHUDVisible(bool visible)
    {
        if (m_GameplayHUDRoot != null)
            m_GameplayHUDRoot.SetActive(visible);
    }
}
