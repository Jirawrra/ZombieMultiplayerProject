
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class ZombieAI : NetworkBehaviour, IMovementLock
{
    private enum ZombieState
    {
        Wander,
        GroupRoam,
        Chase,
        LostPause,
        Search
    }

    [Header("Detection")]
    [SerializeField] private float m_DetectionRange = 12f;
    [SerializeField] private float m_TargetCheckInterval = 0.35f;

    [Header("Wandering")]
    [SerializeField] private float m_WanderRadius = 7f;
    [SerializeField] private float m_WanderPauseMin = 1f;
    [SerializeField] private float m_WanderPauseMax = 4f;
    [SerializeField, Range(0f, 1f)]
    private float m_GroupRoamChance = 0.35f;

    [Header("Lost Target")]
    [SerializeField] private float m_LostPauseDuration = 1.5f;
    [SerializeField] private float m_SearchDuration = 4f;

    [Header("Performance")]
    [SerializeField] private float m_AIUpdateInterval = 0.15f;
    [SerializeField] private float m_NearPathInterval = 0.25f;
    [SerializeField] private float m_FarPathInterval = 0.8f;
    [SerializeField] private float m_FarDistance = 15f;
    [SerializeField] private float m_DestinationReachDistance = 1.2f;

    [Header("Horde Movement")]
    [SerializeField] private float m_ApproachRadius = 2.5f;
    [SerializeField] private float m_ApproachRadiusVariation = 1f;


    [Header("Horde Coordination")]
    [SerializeField] private float m_RepositionInterval = 1f;

    private float m_NextRepositionTime;

    private Vector3 m_ApproachOffset;

    private bool m_IsForcedChaser;
    private NavMeshAgent m_Agent;
    private ZombieState m_State;

    private Transform m_Target;
    private Vector3 m_LastKnownPosition;
    private Vector3 m_CurrentDestination;

    private float m_NextAIUpdateTime;
    private float m_NextTargetCheckTime;
    private float m_NextPathUpdateTime;
    private float m_StateEndTime;
    private float m_NextWanderTime;

    private bool m_IsGroupRoamer;
    private int m_GroupId;

    private bool m_IsKnockbackPaused;

    private void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
        {
            m_Agent.enabled = false;
            enabled = false;
            return;
        }

        m_IsGroupRoamer =
            Random.value < m_GroupRoamChance;

        m_GroupId = Random.Range(0, 10000);

        // Stagger initial updates to avoid all zombies
        // making decisions on the same frame.
        m_NextAIUpdateTime =
            Time.time + Random.Range(0f, m_AIUpdateInterval);

        m_NextTargetCheckTime =
            Time.time + Random.Range(0f, m_TargetCheckInterval);

        m_State = m_IsGroupRoamer &&
                  ZombieWorldManager.Instance != null &&
                  ZombieWorldManager.Instance.HasGroupAnchors
            ? ZombieState.GroupRoam
            : ZombieState.Wander;

        ChooseRoamDestination();
    }

    private void Update()
    {
        if (!IsServer || !m_Agent.enabled || !m_Agent.isOnNavMesh)
            return;

        // Don't let AI movement logic run during knockback.
        if (m_IsKnockbackPaused)
            return;

        if (Time.time < m_NextAIUpdateTime)
            return;

        m_NextAIUpdateTime =
            Time.time + m_AIUpdateInterval;

        UpdateTarget();
        UpdateState();
    }

    private void UpdateTarget()
    {
        if (Time.time < m_NextTargetCheckTime) return;

        m_NextTargetCheckTime =
            Time.time + m_TargetCheckInterval;

        ZombieWorldManager manager = ZombieWorldManager.Instance;

        if (manager == null) return;

        //Keep chasing the current player while they're active.
        if (m_Target != null &&
            m_Target.gameObject.activeInHierarchy)
        {
            m_LastKnownPosition = m_Target.position;

            if (m_State != ZombieState.Chase)
                ChangeState(ZombieState.Chase);

            return;
        }

        Transform nearestPlayer = manager.GetNearestPlayer(
            transform.position,
            m_DetectionRange
        );

        if (nearestPlayer != null)
        {
            bool newTarget = m_Target != nearestPlayer;

            m_Target = nearestPlayer;
            m_LastKnownPosition = nearestPlayer.position;

            if (newTarget || m_State != ZombieState.Chase)
                ChooseApproachOffset();

            if (m_State != ZombieState.Chase)
                ChangeState(ZombieState.Chase);

            return;
        }

        if (m_State == ZombieState.Chase)
        {
            m_Target = null;
            ChangeState(ZombieState.LostPause);
        }
    }


    private void UpdateState()
    {
        switch (m_State)
        {
            case ZombieState.Wander:
            case ZombieState.GroupRoam:
                UpdateRoaming();
                break;

            case ZombieState.Chase:
                UpdateChase();
                break;

            case ZombieState.LostPause:
                UpdateLostPause();
                break;

            case ZombieState.Search:
                UpdateSearch();
                break;
        }
    }


    private void UpdateRoaming()
    {
        // The zombie is resting between destinations.
        if (m_Agent.isStopped)
        {
            if (Time.time >= m_NextWanderTime)
            {
                ChooseRoamDestination();
            }

            return;
        }

        // Pause after reaching the current destination.
        if (HasReachedDestination())
        {
            m_Agent.isStopped = true;

            m_NextWanderTime = Time.time + Random.Range(
                m_WanderPauseMin,
                m_WanderPauseMax
            );
        }
    }


    private void UpdateChase()
    {
        if (m_Target == null) return;

        m_Agent.isStopped = false;

        if (Time.time < m_NextPathUpdateTime) return;

        float distanceSqr =
            (m_Target.position - transform.position).sqrMagnitude;

        float farDistanceSqr = m_FarDistance * m_FarDistance;

        float interval = distanceSqr > farDistanceSqr
            ? m_FarPathInterval
            : m_NearPathInterval;

        m_NextPathUpdateTime = Time.time + interval;

        // Pick a new approach position periodically.
        if (Time.time >= m_NextRepositionTime)
        {
            ChooseApproachOffset();

            m_NextRepositionTime =
                Time.time + m_RepositionInterval;
        }

        Vector3 destination =
            m_Target.position + m_ApproachOffset;

        if (NavMesh.SamplePosition(
            destination,
            out NavMeshHit hit,
            3f,
            m_Agent.areaMask))
        {
            m_Agent.SetDestination(hit.position);
        }
        else
        {
            m_Agent.SetDestination(m_Target.position);
        }
    }

    private void UpdateLostPause()
    {
        m_Agent.isStopped = true;

        if (Time.time >= m_StateEndTime)
        {
            ChangeState(ZombieState.Search);
            SetDestination(m_LastKnownPosition);
        }
    }

    private void UpdateSearch()
    {
        m_Agent.isStopped = false;

        if (Time.time >= m_StateEndTime ||
            HasReachedDestination())
        {
            ReturnToRoaming();
        }
    }

    private void ChangeState(ZombieState newState)
    {
        m_State = newState;

        switch (newState)
        {
            case ZombieState.Chase:
                m_Agent.isStopped = false;
                m_NextPathUpdateTime = 0f;
                break;

            case ZombieState.LostPause:
                m_Agent.isStopped = true;
                m_StateEndTime =
                    Time.time + m_LostPauseDuration;
                break;

            case ZombieState.Search:
                m_Agent.isStopped = false;
                m_StateEndTime =
                    Time.time + m_SearchDuration;
                m_NextPathUpdateTime = 0f;
                break;
        }
    }

    private void ReturnToRoaming()
    {
        m_State = m_IsGroupRoamer &&
                  ZombieWorldManager.Instance != null &&
                  ZombieWorldManager.Instance.HasGroupAnchors
            ? ZombieState.GroupRoam
            : ZombieState.Wander;

        ChooseRoamDestination();
    }

    private void ChooseRoamDestination()
    {
        Vector3 destination;

        if (m_State == ZombieState.GroupRoam &&
            ZombieWorldManager.Instance != null &&
            ZombieWorldManager.Instance.HasGroupAnchors)
        {
            destination =
                ZombieWorldManager.Instance.GetGroupRoamDestination(
                    m_GroupId
                );
        }
        else
        {
            Vector2 offset =
                Random.insideUnitCircle * m_WanderRadius;

            destination = transform.position +
                          new Vector3(offset.x, 0f, offset.y);
        }

        if (TryGetNavMeshPosition(destination, out Vector3 validPosition))
        {
            m_CurrentDestination = validPosition;
            m_Agent.isStopped = false;
            m_Agent.SetDestination(validPosition);
            m_NextWanderTime = 0f;
        }
        else
        {
            m_Agent.isStopped = true;
            m_NextWanderTime = Time.time + Random.Range(1f, 2f);
        }
    }

    private void SetDestination(Vector3 destination)
    {
        if (!TryGetNavMeshPosition(destination, out Vector3 validPosition))
            return;

        m_CurrentDestination = validPosition;
        m_Agent.isStopped = false;
        m_Agent.SetDestination(validPosition);
    }

    private bool TryGetNavMeshPosition(
        Vector3 position,
        out Vector3 validPosition)
    {
        if (NavMesh.SamplePosition(
                position,
                out NavMeshHit hit,
                3f,
                m_Agent.areaMask))
        {
            validPosition = hit.position;
            return true;
        }

        validPosition = transform.position;
        return false;
    }

    private bool HasReachedDestination()
    {
        if (m_Agent.pathPending) return false;

        if (m_Agent.remainingDistance <=
            m_DestinationReachDistance)
            return true;

        return false;
    }

    public bool IsChasing =>
    IsServer &&
    m_State == ZombieState.Chase &&
    m_Target != null;

    public void ForceChase(Transform target)
    {
        if (!IsServer || target == null) return;

        m_IsForcedChaser = true;
        m_Target = target;
        m_LastKnownPosition = target.position;

        ChooseApproachOffset();
        ChangeState(ZombieState.Chase);
    }

    private void ChooseApproachOffset()
    {
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;

        float radius = m_ApproachRadius +
            Random.Range(0f, m_ApproachRadiusVariation);

        m_ApproachOffset = new Vector3(
            Mathf.Cos(angle) * radius,
            0f,
            Mathf.Sin(angle) * radius
        );
    }
    public void SetMovementLocked(bool isLocked)
    {
        if (!IsServer)
            return;

        m_IsKnockbackPaused = isLocked;
        m_Agent.isStopped = isLocked;
    }
}
