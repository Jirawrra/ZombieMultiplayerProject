
using UnityEngine;

public class WorldHealthBarFollower : MonoBehaviour
{
    [Header("Player Reference")]
    [SerializeField] private Transform m_PlayerRoot;

    [Header("Position")]
    [SerializeField]
    private Vector3 m_HeadOffset =
        new Vector3(0f, 2.2f, 0f);

    private void LateUpdate()
    {
        if (m_PlayerRoot == null)
            return;

        // Follow world position, independent of player rotation.
        transform.position =
            m_PlayerRoot.position + m_HeadOffset;

        // Cancel the rotation inherited from the player.
        transform.rotation = Quaternion.identity;
    }
}
