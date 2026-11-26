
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

    [SerializeField, Min(1f)]
    private float m_PredictionAcceleration = 80f;

    private Vector3 m_PredictedVelocity;

    [SerializeField, Min(0f)]
    private float m_CorrectionSpeed = 3f;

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
        m_PreviousRootPosition = transform.position;
        m_VisualOffset = Vector3.zero;
        m_PredictedVelocity = Vector3.zero;

        if (m_VisualRoot != null)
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

        // Measure authoritative movement.
        Vector3 rootPosition = transform.position;

        Vector3 rootDelta =
            rootPosition - m_PreviousRootPosition;

        m_PreviousRootPosition = rootPosition;

        // Ignore vertical movement.
        rootDelta = Vector3.ProjectOnPlane(
            rootDelta,
            Vector3.up
        );

        // Predict local movement.
        Vector2 input = m_Movement.MoveInput;

        Vector3 predictedDirection = new Vector3(
            input.x,
            0f,
            input.y
        );

        if (predictedDirection.sqrMagnitude > 1f)
            predictedDirection.Normalize();

        // Calculate the desired local movement velocity.
        Vector3 targetVelocity =
            predictedDirection * m_Movement.LocalMoveSpeed;

        // Smooth acceleration and direction changes.
        m_PredictedVelocity = Vector3.MoveTowards(
            m_PredictedVelocity,
            targetVelocity,
            m_PredictionAcceleration * deltaTime
        );

        // Calculate predicted movement.
        Vector3 predictedDelta =
            m_PredictedVelocity * deltaTime;

        // Add local prediction and remove server-confirmed movement.
        m_VisualOffset += predictedDelta;
        m_VisualOffset -= rootDelta;

        // Limit visual lead.
        m_VisualOffset = Vector3.ClampMagnitude(
            m_VisualOffset,
            m_MaxVisualLead
        );

        // Only correct leftover offset when movement stops.
        if (input.sqrMagnitude < 0.001f)
        {
            m_VisualOffset = Vector3.MoveTowards(
                m_VisualOffset,
                Vector3.zero,
                m_CorrectionSpeed * deltaTime
            );
        }

        // Apply the visual offset.
        Vector3 localOffset =
            transform.InverseTransformVector(m_VisualOffset);

        m_VisualRoot.localPosition =
            m_InitialLocalPosition + localOffset;
    }

    public override void OnNetworkDespawn()
    {
        if (m_VisualRoot != null)
            m_VisualRoot.localPosition = m_InitialLocalPosition;
    }
}
