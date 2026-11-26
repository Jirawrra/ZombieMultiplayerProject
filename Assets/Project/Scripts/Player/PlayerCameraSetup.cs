
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkPlayerMovement))]
public class PlayerCameraSetup : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Transform m_VisualRoot;

    private NetworkPlayerMovement m_PlayerMovement;

    private void Awake()
    {
        m_PlayerMovement = GetComponent<NetworkPlayerMovement>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
            return;

        Camera mainCamera = Camera.main;

        if (mainCamera == null)
        {
            Debug.LogError("Player camera not found!", this);
            return;
        }

        PlayerCameraFollow cameraFollow =
            mainCamera.GetComponent<PlayerCameraFollow>();

        if (cameraFollow != null)
        {
            Transform followTarget = m_VisualRoot != null
                ? m_VisualRoot
                : transform;

            cameraFollow.SetTarget(followTarget);
        }

        m_PlayerMovement.SetPlayerCamera(mainCamera);
    }
}
