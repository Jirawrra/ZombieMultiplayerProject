
using UnityEngine;

public class WorldHealthBarFollower : MonoBehaviour
{
    [Header("Player Reference")]
    [SerializeField] private Transform m_VisualRoot;

    [Header("Position")]
    [SerializeField]
    private Vector3 m_HeadOffset = new Vector3(0f, 2.2f, 0f);

    private void LateUpdate()
    {
        if (m_VisualRoot == null)
            return;

        transform.position =
            m_VisualRoot.position + m_HeadOffset;
    }
}
