
using Unity.Netcode;
using UnityEngine;

public class ZombieAnimation : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Animator m_Animator;
    [SerializeField] private ZombieMovement m_Movement;

    [Header("Animation Settings")]
    [SerializeField] private float m_AnimationDampTime = 0.1f;
    [SerializeField] private float m_TransitionDuration = 0.15f;

    private ZombieBrain m_Zombie;

    private bool m_HasAppliedDamage;
    private bool m_IsPlayingHitReaction;
    private bool m_IsPunchFinished;

    private bool m_IsPlayingSearchLook;
    private bool m_IsSearchLookFinished = true;
    private int m_SearchLookStateHash;

    public bool IsPunchFinished => m_IsPunchFinished;
    public bool IsSearchLookFinished => m_IsSearchLookFinished;

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    private static readonly int IsAttackingHash =
        Animator.StringToHash("IsAttacking");

    private static readonly int IsHitHash =
        Animator.StringToHash("IsHit");

    private static readonly int IsDeadHash =
        Animator.StringToHash("IsDead");

    private static readonly int IdleHash =
        Animator.StringToHash("Zombie|Idle");

    private static readonly int LookLeftHash =
        Animator.StringToHash("Look Left");

    private static readonly int LookRightHash =
        Animator.StringToHash("Look Right");

    private void Awake()
    {
        if (m_Animator == null)
            m_Animator = GetComponentInChildren<Animator>();

        if (m_Movement == null)
            m_Movement = GetComponent<ZombieMovement>();

        m_Zombie = GetComponent<ZombieBrain>();
    }

    private void Update()
    {
        if (!IsServer ||
            m_Animator == null ||
            m_Movement == null ||
            !m_Movement.IsReady ||
            m_Zombie == null ||
            m_Zombie.Blackboard == null)
            return;

        UpdateMovementAnimation();
        UpdateSearchLookAnimation();
    }

    private void UpdateMovementAnimation()
    {
        float speed = m_Zombie.Blackboard.IsMovementLocked
            ? 0f
            : m_Movement.Agent.velocity.magnitude;

        m_Animator.SetFloat(
            SpeedHash,
            speed,
            m_AnimationDampTime,
            Time.deltaTime
        );
    }

    // SEARCH ANIMATIONS

    public void PlaySearchIdle()
    {
        if (!IsServer || m_Animator == null)
            return;

        m_IsPlayingSearchLook = false;
        m_IsSearchLookFinished = true;

        PlayAnimation(IdleHash, "Zombie|Idle");
    }

    public bool PlaySearchLook(bool lookLeft)
    {
        if (!IsServer || m_Animator == null)
            return false;

        int stateHash = lookLeft
            ? LookLeftHash
            : LookRightHash;

        string stateName = lookLeft
            ? "Look Left"
            : "Look Right";

        if (!m_Animator.HasState(0, stateHash))
        {
            Debug.LogWarning(
                $"{m_Animator.name}: Animator state '{stateName}' not found.",
                m_Animator
            );

            return false;
        }

        m_SearchLookStateHash = stateHash;
        m_IsPlayingSearchLook = true;
        m_IsSearchLookFinished = false;

        PlayAnimation(stateHash, stateName);

        return true;
    }

    private void UpdateSearchLookAnimation()
    {
        if (!m_IsPlayingSearchLook || m_Animator.IsInTransition(0))
            return;

        AnimatorStateInfo stateInfo =
            m_Animator.GetCurrentAnimatorStateInfo(0);

        if (stateInfo.shortNameHash != m_SearchLookStateHash)
            return;

        if (stateInfo.normalizedTime < 1f)
            return;

        // The look animation has finished.
        m_IsPlayingSearchLook = false;
        m_IsSearchLookFinished = true;

        PlayAnimation(IdleHash, "Zombie|Idle");
    }

    private void PlayAnimation(int stateHash, string stateName)
    {
        if (m_Animator == null)
            return;

        if (!m_Animator.HasState(0, stateHash))
        {
            Debug.LogWarning(
                $"{m_Animator.name}: Animator state '{stateName}' not found.",
                m_Animator
            );

            return;
        }

        m_Animator.CrossFadeInFixedTime(
            stateHash,
            m_TransitionDuration
        );
    }

    // ATTACK ANIMATIONS

    public void SetAttacking(bool isAttacking)
    {
        if (!IsServer || m_Animator == null)
            return;

        if (isAttacking)
        {
            m_HasAppliedDamage = false;
            m_IsPunchFinished = false;
        }

        m_Animator.SetBool(IsAttackingHash, isAttacking);
    }

    public void ApplyPunchDamage()
    {
        if (!IsServer || m_Zombie == null || m_HasAppliedDamage)
            return;

        ZombieBlackboard blackboard = m_Zombie.Blackboard;

        if (blackboard == null || blackboard.Target == null)
            return;

        Transform target = blackboard.Target;

        float distance = Vector3.Distance(
            transform.position,
            target.position
        );

        if (distance > m_Zombie.Config.AttackRange)
            return;

        IDamageable damageable =
     target.GetComponentInParent<IDamageable>();

        if (damageable == null)
            return;

        damageable.TakeDamage(m_Zombie.Config.AttackDamage);

        m_HasAppliedDamage = true;
    }

    public void FinishPunch()
    {
        if (!IsServer || m_Animator == null)
            return;

        m_Animator.SetBool(IsAttackingHash, false);
        m_IsPunchFinished = true;
    }

    // HIT REACTION

    public void PlayHitReaction()
    {
        if (!IsServer || m_Animator == null || m_IsPlayingHitReaction)
            return;

        m_IsPlayingHitReaction = true;
        m_Animator.SetTrigger(IsHitHash);
    }

    public void FinishHitReaction()
    {
        if (!IsServer)
            return;

        m_IsPlayingHitReaction = false;
    }

    // DEATH ANIMATION

    public void PlayDeathAnimation()
    {
        if (!IsServer || m_Animator == null)
            return;

        m_IsPlayingSearchLook = false;
        m_IsSearchLookFinished = true;

        m_Animator.ResetTrigger(IsHitHash);
        m_Animator.SetBool(IsAttackingHash, false);
        m_Animator.SetFloat(SpeedHash, 0f);
        m_Animator.SetTrigger(IsDeadHash);
    }

    public void FinishDeath()
    {
        if (!IsServer)
            return;

        ZombieHealth health = GetComponent<ZombieHealth>();

        if (health != null)
            health.FinishDeath();
    }
}
