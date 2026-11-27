
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkPlayerMovement))]
public class PlayerMovementPrediction : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Transform m_VisualRoot;
    [SerializeField] private NetworkPlayerMovement m_Movement;

    [Header("Prediction Settings")]
    [SerializeField, Min(0f)]
    private float m_MaxVisualLead = 0.35f;

    [SerializeField, Min(0f)]
    private float m_CorrectionSpeed = 5f;

    private Vector3 m_InitialLocalPosition;
    private Vector3 m_PreviousRootPosition;
    private Vector3 m_VisualOffset;

    private void Awake()
    {
        if (m_Movement == null)
            m_Movement = GetComponent<NetworkPlayerMovement>();

        if (m_VisualRoot == null)
            m_VisualRoot = transform.Find("VisualRoot");

        if (m_VisualRoot == null)
        {
            Debug.LogError(
                "VisualRoot child was not found on Player.",
                this
            );

            return;
        }

        m_InitialLocalPosition = m_VisualRoot.localPosition;
    }

    public override void OnNetworkSpawn()
    {
        if (m_VisualRoot == null)
            return;

        m_PreviousRootPosition = transform.position;
        m_VisualOffset = Vector3.zero;

        m_InitialLocalPosition = m_VisualRoot.localPosition;
    }

    private void LateUpdate()
    {
        if (!IsSpawned || !IsOwner)
            return;

        if (m_VisualRoot == null || m_Movement == null)
            return;

        UpdateVisualPrediction();
    }

    private void UpdateVisualPrediction()
    {
        float deltaTime = Time.deltaTime;

        if (deltaTime <= 0f)
            return;

        // Measure server-authoritative root movement.
        Vector3 rootPosition = transform.position;

        Vector3 rootDelta =
            rootPosition - m_PreviousRootPosition;

        m_PreviousRootPosition = rootPosition;

        rootDelta = Vector3.ProjectOnPlane(
            rootDelta,
            Vector3.up
        );

        // Remove movement already performed by the server.
        m_VisualOffset -= rootDelta;

        // Read local movement input.
        Vector2 input = m_Movement.MoveInput;

        Vector3 predictedDirection = new Vector3(
            input.x,
            0f,
            input.y
        );

        if (predictedDirection.sqrMagnitude > 1f)
            predictedDirection.Normalize();

        // Predict normal movement only.
        Vector3 predictedDelta =
            predictedDirection *
            m_Movement.LocalMoveSpeed *
            deltaTime;

        m_VisualOffset += predictedDelta;

        // Limit excessive visual lead.
        if (m_VisualOffset.magnitude > m_MaxVisualLead)
        {
            Vector3 correctedOffset = Vector3.ClampMagnitude(
                m_VisualOffset,
                m_MaxVisualLead
            );

            m_VisualOffset = Vector3.MoveTowards(
                m_VisualOffset,
                correctedOffset,
                m_CorrectionSpeed * deltaTime
            );
        }

        ApplyVisualOffset();
    }

    private void ApplyVisualOffset()
    {
        Vector3 localOffset =
            transform.InverseTransformVector(m_VisualOffset);

        m_VisualRoot.localPosition =
            m_InitialLocalPosition + localOffset;
    }

    public override void OnNetworkDespawn()
    {
        if (m_VisualRoot != null)
        {
            m_VisualRoot.localPosition =
                m_InitialLocalPosition;
        }

        m_VisualOffset = Vector3.zero;
    }
}
