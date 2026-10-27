using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class NetworkPlayerMovement : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float m_MoveSpeed = 5f;

    private CharacterController m_Controller;
    private Vector2 m_MoveInput;

    // Firing response
    private float m_FireResponseTimer;
    private float m_FireMovementMultiplier = 1f;

    public Vector2 MoveInput => m_MoveInput;

    public float MovementSpeedMultiplier =>
        m_FireMovementMultiplier;

    private void Awake()
    {
        m_Controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned)
            return;

        // Update firing response timer.
        if (m_FireResponseTimer > 0f)
        {
            m_FireResponseTimer -= Time.deltaTime;

            if (m_FireResponseTimer <= 0f)
            {
                m_FireResponseTimer = 0f;
                m_FireMovementMultiplier = 1f;
            }
        }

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

    private void FixedUpdate()
    {
        if (!IsOwner || !IsSpawned)
            return;

        Vector3 direction = new Vector3(
            m_MoveInput.x,
            0f,
            m_MoveInput.y
        );

        float currentMoveSpeed =
            m_MoveSpeed * m_FireMovementMultiplier;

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
