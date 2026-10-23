
using UnityEngine;

public class WorldHealthBarBillboard : MonoBehaviour
{
    [Header("Billboard Settings")]
    [SerializeField]
    private Vector3 m_RotationOffset =
        new Vector3(0f, 180f, 0f);

    private Camera m_LocalCamera;

    private void LateUpdate()
    {
        if (m_LocalCamera == null ||
            !m_LocalCamera.isActiveAndEnabled)
        {
            FindLocalCamera();
        }

        if (m_LocalCamera == null)
            return;

        Vector3 directionToCamera =
            m_LocalCamera.transform.position - transform.position;

        if (directionToCamera.sqrMagnitude < 0.001f)
            return;

        transform.rotation =
            Quaternion.LookRotation(
                directionToCamera,
                m_LocalCamera.transform.up
            ) * Quaternion.Euler(m_RotationOffset);
    }

    private void FindLocalCamera()
    {
        Camera[] cameras = FindObjectsByType<Camera>(
            FindObjectsSortMode.None
        );

        foreach (Camera candidate in cameras)
        {
            if (candidate.isActiveAndEnabled &&
                candidate.CompareTag("MainCamera"))
            {
                m_LocalCamera = candidate;
                return;
            }
        }
    }
}
