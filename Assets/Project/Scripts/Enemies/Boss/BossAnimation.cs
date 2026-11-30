
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(NetworkAnimator))]
public class BossAnimation : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Animator m_Animator;
    [SerializeField] private NetworkAnimator m_NetworkAnimator;
    [SerializeField] private BossMovement m_Movement;
    [SerializeField] private NavMeshAgent m_Agent;

    [Header("Movement Animation")]
    [SerializeField, Min(0.1f)]
    private float m_MaxAnimationSpeed = 3.25f;

    [SerializeField, Min(0f)]
    private float m_SpeedDampTime = 0.1f;

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    private static readonly int MeleeHash =
        Animator.StringToHash("Melee");

    private static readonly int ThrowHash =
        Animator.StringToHash("Throw");

    private static readonly int DeathHash =
        Animator.StringToHash("Death");

    private static readonly int IsChargingHash =
        Animator.StringToHash("IsCharging");

    private bool m_IsDead;

    private BossCombat m_Combat;
    private BossHealth m_Health;

    private void Awake()
    {
        if (m_Animator == null)
            m_Animator = GetComponent<Animator>();

        if (m_NetworkAnimator == null)
            m_NetworkAnimator = GetComponent<NetworkAnimator>();

        if (m_Movement == null)
            m_Movement = GetComponentInParent<BossMovement>();

        if (m_Agent == null)
            m_Agent = GetComponentInParent<NavMeshAgent>();

        m_Combat = GetComponentInParent<BossCombat>();
        m_Health = GetComponentInParent<BossHealth>();
    }

    private void Update()
    {
        if (!IsServer || m_IsDead)
            return;

        UpdateMovementAnimation();
    }

    private void UpdateMovementAnimation()
    {
        if (m_Animator == null || m_Agent == null)
            return;

        bool isCharging =
            m_Movement != null && m_Movement.IsCharging;

        m_Animator.SetBool(IsChargingHash, isCharging);

        float animationSpeed = isCharging
            ? 1f
            : Mathf.Clamp01(
                m_Agent.velocity.magnitude / m_MaxAnimationSpeed
            );

        m_Animator.SetFloat(
            SpeedHash,
            animationSpeed,
            m_SpeedDampTime,
            Time.deltaTime
        );
    }

    // =========================================================
    // ATTACK ANIMATIONS
    // =========================================================

    public void PlayMelee()
    {
        if (!IsServer || m_IsDead || m_Animator == null)
            return;

        m_Animator.ResetTrigger(MeleeHash);
        m_Animator.SetTrigger(MeleeHash);
    }

    public void PlayThrow()
    {
        if (!IsServer || m_IsDead || m_Animator == null)
            return;

        m_Animator.ResetTrigger(ThrowHash);
        m_Animator.SetTrigger(ThrowHash);
    }

    // =========================================================
    // ATTACK ANIMATION EVENTS
    // =========================================================

    public void AnimationEvent_ReleaseMelee()
    {
        if (!IsServer || m_IsDead)
            return;

        m_Combat?.ReleaseMeleeFromAnimation();
    }

    public void AnimationEvent_ReleaseThrow()
    {
        if (!IsServer || m_IsDead)
            return;

        m_Combat?.ReleaseThrowFromAnimation();
    }

    public void AnimationEvent_AttackFinished()
    {
        if (!IsServer || m_IsDead)
            return;

        m_Combat?.FinishAttackFromAnimation();
    }

    // =========================================================
    // DEATH
    // =========================================================

    public void PlayDeath()
    {
        if (!IsServer || m_IsDead || m_Animator == null)
            return;

        m_IsDead = true;

        m_Animator.ResetTrigger(MeleeHash);
        m_Animator.ResetTrigger(ThrowHash);
        m_Animator.ResetTrigger(DeathHash);

        m_Animator.SetBool(IsChargingHash, false);
        m_Animator.SetFloat(SpeedHash, 0f);

        m_Animator.SetTrigger(DeathHash);
    }

    // Called by the Death animation's final Animation Event.
    public void AnimationEvent_DeathFinished()
    {
        if (!IsServer || !m_IsDead)
            return;

        if (m_Health == null)
            m_Health = GetComponentInParent<BossHealth>();

        m_Health?.OnDeathAnimationFinished();
    }
}
