
using System;
using Unity.Netcode;
using UnityEngine;

public static class GunshotNoise
{
    public static event Action<Vector3, float> GunshotEmitted;

    public static void Emit(Vector3 position, float noiseRadius)
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsServer)
            return;

        if (noiseRadius <= 0f)
            return;

        GunshotEmitted?.Invoke(position, noiseRadius);
    }
}
