
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class NetworkPlayerMovement : NetworkBehaviour
{
    [SerializeField] private float m_MoveSpeed = 5f;

    private CharacterController m_Controller;
    private Vector2 m_MoveInput;

    private void Awake()
    {
        m_Controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned)
        {
            return;
        }

        m_MoveInput = Vector2.zero;

        if (Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.wKey.isPressed) m_MoveInput.y += 1f;
        if (Keyboard.current.sKey.isPressed) m_MoveInput.y -= 1f;
        if (Keyboard.current.dKey.isPressed) m_MoveInput.x += 1f;
        if (Keyboard.current.aKey.isPressed) m_MoveInput.x -= 1f;

        m_MoveInput = Vector2.ClampMagnitude(m_MoveInput, 1f);
    }

    private void FixedUpdate()
    {
        if (!IsOwner || !IsSpawned)
        {
            return;
        }

        Vector3 direction = new Vector3(
            m_MoveInput.x,
            0f,
            m_MoveInput.y
        );

        m_Controller.Move(
            direction * m_MoveSpeed * Time.fixedDeltaTime
        );
    }
}
