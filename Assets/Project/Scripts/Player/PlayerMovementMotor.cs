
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

        if (m_Controller.isGrounded && m_VerticalVelocity < 0f)
            m_VerticalVelocity = -2f;

        m_VerticalVelocity += Gravity * deltaTime;

        Vector3 velocity = moveDirection * moveSpeed;
        velocity.y = m_VerticalVelocity;

        m_Controller.Move(velocity * deltaTime);
    }
}
