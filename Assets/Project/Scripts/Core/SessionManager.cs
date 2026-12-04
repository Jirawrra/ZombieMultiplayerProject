
using System;
using System.Collections;
using TMPro;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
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
    private bool m_IsReady;
    private bool m_IsConnecting;
    private bool m_IsMenuHidden;

    private Vector2 m_ShownPosition;
    private Vector2 m_HiddenPosition;
    private Coroutine m_MenuAnimation;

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

    public async void HostGame()
    {
        if (!m_IsReady || m_IsConnecting)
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

            ShowRoomCode(m_Session.Code);
            SetStatus("Room created. Share the code with your friends.");

            Debug.Log($"Join code: {m_Session.Code}");

            SetMenuVisible(false);
        }
        catch (Exception exception)
        {
            m_Session = null;
            Debug.LogException(exception);
            SetStatus("Could not create room. Check the Console.");
        }
        finally
        {
            m_IsConnecting = false;
            SetButtonsInteractable(m_IsReady);
        }
    }

    public async void JoinGame()
    {
        if (!m_IsReady || m_IsConnecting)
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
                    joinCode);

            ShowRoomCode(m_Session.Code);
            SetStatus("Successfully joined the room.");

            Debug.Log("Joined room: " + m_Session.Code);

            SetMenuVisible(false);
        }
        catch (Exception exception)
        {
            m_Session = null;
            Debug.LogException(exception);
            SetStatus("Could not join room. Check the code and Console.");
        }
        finally
        {
            m_IsConnecting = false;
            SetButtonsInteractable(m_IsReady);
        }
    }

    // --------------------------------------------------
    // RETURN TO LOBBY
    // --------------------------------------------------

    public async void ReturnToLobby()
    {
        if (m_IsConnecting)
            return;

        m_IsConnecting = true;
        SetButtonsInteractable(false);
        SetStatus("Leaving match...");

        try
        {
            if (m_Session != null)
            {
                await m_Session.LeaveAsync();
            }

            Debug.Log("[SessionManager] Successfully left the session.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetStatus("There was a problem leaving the session.");
        }
        finally
        {
            m_Session = null;

            ClearRoomCode();

            SetMenuVisible(true);

            m_IsConnecting = false;
            SetButtonsInteractable(m_IsReady);

            if (m_IsReady)
                SetStatus("You have returned to the lobby.");
        }
    }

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
