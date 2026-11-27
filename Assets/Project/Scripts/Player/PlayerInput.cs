
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInput : MonoBehaviour
{
    public Vector2 MoveInput { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool DashPressed { get; private set; }

    private void Update()
    {
        ReadMovementInput();
        ReadSprintInput();
        ReadDashInput();
    }

    private void ReadMovementInput()
    {
        if (Keyboard.current == null)
        {
            MoveInput = Vector2.zero;
            return;
        }

        float horizontal = 0f;
        float vertical = 0f;

        if (Keyboard.current.aKey.isPressed)
            horizontal -= 1f;

        if (Keyboard.current.dKey.isPressed)
            horizontal += 1f;

        if (Keyboard.current.sKey.isPressed)
            vertical -= 1f;

        if (Keyboard.current.wKey.isPressed)
            vertical += 1f;

        MoveInput = Vector2.ClampMagnitude(
            new Vector2(horizontal, vertical),
            1f
        );
    }

    private void ReadSprintInput()
    {
        SprintHeld = Keyboard.current != null &&
                     Keyboard.current.leftShiftKey.isPressed;
    }

    private void ReadDashInput()
    {
        DashPressed = Mouse.current != null &&
                      Mouse.current.rightButton.wasPressedThisFrame;
    }
}
