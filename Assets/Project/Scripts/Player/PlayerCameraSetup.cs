using Unity.Netcode;
using UnityEngine;

public class PlayerCameraSetup : NetworkBehaviour
{
    public override void OnNetworkSpawn()
    {
        // Only set the camera for this client's own player.
        if (!IsOwner)
            return;

        PlayerCameraFollow cameraFollow =
            Camera.main.GetComponent<PlayerCameraFollow>();

        if (cameraFollow != null)
            cameraFollow.SetTarget(transform);
    }
}