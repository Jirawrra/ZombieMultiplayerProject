
using Unity.Netcode;
using UnityEngine;

public class NetworkPlayerAnimation : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Animator m_Animator;
    [SerializeField] private NetworkPlayerMovement m_Movement;

    [Header("Animation Settings")]
    [SerializeField, Min(0f)]
    private float m_AnimationDampTime = 0.1f;

    [SerializeField, Min(1f)]
    private float m_SprintThreshold = 1.05f;

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    private static readonly int IsSprintingHash =
        Animator.StringToHash("IsSprinting");

    private static readonly int ShootHash =
        Animator.StringToHash("Shoot");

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
        if (!IsSpawned || m_Animator == null || m_Movement == null)
            return;

        float animationSpeed;

        if (IsOwner)
        {
            float movementInput = m_Movement.MoveInput.magnitude;

            float speedMultiplier =
                m_Movement.BaseMoveSpeed > 0f
                    ? m_Movement.LocalMoveSpeed /
                      m_Movement.BaseMoveSpeed
                    : 1f;

            animationSpeed = movementInput * speedMultiplier;
        }
        else
        {
            float distance =
                Vector3.Distance(transform.position, m_PreviousPosition);

            float worldSpeed = distance /
                Mathf.Max(Time.deltaTime, 0.0001f);

            animationSpeed = worldSpeed /
                Mathf.Max(m_Movement.BaseMoveSpeed, 0.001f);
        }

        m_PreviousPosition = transform.position;

        bool isSprinting = animationSpeed > m_SprintThreshold;

        m_Animator.SetFloat(
            SpeedHash,
            animationSpeed,
            m_AnimationDampTime,
            Time.deltaTime
        );

        m_Animator.SetBool(IsSprintingHash, isSprinting);
    }

    public void PlayShootAnimation()
    {
        if (m_Animator == null)
            return;

        m_Animator.ResetTrigger(ShootHash);
        m_Animator.SetTrigger(ShootHash);
    }
}
