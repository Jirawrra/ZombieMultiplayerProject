
using Unity.Netcode;
using UnityEngine;

public class PlayerCameraSetup : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Transform m_CameraTarget;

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

        if (cameraFollow == null)
        {
            Debug.LogWarning(
                "PlayerCameraFollow component not found.",
                mainCamera
            );
            return;
        }

        Transform followTarget = m_CameraTarget != null
            ? m_CameraTarget
            : transform;

        cameraFollow.SetTarget(followTarget);
    }
}
