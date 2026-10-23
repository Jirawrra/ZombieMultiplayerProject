
using UnityEngine;
using UnityEngine.UI;

public class WorldHealthBarDisplay : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image m_HealthFill;

    private PlayerHealth m_PlayerHealth;

    private void Awake()
    {
        m_PlayerHealth = GetComponentInParent<PlayerHealth>();
    }

    private void OnEnable()
    {
        if (m_PlayerHealth == null)
            m_PlayerHealth = GetComponentInParent<PlayerHealth>();

        if (m_PlayerHealth != null)
            m_PlayerHealth.HealthChanged += UpdateHealthBar;
    }

    private void Start()
    {
        if (m_PlayerHealth == null)
            return;

        UpdateHealthBar(
            m_PlayerHealth.CurrentHealth,
            m_PlayerHealth.MaxHealth
        );
    }

    private void OnDisable()
    {
        if (m_PlayerHealth != null)
            m_PlayerHealth.HealthChanged -= UpdateHealthBar;
    }

    private void UpdateHealthBar(int currentHealth, int maxHealth)
    {
        if (m_HealthFill == null || maxHealth <= 0)
            return;

        m_HealthFill.fillAmount =
            Mathf.Clamp01((float)currentHealth / maxHealth);
    }
}
