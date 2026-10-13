
using UnityEngine;

public class PlayerCameraFollow : MonoBehaviour
{
    [Header("Follow Settings")]
    [SerializeField] private Vector3 m_Offset =
        new Vector3(0f, 12f, -8f);

    [SerializeField] private float m_FollowSpeed = 10f;

    [Header("Camera Angle")]
    [SerializeField] private Vector3 m_CameraRotation =
        new Vector3(55f, 0f, 0f);


    private float m_ShakeAmplitude = 0f;
    private float m_ShakeDuration = 0f;
    private float m_ShakeFrequency = 30f;

    private Transform m_Target;

    private float m_ShakeElapsed;
    private float m_ShakeSeed;

    public void SetTarget(Transform target)
    {
        m_Target = target;
    }

    public void Shake(float amplitude, float duration, float frequency)
    {
        if (amplitude <= 0f || duration <= 0f)
            return;

        m_ShakeAmplitude = Mathf.Max(m_ShakeAmplitude, amplitude);
        m_ShakeDuration = Mathf.Max(m_ShakeDuration, duration);
        m_ShakeFrequency = Mathf.Max(m_ShakeFrequency, frequency);

        m_ShakeElapsed = 0f;
        m_ShakeSeed = Random.Range(0f, 1000f);
    }

    private void LateUpdate()
    {
        if (m_Target == null)
            return;

        Vector3 targetPosition = m_Target.position + m_Offset;

        Vector3 followPosition = Vector3.Lerp(
            transform.position,
            targetPosition,
            m_FollowSpeed * Time.deltaTime
        );

        Vector3 shakeOffset = CalculateShakeOffset();

        transform.position = followPosition + shakeOffset;

        transform.rotation = Quaternion.Euler(m_CameraRotation);
    }

    private Vector3 CalculateShakeOffset()
    {
        if (m_ShakeElapsed >= m_ShakeDuration ||
            m_ShakeDuration <= 0f ||
            m_ShakeAmplitude <= 0f)
        {
            return Vector3.zero;
        }

        m_ShakeElapsed += Time.deltaTime;

        float progress = Mathf.Clamp01(
            m_ShakeElapsed / m_ShakeDuration);

        // Smoothly fade the shake out.
        float strength = m_ShakeAmplitude *
            (1f - Mathf.SmoothStep(0f, 1f, progress));

        float time = m_ShakeElapsed * m_ShakeFrequency;

        float x = (Mathf.PerlinNoise(m_ShakeSeed, time) * 2f) - 1f;
        float y = (Mathf.PerlinNoise(time, m_ShakeSeed + 100f) * 2f) - 1f;

        // Apply shake in world-space horizontal and vertical axes.
        return new Vector3(x, y, 0f) * strength;
    }
}
