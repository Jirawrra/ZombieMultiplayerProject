
using UnityEngine;
using UnityEngine.InputSystem;

public class CrosshairController : MonoBehaviour
{
    [SerializeField] private RectTransform m_Crosshair;

    private void Update()
    {
        if (Mouse.current == null || m_Crosshair == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        if (float.IsNaN(mousePosition.x) ||
            float.IsNaN(mousePosition.y) ||
            float.IsInfinity(mousePosition.x) ||
            float.IsInfinity(mousePosition.y))
        {
            return;
        }

        m_Crosshair.position = mousePosition;
    }
}
