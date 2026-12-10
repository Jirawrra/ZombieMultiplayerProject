
using System;
using System.Collections;
using TMPro;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

public class SessionManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Button m_HostButton;
    [SerializeField] private Button m_JoinButton;
    [SerializeField] private TMP_InputField m_JoinCodeInput;
    [SerializeField] private TMP_Text m_StatusText;

    [Header("Room Code Texts")]
    [SerializeField] private TMP_Text m_MenuRoomCodeText;
    [SerializeField] private TMP_Text m_HudRoomCodeText;

    [Header("Menu Animation")]
    [SerializeField] private RectTransform m_MenuPanel;
    [SerializeField] private float m_MenuSlideDuration = 0.35f;

    private ISession m_Session;
    private NetworkManager m_ObservedNetworkManager;

    private bool m_IsReady;
    private bool m_IsConnecting;
    private bool m_IsMenuHidden;
    private bool m_IsLeavingLocally;

    private Vector2 m_ShownPosition;
    private Vector2 m_HiddenPosition;
    private Coroutine m_MenuAnimation;

    public bool IsHost =>
        m_Session != null && m_Session.IsHost;

    public bool IsInSession =>
        m_Session != null;

    private async void Start()
    {
        if (m_MenuPanel != null)
            m_ShownPosition = m_MenuPanel.anchoredPosition;

        CalculateHiddenPosition();

        if (m_MenuRoomCodeText != null)
            m_MenuRoomCodeText.gameObject.SetActive(false);

        if (m_HudRoomCodeText != null)
            m_HudRoomCodeText.gameObject.SetActive(false);

        SetButtonsInteractable(false);
        SetStatus("Initializing online services...");

        try
        {
            await UnityServices.InitializeAsync();
            await AuthenticationService.Instance.SignInAnonymouslyAsync();

            m_IsReady = true;
            SetButtonsInteractable(true);
            SetStatus("Ready to play.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetStatus("Online initialization failed. Check the Console.");
        }
    }

    private void OnDestroy()
    {
        UnsubscribeFromSessionEvents();
        UnsubscribeFromNetworkEvents();
    }

    // --------------------------------------------------
    // HOST GAME
    // --------------------------------------------------

    public async void HostGame()
    {
        if (!m_IsReady || m_IsConnecting || m_Session != null)
            return;

        m_IsConnecting = true;
        SetButtonsInteractable(false);
        SetStatus("Creating room...");

        try
        {
            var options = new SessionOptions
            {
                MaxPlayers = 4
            }.WithRelayNetwork();

            m_Session =
                await MultiplayerService.Instance.CreateSessionAsync(options);

            SubscribeToSessionEvents();
            SubscribeToNetworkEvents();

            ShowRoomCode(m_Session.Code);
            SetStatus("Room created. Share the code with your friends.");

            Debug.Log($"[SessionManager] Hosted room: {m_Session.Code}");

            SetMenuVisible(false);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);

            UnsubscribeFromSessionEvents();
            UnsubscribeFromNetworkEvents();

            m_Session = null;
            SetStatus("Could not create room. Check the Console.");
        }
        finally
        {
            m_IsConnecting = false;
            SetButtonsInteractable(m_IsReady);
        }
    }

    // --------------------------------------------------
    // JOIN GAME
    // --------------------------------------------------

    public async void JoinGame()
    {
        if (!m_IsReady || m_IsConnecting || m_Session != null)
            return;

        string joinCode = m_JoinCodeInput != null
            ? m_JoinCodeInput.text.Trim().ToUpperInvariant()
            : string.Empty;

        if (string.IsNullOrWhiteSpace(joinCode))
        {
            SetStatus("Enter a join code first.");
            return;
        }

        m_IsConnecting = true;
        SetButtonsInteractable(false);
        SetStatus("Joining room...");

        try
        {
            m_Session =
                await MultiplayerService.Instance.JoinSessionByCodeAsync(
                    joinCode
                );

            SubscribeToSessionEvents();
            SubscribeToNetworkEvents();

            ShowRoomCode(m_Session.Code);
            SetStatus("Successfully joined the room.");

            Debug.Log("[SessionManager] Joined room: " + m_Session.Code);

            SetMenuVisible(false);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);

            UnsubscribeFromSessionEvents();
            UnsubscribeFromNetworkEvents();

            m_Session = null;
            SetStatus("Could not join room. Check the code and Console.");
        }
        finally
        {
            m_IsConnecting = false;
            SetButtonsInteractable(m_IsReady);
        }
    }

    // --------------------------------------------------
    // LEAVE MATCH
    // --------------------------------------------------

    // Call this after the player confirms the leave prompt.
    public async void ReturnToLobby()
    {
        if (m_IsConnecting || m_IsLeavingLocally)
            return;

        m_IsConnecting = true;
        m_IsLeavingLocally = true;

        SetButtonsInteractable(false);

        bool wasHost = IsHost;

        SetStatus(wasHost
            ? "Ending match..."
            : "Leaving match...");

        try
        {
            if (m_Session != null)
            {
                if (wasHost)
                {
                    // Delete the session so another player
                    // cannot become the new session host.
                    await m_Session.AsHost().DeleteAsync();

                    Debug.Log(
                        "[SessionManager] Host deleted the session."
                    );
                }
                else
                {
                    // A client leaves without ending the match.
                    await m_Session.LeaveAsync();

                    Debug.Log(
                        "[SessionManager] Client left the session."
                    );
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);

            // If host deletion fails, still attempt to leave.
            // Other clients will also monitor their network
            // connection for unexpected disconnections.
            if (wasHost && m_Session != null)
            {
                try
                {
                    await m_Session.LeaveAsync();
                }
                catch (Exception leaveException)
                {
                    Debug.LogException(leaveException);
                }
            }
        }

        CompleteReturnToLobby(
            wasHost
                ? "You ended the match."
                : "You have returned to the lobby."
        );
    }

    // --------------------------------------------------
    // SESSION EVENTS
    // --------------------------------------------------

    private void SubscribeToSessionEvents()
    {
        UnsubscribeFromSessionEvents();

        if (m_Session == null)
            return;

        m_Session.Deleted += OnSessionDeleted;
        m_Session.StateChanged += OnSessionStateChanged;
    }

    private void UnsubscribeFromSessionEvents()
    {
        if (m_Session == null)
            return;

        m_Session.Deleted -= OnSessionDeleted;
        m_Session.StateChanged -= OnSessionStateChanged;
    }

    private void OnSessionDeleted()
    {
        if (m_IsLeavingLocally)
            return;

        Debug.LogWarning(
            "[SessionManager] The session was deleted."
        );

        HandleUnexpectedMatchEnd(
            "The host has ended the match."
        );
    }

    private void OnSessionStateChanged(SessionState newState)
    {
        Debug.Log(
            "[SessionManager] Session state: " + newState
        );

        if (newState == SessionState.Disconnected &&
            !m_IsLeavingLocally &&
            !m_IsConnecting)
        {
            HandleUnexpectedMatchEnd(
                "You have been disconnected from the session."
            );
        }
    }

    // --------------------------------------------------
    // NETWORK DISCONNECT EVENTS
    // --------------------------------------------------

    private void SubscribeToNetworkEvents()
    {
        UnsubscribeFromNetworkEvents();

        m_ObservedNetworkManager = NetworkManager.Singleton;

        if (m_ObservedNetworkManager == null)
        {
            Debug.LogWarning(
                "[SessionManager] NetworkManager was not found."
            );
            return;
        }

        m_ObservedNetworkManager.OnClientDisconnectCallback +=
            OnClientDisconnected;
    }

    private void UnsubscribeFromNetworkEvents()
    {
        if (m_ObservedNetworkManager == null)
            return;

        m_ObservedNetworkManager.OnClientDisconnectCallback -=
            OnClientDisconnected;

        m_ObservedNetworkManager = null;
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (m_IsLeavingLocally || m_IsConnecting)
            return;

        if (m_ObservedNetworkManager == null)
            return;

        // Only react when our own client gets disconnected.
        // Ignore other players disconnecting from the host.
        if (clientId != m_ObservedNetworkManager.LocalClientId)
            return;

        Debug.LogWarning(
            "[SessionManager] Local client disconnected unexpectedly."
        );

        HandleUnexpectedMatchEnd(
            "Connection to the host was lost."
        );
    }

    // --------------------------------------------------
    // UNEXPECTED MATCH END
    // --------------------------------------------------

    private async void HandleUnexpectedMatchEnd(string message)
    {
        if (m_IsConnecting || m_IsLeavingLocally)
            return;

        m_IsConnecting = true;
        m_IsLeavingLocally = true;

        SetButtonsInteractable(false);
        SetStatus(message);

        try
        {
            // Clean up this client's session membership.
            if (m_Session != null &&
                m_Session.State == SessionState.Connected)
            {
                await m_Session.LeaveAsync();
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                "[SessionManager] Session cleanup: " +
                exception.Message
            );
        }

        CompleteReturnToLobby(message);
    }

    // --------------------------------------------------
    // RETURN TO MENU CLEANUP
    // --------------------------------------------------

    private void CompleteReturnToLobby(string statusMessage)
    {
        UnsubscribeFromSessionEvents();
        UnsubscribeFromNetworkEvents();

        m_Session = null;

        ClearRoomCode();
        SetMenuVisible(true);

        m_IsConnecting = false;
        m_IsLeavingLocally = false;

        SetButtonsInteractable(m_IsReady);
        SetStatus(statusMessage);

        Debug.Log("[SessionManager] Returned to main menu.");
    }

    // --------------------------------------------------
    // ROOM CODE UI
    // --------------------------------------------------

    private void ShowRoomCode(string code)
    {
        if (m_MenuRoomCodeText != null)
        {
            m_MenuRoomCodeText.text = code;
            m_MenuRoomCodeText.gameObject.SetActive(true);
        }

        if (m_HudRoomCodeText != null)
        {
            m_HudRoomCodeText.text = "Room Code: " + code;
            m_HudRoomCodeText.gameObject.SetActive(true);
        }
    }

    private void ClearRoomCode()
    {
        if (m_MenuRoomCodeText != null)
        {
            m_MenuRoomCodeText.text = string.Empty;
            m_MenuRoomCodeText.gameObject.SetActive(false);
        }

        if (m_HudRoomCodeText != null)
        {
            m_HudRoomCodeText.text = string.Empty;
            m_HudRoomCodeText.gameObject.SetActive(false);
        }

        if (m_JoinCodeInput != null)
            m_JoinCodeInput.text = string.Empty;
    }

    // --------------------------------------------------
    // MENU ANIMATION
    // --------------------------------------------------

    private void SetMenuVisible(bool visible)
    {
        if (m_MenuPanel == null)
            return;

        m_IsMenuHidden = !visible;

        if (m_MenuAnimation != null)
            StopCoroutine(m_MenuAnimation);

        Vector2 targetPosition = visible
            ? m_ShownPosition
            : m_HiddenPosition;

        m_MenuAnimation = StartCoroutine(
            AnimateMenu(targetPosition)
        );
    }

    private IEnumerator AnimateMenu(Vector2 targetPosition)
    {
        Vector2 startPosition = m_MenuPanel.anchoredPosition;
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, m_MenuSlideDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            m_MenuPanel.anchoredPosition = Vector2.Lerp(
                startPosition,
                targetPosition,
                easedProgress
            );

            yield return null;
        }

        m_MenuPanel.anchoredPosition = targetPosition;
        m_MenuAnimation = null;
    }

    private void CalculateHiddenPosition()
    {
        if (m_MenuPanel == null)
            return;

        Canvas canvas = m_MenuPanel.GetComponentInParent<Canvas>();

        float canvasWidth = canvas != null
            ? canvas.rootCanvas.GetComponent<RectTransform>().rect.width
            : Screen.width;

        float slideDistance =
            canvasWidth + m_MenuPanel.rect.width + 50f;

        m_HiddenPosition =
            m_ShownPosition + Vector2.right * slideDistance;
    }

    // --------------------------------------------------
    // GENERAL UI
    // --------------------------------------------------

    private void SetStatus(string message)
    {
        if (m_StatusText != null)
            m_StatusText.text = message;
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (m_HostButton != null)
            m_HostButton.interactable = interactable;

        if (m_JoinButton != null)
            m_JoinButton.interactable = interactable;
    }
}
