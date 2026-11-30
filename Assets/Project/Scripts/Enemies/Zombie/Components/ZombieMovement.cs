
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class ZombieMovement : MonoBehaviour
{
    private NavMeshAgent m_Agent;

    public NavMeshAgent Agent => m_Agent;

    public bool IsReady =>
        m_Agent != null &&
        m_Agent.enabled &&
        m_Agent.isOnNavMesh;

    public bool HasReachedDestination =>
        IsReady &&
        m_Agent.hasPath &&
        !m_Agent.pathPending &&
        m_Agent.pathStatus == NavMeshPathStatus.PathComplete &&
        !float.IsInfinity(m_Agent.remainingDistance) &&
        m_Agent.remainingDistance <= m_Agent.stoppingDistance;

    private void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
    }

    public void SetServerAuthority(bool hasAuthority)
    {
        if (m_Agent == null)
            return;

        m_Agent.enabled = hasAuthority;
    }

    public void SetSpeed(float speed)
    {
        if (m_Agent == null)
            return;

        m_Agent.speed = speed;
    }

    public void SetMovementLocked(bool isLocked)
    {
        if (!IsReady)
            return;

        m_Agent.isStopped = isLocked;
    }

    public bool SetDestination(Vector3 destination)
    {
        if (!IsReady)
            return false;

        m_Agent.isStopped = false;
        return m_Agent.SetDestination(destination);
    }

    public void StopMovement()
    {
        if (!IsReady)
            return;

        m_Agent.isStopped = true;
    }

    public void HoldPosition()
    {
        if (!IsReady)
            return;

        m_Agent.isStopped = true;
        m_Agent.ResetPath();
    }

    public void ResumeMovement()
    {
        if (!IsReady)
            return;

        m_Agent.isStopped = false;
    }

    public void ResetPath()
    {
        if (!IsReady)
            return;

        m_Agent.ResetPath();
    }
}
