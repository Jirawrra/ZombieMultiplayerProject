
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(PlayerInput))]
[RequireComponent(typeof(PlayerMovementMotor))]
[RequireComponent(typeof(PlayerHealth))]
public class NetworkPlayerMovement : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovementConfig m_Config;

    [Header("Network Input")]
    [SerializeField, Min(1f)]
    private float m_InputSendRate = 30f;

    [Header("Prediction")]
    [SerializeField] private PlayerMovementPrediction m_Prediction;

    private float m_NextInputSendTime;

    private PlayerInput m_PlayerInput;
    private PlayerMovementMotor m_MovementMotor;
    private PlayerHealth m_PlayerHealth;

    private Vector2 m_ServerMoveInput;
    private bool m_ServerSprintHeld;

    private float m_FiringTimer;
    private float m_FiringSpeedMultiplier = 1f;

    private Vector3 m_ServerDashDirection;
    private float m_ServerDashTimer;
    private float m_PostDashFreezeTimer;

    private int m_ServerDashCharges;
    private float m_NextDashRechargeTime;

    private bool IsPlayerDead =>
        m_PlayerHealth != null && m_PlayerHealth.IsDead;

    public Vector2 MoveInput =>
        IsPlayerDead
            ? Vector2.zero
            : IsOwner ? m_PlayerInput.MoveInput : m_ServerMoveInput;

    public float BaseMoveSpeed =>
        m_Config != null ? m_Config.MoveSpeed : 1f;

    public float LocalMoveSpeed
    {
        get
        {
            if (IsPlayerDead ||
                m_Config == null ||
                m_PlayerInput == null)
            {
                return 0f;
            }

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
            if (IsPlayerDead || m_Config == null)
                return 1f;

            float multiplier = m_ServerSprintHeld
                ? m_Config.SprintMultiplier
                : 1f;

            if (m_FiringTimer > 0f)
                multiplier *= m_FiringSpeedMultiplier;

            return multiplier;
        }
    }

    private void Awake()
    {
        m_PlayerInput = GetComponent<PlayerInput>();
        m_MovementMotor = GetComponent<PlayerMovementMotor>();
        m_PlayerHealth = GetComponent<PlayerHealth>();

        if (m_Prediction == null)
            m_Prediction = GetComponent<PlayerMovementPrediction>();
    }

    public override void OnNetworkSpawn()
    {
        m_NextInputSendTime = 0f;

        ClearServerMovementState();

        if (IsServer && m_Config != null)
        {
            m_ServerDashCharges = m_Config.MaxDashCharges;
            m_NextDashRechargeTime = 0f;
        }

        m_PlayerHealth.DeathStateChanged += OnDeathStateChanged;

        if (IsPlayerDead && IsServer)
            StopServerMovement();
    }

    public override void OnNetworkDespawn()
    {
        if (m_PlayerHealth != null)
            m_PlayerHealth.DeathStateChanged -= OnDeathStateChanged;
    }

    private void Update()
    {
        if (!IsSpawned || m_Config == null)
            return;

        if (IsPlayerDead)
        {
            if (IsServer)
                StopServerMovement();

            return;
        }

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
        {
            RechargeDashCharges();
            SimulateMovement();
        }
    }

    private void OnDeathStateChanged(bool isDead)
    {
        if (isDead && IsServer)
            StopServerMovement();
    }

    #region Input

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    private void SubmitInputRpc(
        Vector2 moveInput,
        bool sprintHeld)
    {
        if (!IsServer || IsPlayerDead)
        {
            m_ServerMoveInput = Vector2.zero;
            m_ServerSprintHeld = false;
            return;
        }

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
        if (IsPlayerDead)
        {
            StopServerMovement();
            return;
        }

        if (m_ServerDashTimer > 0f)
        {
            float dashSpeed =
                m_Config.DashDistance / m_Config.DashDuration;

            m_MovementMotor.MoveWorldDirection(
                m_ServerDashDirection,
                dashSpeed,
                Time.deltaTime
            );

            m_ServerDashTimer -= Time.deltaTime;

            if (m_ServerDashTimer <= 0f)
            {
                m_ServerDashTimer = 0f;
                m_PostDashFreezeTimer =
                    m_Config.PostDashFreezeDuration;
            }

            return;
        }

        if (m_PostDashFreezeTimer > 0f)
        {
            m_MovementMotor.MoveWorldDirection(
                Vector3.zero,
                0f,
                Time.deltaTime
            );

            m_PostDashFreezeTimer -= Time.deltaTime;
            return;
        }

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

    private void StopServerMovement()
    {
        ClearServerMovementState();

        if (m_MovementMotor != null)
            m_MovementMotor.StopMovement();
    }

    private void ClearServerMovementState()
    {
        m_ServerMoveInput = Vector2.zero;
        m_ServerSprintHeld = false;

        m_ServerDashDirection = Vector3.zero;
        m_ServerDashTimer = 0f;
        m_PostDashFreezeTimer = 0f;

        m_FiringTimer = 0f;
        m_FiringSpeedMultiplier = 1f;
    }

    #endregion

    #region Dash

    public void RequestDash(Vector3 aimDirection)
    {
        if (!IsOwner ||
            !IsSpawned ||
            m_Config == null ||
            IsPlayerDead)
        {
            return;
        }

        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        RequestDashRpc(aimDirection.normalized);
    }

    [Rpc(SendTo.Server)]
    private void RequestDashRpc(Vector3 aimDirection)
    {
        if (!IsServer || m_Config == null || IsPlayerDead)
            return;

        if (m_ServerDashCharges <= 0)
            return;

        if (m_ServerDashTimer > 0f ||
            m_PostDashFreezeTimer > 0f)
        {
            return;
        }

        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        bool wasAtFullCharges =
            m_ServerDashCharges == m_Config.MaxDashCharges;

        m_ServerDashCharges--;

        if (wasAtFullCharges)
        {
            m_NextDashRechargeTime =
                Time.time + m_Config.DashRechargeTime;
        }

        m_ServerDashDirection = aimDirection.normalized;
        m_ServerDashTimer = m_Config.DashDuration;

        m_FiringTimer = 0f;
        m_FiringSpeedMultiplier = 1f;
    }

    private void RechargeDashCharges()
    {
        if (IsPlayerDead ||
            m_ServerDashCharges >= m_Config.MaxDashCharges ||
            Time.time < m_NextDashRechargeTime)
        {
            return;
        }

        m_ServerDashCharges++;

        if (m_ServerDashCharges < m_Config.MaxDashCharges)
        {
            m_NextDashRechargeTime =
                Time.time + m_Config.DashRechargeTime;
        }
        else
        {
            m_NextDashRechargeTime = 0f;
        }
    }

    #endregion

    #region Firing Response

    public void ApplyFiringMovementResponse(
        float duration,
        float speedMultiplier)
    {
        if (!IsOwner || !IsSpawned || IsPlayerDead)
            return;

        ApplyFiringResponseRpc(duration, speedMultiplier);
    }

    [Rpc(SendTo.Server)]
    private void ApplyFiringResponseRpc(
        float duration,
        float speedMultiplier)
    {
        if (!IsServer ||
            IsPlayerDead ||
            duration <= 0f ||
            m_ServerDashTimer > 0f)
        {
            return;
        }

        m_FiringTimer = Mathf.Max(
            m_FiringTimer,
            duration
        );

        m_FiringSpeedMultiplier = Mathf.Clamp01(
            speedMultiplier
        );
    }

    #endregion
}
