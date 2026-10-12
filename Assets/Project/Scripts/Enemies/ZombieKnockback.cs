
using System;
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
    private Action m_OnKnockbackComplete;

    private void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
        m_MovementLock = GetComponent<IMovementLock>();
    }

    public void ApplyKnockback(Vector3 direction, float force = -1f)
    {
        StartKnockback(
            direction,
            force,
            m_DefaultDuration,
            null
        );
    }

    public void ApplyKnockback(
        Vector3 direction,
        float force,
        float duration,
        Action onComplete)
    {
        StartKnockback(
            direction,
            force,
            duration,
            onComplete
        );
    }

    private void StartKnockback(
        Vector3 direction,
        float force,
        float duration,
        Action onComplete)
    {
        if (!IsServer)
            return;

        if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
        {
            onComplete?.Invoke();
            return;
        }

        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
        {
            onComplete?.Invoke();
            return;
        }

        direction.Normalize();

        float knockbackForce =
            force > 0f ? force : m_DefaultForce;

        float knockbackDuration =
            duration > 0f ? duration : m_DefaultDuration;

        // Preserve callbacks if another hit interrupts the current reaction.
        m_OnKnockbackComplete += onComplete;

        if (m_KnockbackRoutine != null)
        {
            StopCoroutine(m_KnockbackRoutine);
        }

        m_KnockbackRoutine = StartCoroutine(
            KnockbackRoutine(
                direction * knockbackForce,
                knockbackDuration
            )
        );
    }

    private IEnumerator KnockbackRoutine(
        Vector3 displacement,
        float duration)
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
        duration = Mathf.Max(0.01f, duration);

        // Phase 1: Knockback movement.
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
                m_Agent.Move(
                    stepHit.position - transform.position
                );
            }

            yield return null;
        }

        // Phase 2: Brief hit-freeze.
        if (m_HitFreezeDuration > 0f)
        {
            yield return new WaitForSeconds(
                m_HitFreezeDuration
            );
        }

        // Phase 3: Unlock movement and complete the reaction.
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

        Action callbacks = m_OnKnockbackComplete;
        m_OnKnockbackComplete = null;

        callbacks?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        if (m_KnockbackRoutine != null)
        {
            StopCoroutine(m_KnockbackRoutine);
            m_KnockbackRoutine = null;
        }

        m_OnKnockbackComplete = null;

        if (m_Agent != null &&
            m_Agent.enabled &&
            m_Agent.isOnNavMesh)
        {
            m_Agent.isStopped = false;
        }

        m_MovementLock?.SetMovementLocked(false);
    }
}
