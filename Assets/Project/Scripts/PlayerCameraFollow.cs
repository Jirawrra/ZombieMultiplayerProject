
using UnityEngine;

[RequireComponent(typeof(CameraShake))]
public class PlayerCameraFollow : MonoBehaviour
{
    [Header("Follow Settings")]
    [SerializeField]
    private Vector3 m_Offset =
        new Vector3(0f, 12f, -8f);

    [SerializeField, Min(0f)] private float m_FollowSpeed = 10f;

    [Header("Camera Angle")]
    [SerializeField]
    private Vector3 m_CameraRotation =
        new Vector3(55f, 0f, 0f);

    private Transform m_Target;
    private CameraShake m_CameraShake;

    private Vector3 m_FollowPosition;
    private bool m_HasFollowPosition;

    private void Awake()
    {
        m_CameraShake = GetComponent<CameraShake>();

        transform.rotation = Quaternion.Euler(m_CameraRotation);
        m_FollowPosition = transform.position;
    }

    public void SetTarget(Transform target)
    {
        m_Target = target;

        if (m_Target == null)
        {
            m_HasFollowPosition = false;
            return;
        }

        // Initialize the follow position independently of shake.
        m_FollowPosition = m_Target.position + m_Offset;
        m_HasFollowPosition = true;
    }

    public void Shake(float amplitude, float duration, float frequency)
    {
        m_CameraShake?.Shake(amplitude, duration, frequency);
    }

    private void LateUpdate()
    {
        if (m_Target == null)
            return;

        Vector3 targetPosition = m_Target.position + m_Offset;

        if (!m_HasFollowPosition)
        {
            m_FollowPosition = targetPosition;
            m_HasFollowPosition = true;
        }
        else
        {
            m_FollowPosition = Vector3.Lerp(
                m_FollowPosition,
                targetPosition,
                m_FollowSpeed * Time.deltaTime
            );
        }

        transform.rotation = Quaternion.Euler(m_CameraRotation);

        Vector2 shakeOffset = m_CameraShake != null
            ? m_CameraShake.GetShakeOffset()
            : Vector2.zero;

        Vector3 worldShakeOffset =
            transform.right * shakeOffset.x +
            transform.up * shakeOffset.y;

        transform.position = m_FollowPosition + worldShakeOffset;
    }
}
