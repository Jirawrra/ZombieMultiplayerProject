
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class PlayerIndicator : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image m_HealthBarPanel;
    [SerializeField] private Image m_PlayerIndicator;

    [Header("Player Colors")]
    [SerializeField]
    private Color[] m_PlayerColors =
    {
        new Color(0.2f, 0.55f, 1f),  // Blue
        new Color(1f, 0.25f, 0.25f), // Red
        new Color(0.2f, 0.85f, 0.4f), // Green
        new Color(1f, 0.8f, 0.2f)     // Yellow
    };

    public override void OnNetworkSpawn()
    {
        ApplyPlayerColor();
    }

    private void ApplyPlayerColor()
    {
        if (m_PlayerColors == null ||
            m_PlayerColors.Length == 0)
        {
            return;
        }

        int colorIndex =
            (int)(OwnerClientId % (ulong)m_PlayerColors.Length);

        Color playerColor = m_PlayerColors[colorIndex];

        if (m_HealthBarPanel != null)
            m_HealthBarPanel.color = playerColor;

        if (m_PlayerIndicator != null)
            m_PlayerIndicator.color = playerColor;
    }
}
