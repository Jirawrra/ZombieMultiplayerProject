
using Unity.Netcode;
using UnityEngine;

public class NetworkPlayerAnimation : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Animator m_Animator;
    [SerializeField] private NetworkPlayerMovement m_Movement;

    [Header("Animation Settings")]
    [SerializeField] private float m_AnimationDampTime = 0.1f;

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    private Vector3 m_PreviousPosition;

    private void Awake()
    {
        if (m_Animator == null)
            m_Animator = GetComponentInChildren<Animator>();

        if (m_Movement == null)
            m_Movement = GetComponent<NetworkPlayerMovement>();
    }

    public override void OnNetworkSpawn()
    {
        m_PreviousPosition = transform.position;
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        if (m_Animator == null || m_Movement == null)
            return;

        float animationSpeed;

        if (IsOwner)
        {
            // Use immediate local input for the owning player.
            animationSpeed = m_Movement.MoveInput.magnitude;
        }
        else
        {
            // Measure replicated movement for remote players.
            float distance =
                Vector3.Distance(transform.position, m_PreviousPosition);

            animationSpeed = distance /
                Mathf.Max(Time.deltaTime, 0.0001f);
        }

        m_PreviousPosition = transform.position;

        m_Animator.SetFloat(
            SpeedHash,
            animationSpeed,
            m_AnimationDampTime,
            Time.deltaTime
        );
    }
}
