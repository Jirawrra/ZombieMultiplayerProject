
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerDeathUI : MonoBehaviour
{
    [Header("Death Screen")]
    [SerializeField] private GameObject m_DeathPanel;
    [SerializeField] private TMP_Text m_DeathMessageText;
    [SerializeField] private TMP_Text m_ScoreText;
    [SerializeField] private TMP_Text m_SpectatorText;
    [SerializeField] private TMP_Text m_ExitText;

    [Header("Spectator Buttons")]
    [SerializeField] private Button m_LeftButton;
    [SerializeField] private Button m_RightButton;

    [Header("References")]
    [SerializeField] private SessionManager m_SessionManager;

    private readonly List<PlayerHealth> m_LivingPlayers =
        new List<PlayerHealth>();

    private PlayerHealth m_LocalHealth;
    private PlayerKillTracker m_LocalKillTracker;
    private PlayerHealth m_CurrentTarget;

    private PlayerCameraFollow m_CameraFollow;
    private Coroutine m_InitializationRoutine;

    private bool m_IsDead;

    private void Awake()
    {
        if (m_DeathPanel != null)
            m_DeathPanel.SetActive(false);

        if (m_SessionManager == null)
            m_SessionManager = FindFirstObjectByType<SessionManager>();

        if (m_LeftButton != null)
            m_LeftButton.onClick.AddListener(SpectatePrevious);
        else
            Debug.LogError("[PlayerDeathUI] Left button is not assigned.");

        if (m_RightButton != null)
            m_RightButton.onClick.AddListener(SpectateNext);
        else
            Debug.LogError("[PlayerDeathUI] Right button is not assigned.");
    }

    private void OnEnable()
    {
        m_InitializationRoutine =
            StartCoroutine(InitializeLocalPlayer());
    }

    private void OnDisable()
    {
        if (m_InitializationRoutine != null)
        {
            StopCoroutine(m_InitializationRoutine);
            m_InitializationRoutine = null;
        }

        if (m_LocalHealth != null)
            m_LocalHealth.DeathStateChanged -= OnDeathStateChanged;
    }

    private void OnDestroy()
    {
        if (m_LeftButton != null)
            m_LeftButton.onClick.RemoveListener(SpectatePrevious);

        if (m_RightButton != null)
            m_RightButton.onClick.RemoveListener(SpectateNext);
    }

    // --------------------------------------------------
    // UPDATE
    // --------------------------------------------------

    private void Update()
    {
        if (!m_IsDead)
            return;

        // Stop spectator logic after network disconnection.
        if (!IsNetworkAvailable())
        {
            HandleNetworkUnavailable();
            return;
        }

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ReturnToLobby();
            return;
        }

        if (m_CurrentTarget == null || m_CurrentTarget.IsDead)
        {
            RefreshLivingPlayers();

            if (m_LivingPlayers.Count > 0)
            {
                SetSpectateTarget(m_LivingPlayers[0]);
            }
            else
            {
                SetNoLivingPlayers();
            }
        }
    }

    // --------------------------------------------------
    // NETWORK VALIDATION
    // --------------------------------------------------

    private bool IsNetworkAvailable()
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        return networkManager != null &&
               networkManager.IsListening &&
               networkManager.IsClient &&
               networkManager.SpawnManager != null;
    }

    private void HandleNetworkUnavailable()
    {
        Debug.Log(
            "[PlayerDeathUI] Network unavailable. Stopping spectator mode."
        );

        m_IsDead = false;
        m_CurrentTarget = null;
        m_LivingPlayers.Clear();

        UpdateArrowButtons();

        if (m_DeathPanel != null)
            m_DeathPanel.SetActive(false);
    }

    // --------------------------------------------------
    // INITIALIZATION
    // --------------------------------------------------

    private IEnumerator InitializeLocalPlayer()
    {
        while (NetworkManager.Singleton == null ||
               !NetworkManager.Singleton.IsClient ||
               NetworkManager.Singleton.LocalClient == null ||
               NetworkManager.Singleton.LocalClient.PlayerObject == null)
        {
            yield return null;
        }

        NetworkObject localObject =
            NetworkManager.Singleton.LocalClient.PlayerObject;

        m_LocalHealth =
            localObject.GetComponent<PlayerHealth>();

        m_LocalKillTracker =
            localObject.GetComponent<PlayerKillTracker>();

        if (m_LocalHealth == null)
        {
            Debug.LogError(
                "[PlayerDeathUI] PlayerHealth is missing."
            );

            m_InitializationRoutine = null;
            yield break;
        }

        Camera mainCamera = Camera.main;

        if (mainCamera != null)
        {
            m_CameraFollow =
                mainCamera.GetComponent<PlayerCameraFollow>();
        }

        m_LocalHealth.DeathStateChanged -= OnDeathStateChanged;
        m_LocalHealth.DeathStateChanged += OnDeathStateChanged;

        if (m_LocalHealth.IsDead)
            ShowDeathScreen();

        m_InitializationRoutine = null;

        Debug.Log("[PlayerDeathUI] Local player initialized.");
    }

    // --------------------------------------------------
    // DEATH SCREEN
    // --------------------------------------------------

    private void OnDeathStateChanged(bool isDead)
    {
        if (isDead)
        {
            ShowDeathScreen();
        }
    }

    private void ShowDeathScreen()
    {
        if (m_IsDead)
            return;

        if (!IsNetworkAvailable())
            return;

        m_IsDead = true;

        if (m_DeathPanel != null)
            m_DeathPanel.SetActive(true);

        if (m_DeathMessageText != null)
            m_DeathMessageText.text = "YOU DIED";

        if (m_ExitText != null)
            m_ExitText.text = "ESC TO EXIT";

        int score = m_LocalKillTracker != null
            ? m_LocalKillTracker.TotalKills
            : 0;

        if (m_ScoreText != null)
            m_ScoreText.text = $"SCORE: {score} KILLS";

        RefreshLivingPlayers();

        if (m_LivingPlayers.Count > 0)
        {
            SetSpectateTarget(m_LivingPlayers[0]);
        }
        else
        {
            SetNoLivingPlayers();
        }

        Debug.Log(
            $"[PlayerDeathUI] Death screen shown. Living teammates: {m_LivingPlayers.Count}"
        );
    }

    // --------------------------------------------------
    // SPECTATOR PLAYER LIST
    // --------------------------------------------------

    private void RefreshLivingPlayers()
    {
        m_LivingPlayers.Clear();

        if (!IsNetworkAvailable())
        {
            UpdateArrowButtons();
            return;
        }

        NetworkManager networkManager =
            NetworkManager.Singleton;

        foreach (NetworkObject networkObject in
                 networkManager.SpawnManager.SpawnedObjectsList)
        {
            if (networkObject == null)
                continue;

            PlayerHealth health =
                networkObject.GetComponent<PlayerHealth>();

            if (health == null ||
                !health.IsSpawned ||
                health.IsDead)
            {
                continue;
            }

            if (health.OwnerClientId ==
                networkManager.LocalClientId)
            {
                continue;
            }

            m_LivingPlayers.Add(health);
        }

        m_LivingPlayers.Sort(
            (a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId)
        );

        UpdateArrowButtons();
    }

    // --------------------------------------------------
    // SPECTATOR BUTTONS
    // --------------------------------------------------

    private void SpectateNext()
    {
        Debug.Log("[PlayerDeathUI] NEXT BUTTON CLICKED.");

        if (!m_IsDead || !IsNetworkAvailable())
            return;

        RefreshLivingPlayers();

        if (m_LivingPlayers.Count <= 1)
        {
            Debug.LogWarning(
                "[PlayerDeathUI] Cannot switch. Only one or zero living teammates."
            );

            return;
        }

        int currentIndex = m_LivingPlayers.IndexOf(m_CurrentTarget);

        int nextIndex = currentIndex < 0
            ? 0
            : (currentIndex + 1) % m_LivingPlayers.Count;

        SetSpectateTarget(m_LivingPlayers[nextIndex]);
    }

    private void SpectatePrevious()
    {
        Debug.Log("[PlayerDeathUI] PREVIOUS BUTTON CLICKED.");

        if (!m_IsDead || !IsNetworkAvailable())
            return;

        RefreshLivingPlayers();

        if (m_LivingPlayers.Count <= 1)
        {
            Debug.LogWarning(
                "[PlayerDeathUI] Cannot switch. Only one or zero living teammates."
            );

            return;
        }

        int currentIndex = m_LivingPlayers.IndexOf(m_CurrentTarget);

        int previousIndex = currentIndex < 0
            ? m_LivingPlayers.Count - 1
            : (currentIndex - 1 + m_LivingPlayers.Count)
              % m_LivingPlayers.Count;

        SetSpectateTarget(m_LivingPlayers[previousIndex]);
    }

    // --------------------------------------------------
    // CAMERA TARGET
    // --------------------------------------------------

    private void SetSpectateTarget(PlayerHealth target)
    {
        if (!IsNetworkAvailable())
            return;

        if (target == null || !target.IsSpawned || target.IsDead)
            return;

        m_CurrentTarget = target;

        if (m_CameraFollow == null)
        {
            Camera mainCamera = Camera.main;

            if (mainCamera != null)
            {
                m_CameraFollow =
                    mainCamera.GetComponent<PlayerCameraFollow>();
            }
        }

        if (m_CameraFollow != null)
        {
            m_CameraFollow.SetTarget(target.transform);
        }
        else
        {
            Debug.LogError(
                "[PlayerDeathUI] PlayerCameraFollow was not found on Main Camera."
            );
        }

        if (m_SpectatorText != null)
        {
            m_SpectatorText.text =
                $"PLAYER {target.OwnerClientId + 1}";
        }

        UpdateArrowButtons();

        Debug.Log(
            $"[PlayerDeathUI] Now spectating player {target.OwnerClientId}."
        );
    }

    private void SetNoLivingPlayers()
    {
        m_CurrentTarget = null;

        if (m_SpectatorText != null)
            m_SpectatorText.text = "NO LIVING PLAYERS";

        UpdateArrowButtons();
    }

    private void UpdateArrowButtons()
    {
        bool canSwitch =
            m_IsDead &&
            IsNetworkAvailable() &&
            m_LivingPlayers.Count > 1;

        if (m_LeftButton != null)
            m_LeftButton.interactable = canSwitch;

        if (m_RightButton != null)
            m_RightButton.interactable = canSwitch;
    }

    // --------------------------------------------------
    // RETURN TO LOBBY
    // --------------------------------------------------

    private void ReturnToLobby()
    {
        if (m_SessionManager == null)
        {
            Debug.LogError(
                "[PlayerDeathUI] SessionManager not found."
            );

            return;
        }

        // Hide spectator UI while leaving.
        if (m_DeathPanel != null)
            m_DeathPanel.SetActive(false);

        m_IsDead = false;
        m_CurrentTarget = null;
        m_LivingPlayers.Clear();

        UpdateArrowButtons();

        m_SessionManager.ReturnToLobby();
    }
}
