// using UnityEngine;
// using UnityEngine.UI;

// public class WorldHealthBar : MonoBehaviour
// {
//     [Header("UI References")]
//     [SerializeField] private Image m_HealthFill;
//     [SerializeField] private Transform m_BarVisual;

//     [Header("Position")]
//     [SerializeField]
//     private Vector3 m_HeadOffset =
//         new Vector3(0f, 2.2f, 0f);

//     private PlayerHealth m_PlayerHealth;
//     private Transform m_PlayerRoot;
//     private Camera m_LocalCamera;

//     private void Awake()
//     {
//         m_PlayerHealth = GetComponentInParent<PlayerHealth>();
//         m_PlayerRoot = transform.parent;

//         if (m_PlayerRoot == null)
//         {
//             Debug.LogError(
//                 "HealthBar must be a child of VisualRoot.",
//                 this
//             );
//         }

//         if (m_BarVisual == null)
//             m_BarVisual = transform;
//     }

//     private void OnEnable()
//     {
//         if (m_PlayerHealth == null)
//             m_PlayerHealth = GetComponentInParent<PlayerHealth>();

//         if (m_PlayerHealth != null)
//             m_PlayerHealth.HealthChanged += UpdateHealthBar;
//     }

//     private void Start()
//     {
//         FindLocalCamera();

//         if (m_PlayerHealth != null)
//         {
//             UpdateHealthBar(
//                 m_PlayerHealth.CurrentHealth,
//                 m_PlayerHealth.MaxHealth
//             );
//         }

//     }

//     private void OnDisable()
//     {
//         if (m_PlayerHealth != null)
//             m_PlayerHealth.HealthChanged -= UpdateHealthBar;
//     }


//     private void LateUpdate()
//     {
//         // Follow the player's position, not its rotation.
//         if (m_PlayerRoot != null)
//         {
//             transform.position =
//                 m_PlayerRoot.position + m_HeadOffset;
//         }

//         if (m_LocalCamera == null ||
//             !m_LocalCamera.isActiveAndEnabled)
//         {
//             FindLocalCamera();
//         }

//         if (m_LocalCamera == null || m_BarVisual == null)
//             return;

//         // Face the camera.
//         Vector3 directionToCamera =
//             m_LocalCamera.transform.position - m_BarVisual.position;

//         if (directionToCamera.sqrMagnitude > 0.001f)
//         {
//             m_BarVisual.rotation =
//                 Quaternion.LookRotation(
//                     directionToCamera,
//                     m_LocalCamera.transform.up
//                 ) * Quaternion.Euler(0f, 180f, 0f);
//         }
//     }


//     private void FindLocalCamera()
//     {
//         Camera[] cameras = FindObjectsByType<Camera>(
//             FindObjectsSortMode.None);

//         foreach (Camera candidate in cameras)
//         {
//             if (candidate.isActiveAndEnabled &&
//                 candidate.CompareTag("MainCamera"))
//             {
//                 m_LocalCamera = candidate;
//                 return;
//             }
//         }
//     }

//     private void UpdateHealthBar(int currentHealth, int maxHealth)
//     {
//         if (m_HealthFill == null || maxHealth <= 0)
//             return;

//         m_HealthFill.fillAmount =
//             Mathf.Clamp01((float)currentHealth / maxHealth);
//         Debug.Log($"Health bar received: {currentHealth}/{maxHealth}");
//     }
// }