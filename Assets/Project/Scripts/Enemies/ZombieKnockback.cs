
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class ZombieKnockback : NetworkBehaviour, IKnockbackReceiver
{
    [Header("Knockback")]
    [SerializeField] private float m_DefaultForce = 2.5f;
    [SerializeField] private float m_DefaultDuration = 0.15f;

    [Header("Hit Reaction")]
    [SerializeField] private float m_HitFreezeDuration = 0.06f;

    private NavMeshAgent m_Agent;
    private IMovementLock m_MovementLock;
    private Coroutine m_KnockbackRoutine;

    private void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
        m_MovementLock = GetComponent<IMovementLock>();
    }

    public void ApplyKnockback(Vector3 direction, float force = -1f)
    {
        if (!IsServer || !m_Agent.enabled || !m_Agent.isOnNavMesh)
            return;

        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
            return;

        direction.Normalize();

        float knockbackForce =
            force > 0f ? force : m_DefaultForce;

        if (m_KnockbackRoutine != null)
        {
            StopCoroutine(m_KnockbackRoutine);
        }

        m_KnockbackRoutine = StartCoroutine(
            KnockbackRoutine(direction * knockbackForce)
        );
    }

    private IEnumerator KnockbackRoutine(Vector3 displacement)
    {
        m_Agent.isStopped = true;
        m_MovementLock?.SetMovementLocked(true);

        Vector3 startPosition = transform.position;
        Vector3 targetPosition = startPosition + displacement;

        if (NavMesh.SamplePosition(
            targetPosition,
            out NavMeshHit hit,
            Mathf.Max(1f, displacement.magnitude),
            m_Agent.areaMask))
        {
            targetPosition = hit.position;
        }
        else
        {
            targetPosition = startPosition;
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, m_DefaultDuration);

        // Phase 1: Knockback
        while (elapsed < duration)
        {
            if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
                break;

            elapsed += Time.deltaTime;

            Vector3 nextPosition = Vector3.Lerp(
                startPosition,
                targetPosition,
                Mathf.Clamp01(elapsed / duration)
            );

            if (NavMesh.SamplePosition(
                nextPosition,
                out NavMeshHit stepHit,
                0.75f,
                m_Agent.areaMask))
            {
                m_Agent.Move(stepHit.position - transform.position);
            }

            yield return null;
        }

        // Phase 2: Brief hit-freeze
        if (m_HitFreezeDuration > 0f)
        {
            yield return new WaitForSeconds(m_HitFreezeDuration);
        }

        // Phase 3: Resume zombie AI
        EndKnockback();
    }

    private void EndKnockback()
    {
        if (m_Agent.enabled && m_Agent.isOnNavMesh)
        {
            m_Agent.isStopped = false;
        }

        m_MovementLock?.SetMovementLocked(false);
        m_KnockbackRoutine = null;
    }
}
