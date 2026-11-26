
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkPlayerMovement))]
public class PlayerCameraSetup : NetworkBehaviour
{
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
            cameraFollow.SetTarget(transform);

        m_PlayerMovement.SetPlayerCamera(mainCamera);
    }
}
