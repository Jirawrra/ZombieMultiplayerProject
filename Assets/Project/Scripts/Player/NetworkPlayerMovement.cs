
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class NetworkPlayerMovement : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float m_MoveSpeed = 5f;

    [Header("Sprint")]
    [SerializeField] private float m_SprintMultiplier = 1.5f;

    [Header("Dash")]
    [SerializeField] private float m_DashSpeed = 14f;
    [SerializeField] private float m_DashDuration = 0.2f;
    [SerializeField] private float m_DashCooldown = 1f;

    [Header("Dash Aim")]
    [SerializeField] private LayerMask m_GroundLayer;
    [SerializeField] private float m_DashAimDistance = 100f;

    private CharacterController m_Controller;
    private Camera m_PlayerCamera;

    private Vector2 m_MoveInput;
    private Vector3 m_DashDirection;

    private float m_DashTimer;
    private float m_DashCooldownTimer;

    private float m_FireResponseTimer;
    private float m_FireMovementMultiplier = 1f;

    private bool m_IsSprinting;

    public Vector2 MoveInput => m_MoveInput;

    public float MovementSpeedMultiplier =>
        m_FireMovementMultiplier;

    private bool IsDashing => m_DashTimer > 0f;

    private void Awake()
    {
        m_Controller = GetComponent<CharacterController>();
    }

    public void SetPlayerCamera(Camera playerCamera)
    {
        if (!IsOwner)
            return;

        m_PlayerCamera = playerCamera;
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned)
            return;

        UpdateTimers();
        ReadMovementInput();
        ReadSprintInput();
        ReadDashInput();
    }

    private void UpdateTimers()
    {
        // Firing response
        if (m_FireResponseTimer > 0f)
        {
            m_FireResponseTimer -= Time.deltaTime;

            if (m_FireResponseTimer <= 0f)
            {
                m_FireResponseTimer = 0f;
                m_FireMovementMultiplier = 1f;
            }
        }

        // Dash duration
        if (m_DashTimer > 0f)
            m_DashTimer -= Time.deltaTime;

        // Dash cooldown
        if (m_DashCooldownTimer > 0f)
            m_DashCooldownTimer -= Time.deltaTime;
    }

    private void ReadMovementInput()
    {
        m_MoveInput = Vector2.zero;

        if (Keyboard.current == null)
            return;

        if (Keyboard.current.wKey.isPressed)
            m_MoveInput.y += 1f;

        if (Keyboard.current.sKey.isPressed)
            m_MoveInput.y -= 1f;

        if (Keyboard.current.dKey.isPressed)
            m_MoveInput.x += 1f;

        if (Keyboard.current.aKey.isPressed)
            m_MoveInput.x -= 1f;

        m_MoveInput = Vector2.ClampMagnitude(
            m_MoveInput,
            1f
        );
    }

    private void ReadSprintInput()
    {
        if (Keyboard.current == null)
        {
            m_IsSprinting = false;
            return;
        }

        m_IsSprinting =
            Keyboard.current.leftShiftKey.isPressed ||
            Keyboard.current.rightShiftKey.isPressed;
    }

    private void ReadDashInput()
    {
        if (Mouse.current == null)
            return;

        if (!Mouse.current.rightButton.wasPressedThisFrame)
            return;

        if (IsDashing || m_DashCooldownTimer > 0f)
            return;

        StartDash();
    }

    private bool TryGetDashDirection(out Vector3 direction)
    {
        direction = Vector3.zero;

        if (m_PlayerCamera == null || Mouse.current == null)
            return false;

        Ray ray = m_PlayerCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            m_DashAimDistance,
            m_GroundLayer))
        {
            return false;
        }

        Vector3 targetDirection =
            hit.point - transform.position;

        targetDirection.y = 0f;

        if (targetDirection.sqrMagnitude < 0.01f)
            return false;

        direction = targetDirection.normalized;

        return true;
    }

    private void StartDash()
    {
        if (!TryGetDashDirection(out Vector3 direction))
            return;

        m_DashDirection = direction;

        m_DashTimer = m_DashDuration;
        m_DashCooldownTimer = m_DashCooldown;
    }

    private void FixedUpdate()
    {
        if (!IsOwner || !IsSpawned)
            return;

        // Dash overrides normal movement.
        if (IsDashing)
        {
            m_Controller.Move(
                m_DashDirection *
                m_DashSpeed *
                Time.fixedDeltaTime
            );

            return;
        }

        Vector3 direction = new Vector3(
            m_MoveInput.x,
            0f,
            m_MoveInput.y
        );

        float sprintMultiplier =
            m_IsSprinting ? m_SprintMultiplier : 1f;

        float currentMoveSpeed =
            m_MoveSpeed *
            sprintMultiplier *
            m_FireMovementMultiplier;

        m_Controller.Move(
            direction *
            currentMoveSpeed *
            Time.fixedDeltaTime
        );
    }

    public void ApplyFiringMovementResponse(
        float duration,
        float speedMultiplier)
    {
        if (!IsOwner || !IsSpawned)
            return;

        m_FireResponseTimer = Mathf.Max(
            m_FireResponseTimer,
            duration
        );

        m_FireMovementMultiplier =
            Mathf.Clamp01(speedMultiplier);
    }
}
