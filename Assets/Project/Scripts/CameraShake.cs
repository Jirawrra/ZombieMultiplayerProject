
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    private Vector3 m_OriginalLocalPosition;
    private float m_Amplitude;
    private float m_Duration;
    private float m_Elapsed;
    private float m_Frequency;
    private float m_Seed;

    private void Awake()
    {
        m_OriginalLocalPosition = transform.localPosition;
    }

    public void Shake(float amplitude, float duration, float frequency)
    {
        if (amplitude <= 0f || duration <= 0f)
            return;

        // Keep the stronger shake when shots overlap.
        m_Amplitude = Mathf.Max(m_Amplitude, amplitude);
        m_Duration = Mathf.Max(m_Duration, duration);
        m_Frequency = Mathf.Max(m_Frequency, frequency);

        m_Elapsed = 0f;
        m_Seed = Random.Range(0f, 1000f);
    }

    private void LateUpdate()
    {
        if (m_Elapsed >= m_Duration)
        {
            transform.localPosition = m_OriginalLocalPosition;
            return;
        }

        m_Elapsed += Time.deltaTime;

        float progress = Mathf.Clamp01(m_Elapsed / m_Duration);
        float strength = m_Amplitude * (1f - progress);

        float time = Time.time * m_Frequency;

        float x = Mathf.PerlinNoise(m_Seed, time) * 2f - 1f;
        float y = Mathf.PerlinNoise(time, m_Seed + 100f) * 2f - 1f;

        transform.localPosition = m_OriginalLocalPosition
            + new Vector3(x, y, 0f) * strength;
    }

    private void OnDisable()
    {
        transform.localPosition = m_OriginalLocalPosition;
        m_Amplitude = 0f;
        m_Duration = 0f;
        m_Elapsed = 0f;
    }
}
