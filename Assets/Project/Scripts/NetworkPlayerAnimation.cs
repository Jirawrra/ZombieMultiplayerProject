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

    private void Awake()
    {
        if (m_Animator == null)
        {
            m_Animator = GetComponentInChildren<Animator>();
        }

        if (m_Movement == null)
        {
            m_Movement = GetComponent<NetworkPlayerMovement>();
        }
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner)
            return;

        if (m_Animator == null || m_Movement == null)
            return;

        float inputMagnitude =
            m_Movement.MoveInput.magnitude;

        float animationSpeed =
            inputMagnitude * m_Movement.MovementSpeedMultiplier;

        m_Animator.SetFloat(
            SpeedHash,
            animationSpeed,
            m_AnimationDampTime,
            Time.deltaTime
        );
    }
}
