
using UnityEngine;

[CreateAssetMenu(
    fileName = "PlayerMovementConfig",
    menuName = "Game/Player/Movement Config"
)]
public class PlayerMovementConfig : ScriptableObject
{
    [Header("Movement")]
    [Min(0f)]
    public float MoveSpeed = 5f;

    [Header("Sprint")]
    [Min(1f)]
    public float SprintMultiplier = 1.5f;

    [Header("Dash")]
    [Min(0f)]
    public float DashSpeed = 14f;

    [Min(0f)]
    public float DashDistance = 5f;

    [Min(0.05f)]
    public float DashDuration = 0.2f;

    [Min(1)]
    public int MaxDashCharges = 2;

    [Min(0f)]
    public float DashRechargeTime = 1f;

    [Min(0f)]
    public float DashAimDistance = 100f;

    [Min(0f)]
    public float PostDashFreezeDuration = 0.12f;

    [Header("Firing Movement")]
    [Range(0f, 1f)]
    public float FiringMovementMultiplier = 0.7f;

    [Min(0f)]
    public float FiringResponseDuration = 0.2f;
}
