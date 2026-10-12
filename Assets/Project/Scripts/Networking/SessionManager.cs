
using System;
using System.Threading.Tasks;
using TMPro;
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
    [SerializeField] private TMP_Text m_JoinCodeText;

    private ISession m_Session;
    private bool m_IsReady;
    private bool m_IsConnecting;

    private async void Start()
    {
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

            if (m_JoinCodeText != null)
                m_JoinCodeText.text = m_Session.Code;

            SetStatus("Room created. Share the code with your friends.");
            Debug.Log($"Room created. Join code: {m_Session.Code}");
        }
        catch (Exception exception)
        {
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

            SetStatus("Successfully joined the room.");
            Debug.Log("Joined room: " + joinCode);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetStatus("Could not join room. Check the code and Console.");
        }
        finally
        {
            m_IsConnecting = false;
            SetButtonsInteractable(m_IsReady);
        }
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
