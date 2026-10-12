
using UnityEngine;

public class PlayerCameraFollow : MonoBehaviour
{
    [Header("Follow Settings")]
    [SerializeField]
    private Vector3 m_Offset =
        new Vector3(0f, 12f, -8f);

    [SerializeField] private float m_FollowSpeed = 10f;

    [Header("Camera Angle")]
    [SerializeField]
    private Vector3 m_CameraRotation =
        new Vector3(55f, 0f, 0f);

    private Transform m_Target;

    public void SetTarget(Transform target)
    {
        m_Target = target;
    }

    private void LateUpdate()
    {
        if (m_Target == null)
            return;

        Vector3 targetPosition = m_Target.position + m_Offset;

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            m_FollowSpeed * Time.deltaTime
        );

        transform.rotation = Quaternion.Euler(m_CameraRotation);
    }
}
