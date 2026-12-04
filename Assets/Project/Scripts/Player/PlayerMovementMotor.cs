
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovementMotor : MonoBehaviour
{
    private CharacterController m_Controller;
    private float m_VerticalVelocity;

    private const float Gravity = -20f;

    private void Awake()
    {
        m_Controller = GetComponent<CharacterController>();
    }

    public void Move(
        Vector2 moveInput,
        float moveSpeed,
        float deltaTime)
    {
        Vector3 moveDirection = new Vector3(
            moveInput.x,
            0f,
            moveInput.y
        );

        if (moveDirection.sqrMagnitude > 1f)
            moveDirection.Normalize();

        MoveWorldDirection(
            moveDirection,
            moveSpeed,
            deltaTime
        );
    }

    public void MoveWorldDirection(
        Vector3 worldDirection,
        float moveSpeed,
        float deltaTime)
    {
        if (m_Controller == null || !m_Controller.enabled)
            return;

        worldDirection.y = 0f;

        if (worldDirection.sqrMagnitude > 1f)
            worldDirection.Normalize();

        if (m_Controller.isGrounded && m_VerticalVelocity < 0f)
            m_VerticalVelocity = -2f;

        m_VerticalVelocity += Gravity * deltaTime;

        Vector3 velocity = worldDirection * moveSpeed;
        velocity.y = m_VerticalVelocity;

        m_Controller.Move(velocity * deltaTime);
    }

    public void StopMovement()
    {
        m_VerticalVelocity = 0f;
    }
}
