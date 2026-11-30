
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class BossMovement : MonoBehaviour, IMovementLock
{
    [Header("Movement")]
    [SerializeField, Min(0f)]
    private float m_MoveSpeed = 2.5f;

    [SerializeField, Min(0f)]
    private float m_EnragedMoveSpeed = 3.25f;

    [Header("Charge")]
    [SerializeField, Min(0f)]
    private float m_ChargeSpeed = 9f;

    private NavMeshAgent m_Agent;

    private float m_CurrentNormalSpeed;
    private ObstacleAvoidanceType m_NormalAvoidanceType;

    private bool m_IsMovementLocked;
    private bool m_IsCharging;

    public bool IsCharging => m_IsCharging;
    public float CurrentSpeed => m_Agent != null ? m_Agent.speed : 0f;
    public float ChargeSpeed => m_ChargeSpeed;

    private void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();

        m_CurrentNormalSpeed = m_MoveSpeed;
        m_NormalAvoidanceType = m_Agent.obstacleAvoidanceType;
    }

    public void InitializeServer(bool isServer)
    {
        m_Agent.enabled = isServer;

        if (!isServer)
            return;

        m_CurrentNormalSpeed = m_MoveSpeed;
        m_Agent.speed = m_CurrentNormalSpeed;
        m_Agent.isStopped = false;
    }

    public void MoveTo(Vector3 destination)
    {
        if (m_IsMovementLocked ||
            m_IsCharging ||
            !m_Agent.enabled ||
            !m_Agent.isOnNavMesh)
        {
            return;
        }

        m_Agent.speed = m_CurrentNormalSpeed;
        m_Agent.isStopped = false;
        m_Agent.SetDestination(destination);
    }

    public bool StartCharge(Vector3 destination)
    {
        if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
        {
            Debug.LogWarning(
                "[BossMovement] Cannot charge: Agent is disabled or not on NavMesh."
            );

            return false;
        }

        // Charge overrides normal movement locking.
        m_IsMovementLocked = false;
        m_IsCharging = true;

        // Disable obstacle avoidance so the boss doesn't swerve.
        m_Agent.obstacleAvoidanceType =
            ObstacleAvoidanceType.NoObstacleAvoidance;

        m_Agent.speed = m_ChargeSpeed;
        m_Agent.stoppingDistance = 0f;
        m_Agent.autoBraking = false;
        m_Agent.isStopped = false;

        bool destinationAccepted = m_Agent.SetDestination(destination);

        if (!destinationAccepted)
        {
            Debug.LogWarning(
                "[BossMovement] Charge destination was rejected."
            );

            RestoreNormalMovement();
            return false;
        }

        Debug.Log("[BossMovement] Bulldozer charge started!");

        return true;
    }

    public void EndCharge()
    {
        if (!m_IsCharging)
            return;

        RestoreNormalMovement();
    }

    private void RestoreNormalMovement()
    {
        m_IsCharging = false;

        if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
            return;

        m_Agent.isStopped = true;
        m_Agent.ResetPath();

        m_Agent.speed = m_CurrentNormalSpeed;
        m_Agent.stoppingDistance = 0f;
        m_Agent.autoBraking = true;

        // Restore normal obstacle avoidance.
        m_Agent.obstacleAvoidanceType = m_NormalAvoidanceType;
    }

    public void Stop()
    {
        if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
            return;

        m_Agent.isStopped = true;
        m_Agent.ResetPath();
    }

    public void SetEnraged(bool isEnraged)
    {
        m_CurrentNormalSpeed = isEnraged
            ? m_EnragedMoveSpeed
            : m_MoveSpeed;

        if (!m_Agent.enabled || m_IsCharging)
            return;

        m_Agent.speed = m_CurrentNormalSpeed;
    }

    public void SetMovementLocked(bool isLocked)
    {
        m_IsMovementLocked = isLocked;

        if (isLocked && m_IsCharging)
            EndCharge();

        if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
            return;

        m_Agent.isStopped = isLocked;

        if (isLocked)
            m_Agent.ResetPath();
    }

    private void OnDisable()
    {
        if (m_Agent == null)
            return;

        m_IsCharging = false;

        m_Agent.obstacleAvoidanceType = m_NormalAvoidanceType;
    }
}
