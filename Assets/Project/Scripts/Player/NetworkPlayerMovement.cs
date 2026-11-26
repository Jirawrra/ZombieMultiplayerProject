
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(PlayerInput))]
[RequireComponent(typeof(PlayerMovementMotor))]
public class NetworkPlayerMovement : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovementConfig m_Config;

    [Header("Network Input")]
    [SerializeField, Min(1f)]
    private float m_InputSendRate = 30f;

    [Header("Network Aiming")]
    [SerializeField, Min(1f)]
    private float m_AimSendRate = 30f;

    [SerializeField, Min(0f)]
    private float m_MinAimAngle = 1.5f;

    private float m_NextAimSendTime;
    private Vector3 m_LastSentAimDirection;
    private bool m_HasSentAimDirection;

    private float m_NextInputSendTime;

    private PlayerInput m_PlayerInput;
    private PlayerMovementMotor m_MovementMotor;
    private Camera m_PlayerCamera;

    // Server-side input state.
    private Vector2 m_ServerMoveInput;
    private bool m_ServerSprintHeld;

    // Server-side movement state.
    private float m_FiringTimer;
    private float m_FiringSpeedMultiplier = 1f;

    public Vector2 MoveInput =>
        IsOwner ? m_PlayerInput.MoveInput : m_ServerMoveInput;

    public override void OnNetworkSpawn()
    {
        m_NextInputSendTime = 0f;
    }

    public float LocalMoveSpeed
    {
        get
        {
            if (m_Config == null || m_PlayerInput == null)
                return 0f;

            float speed = m_Config.MoveSpeed;

            if (m_PlayerInput.SprintHeld)
                speed *= m_Config.SprintMultiplier;

            return speed;
        }
    }


    public float MovementSpeedMultiplier
    {
        get
        {
            if (m_Config == null)
                return 1f;

            float multiplier = m_ServerSprintHeld
                ? m_Config.SprintMultiplier
                : 1f;

            if (m_FiringTimer > 0f)
                multiplier *= m_FiringSpeedMultiplier;

            return multiplier;
        }
    }

    #region Unity Lifecycle

    private void Awake()
    {
        m_PlayerInput = GetComponent<PlayerInput>();
        m_MovementMotor = GetComponent<PlayerMovementMotor>();
    }

    private void Update()
    {
        if (!IsSpawned || m_Config == null)
            return;

        if (IsOwner && Time.time >= m_NextInputSendTime)
        {
            float sendInterval = 1f / m_InputSendRate;

            m_NextInputSendTime = Time.time + sendInterval;

            SubmitInputRpc(
                m_PlayerInput.MoveInput,
                m_PlayerInput.SprintHeld
            );
        }

        if (IsServer)
            SimulateMovement();
    }

    #endregion

    #region Input

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    private void SubmitInputRpc(
        Vector2 moveInput,
        bool sprintHeld)
    {
        m_ServerMoveInput = Vector2.ClampMagnitude(
            moveInput,
            1f
        );

        m_ServerSprintHeld = sprintHeld;
    }

    #endregion

    #region Movement

    private void SimulateMovement()
    {
        float speed = m_Config.MoveSpeed;

        if (m_ServerSprintHeld)
            speed *= m_Config.SprintMultiplier;

        if (m_FiringTimer > 0f)
        {
            speed *= m_FiringSpeedMultiplier;
            m_FiringTimer -= Time.deltaTime;
        }
        else
        {
            m_FiringTimer = 0f;
            m_FiringSpeedMultiplier = 1f;
        }

        m_MovementMotor.Move(
            m_ServerMoveInput,
            speed,
            Time.deltaTime
        );
    }

    #endregion

    #region Aiming

    public void SetAimDirection(Vector3 aimDirection)
    {
        if (!IsOwner || !IsSpawned)
            return;

        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        aimDirection.Normalize();

        if (Time.time < m_NextAimSendTime)
            return;

        if (m_HasSentAimDirection)
        {
            float angleDifference = Vector3.Angle(
                m_LastSentAimDirection,
                aimDirection
            );

            if (angleDifference < m_MinAimAngle)
                return;
        }

        m_LastSentAimDirection = aimDirection;
        m_HasSentAimDirection = true;

        m_NextAimSendTime =
            Time.time + (1f / m_AimSendRate);

        SubmitAimDirectionRpc(aimDirection);
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    private void SubmitAimDirectionRpc(Vector3 aimDirection)
    {
        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(
            aimDirection.normalized
        );
    }

    #endregion

    #region Firing Response

    public void ApplyFiringMovementResponse(
        float duration,
        float speedMultiplier)
    {
        if (!IsOwner || !IsSpawned)
            return;

        ApplyFiringResponseRpc(
            duration,
            speedMultiplier
        );
    }

    [Rpc(SendTo.Server)]
    private void ApplyFiringResponseRpc(
        float duration,
        float speedMultiplier)
    {
        if (duration <= 0f)
            return;

        m_FiringTimer = Mathf.Max(
            m_FiringTimer,
            duration
        );

        m_FiringSpeedMultiplier = Mathf.Clamp01(
            speedMultiplier
        );
    }

    #endregion

    #region Camera

    public void SetPlayerCamera(Camera playerCamera)
    {
        if (!IsOwner)
            return;

        m_PlayerCamera = playerCamera;
    }

    #endregion
}
