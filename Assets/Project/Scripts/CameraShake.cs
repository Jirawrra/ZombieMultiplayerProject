
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    private float m_Amplitude;
    private float m_Duration;
    private float m_Frequency;
    private float m_Elapsed;
    private float m_Seed;

    public void Shake(float amplitude, float duration, float frequency)
    {
        if (amplitude <= 0f || duration <= 0f)
            return;

        // Replace the previous shake settings.
        m_Amplitude = amplitude;
        m_Duration = duration;
        m_Frequency = frequency;

        m_Elapsed = 0f;
        m_Seed = Random.Range(0f, 1000f);
    }

    public Vector2 GetShakeOffset()
    {
        if (m_Elapsed >= m_Duration ||
            m_Duration <= 0f ||
            m_Amplitude <= 0f)
        {
            ResetShake();
            return Vector2.zero;
        }

        m_Elapsed += Time.deltaTime;

        float progress = Mathf.Clamp01(m_Elapsed / m_Duration);
        float strength = m_Amplitude *
            (1f - Mathf.SmoothStep(0f, 1f, progress));

        float time = m_Elapsed * m_Frequency;

        float x = Mathf.PerlinNoise(m_Seed, time) * 2f - 1f;
        float y = Mathf.PerlinNoise(time, m_Seed + 100f) * 2f - 1f;

        return new Vector2(x, y) * strength;
    }

    private void ResetShake()
    {
        m_Amplitude = 0f;
        m_Duration = 0f;
        m_Elapsed = 0f;
    }

    private void OnDisable()
    {
        ResetShake();
    }
}
