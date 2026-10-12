
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class TracerEffect : MonoBehaviour
{
    [SerializeField] private float m_Lifetime = 0.07f;

    private LineRenderer m_Line;
    private float m_Elapsed;

    private void Awake()
    {
        m_Line = GetComponent<LineRenderer>();
        m_Line.useWorldSpace = true;
    }

    public void Initialize(
        Vector3 startPosition,
        Vector3 endPosition)
    {
        m_Line.positionCount = 2;
        m_Line.SetPosition(0, startPosition);
        m_Line.SetPosition(1, endPosition);

        m_Elapsed = 0f;
    }

    private void Update()
    {
        m_Elapsed += Time.deltaTime;

        if (m_Elapsed >= m_Lifetime)
            Destroy(gameObject);
    }
}
