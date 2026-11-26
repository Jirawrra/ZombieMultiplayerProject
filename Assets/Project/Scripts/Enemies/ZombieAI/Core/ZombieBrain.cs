
using Unity.Netcode;
using UnityEngine;
using Unity.Behavior;

[RequireComponent(typeof(BehaviorGraphAgent))]
[RequireComponent(typeof(ZombieMovement))]
public class ZombieBrain : NetworkBehaviour, IMovementLock
{
    [Header("Configuration")]
    [SerializeField] private ZombieConfig m_Config;

    private BehaviorGraphAgent m_BehaviorAgent;
    private ZombieMovement m_Movement;
    private ZombieBlackboard m_Blackboard;
    private ZombiePerception m_Perception;

    private float m_NextGraphUpdateTime;
    private bool m_IsInitialized;

    public ZombieConfig Config => m_Config;
    public ZombieBlackboard Blackboard => m_Blackboard;
    public ZombieMovement Movement => m_Movement;

    public bool IsChasing =>
        IsServer &&
        m_Blackboard != null &&
        m_Blackboard.IsChasing &&
        m_Blackboard.HasTarget;

    private void Awake()
    {
        m_BehaviorAgent = GetComponent<BehaviorGraphAgent>();
        m_Movement = GetComponent<ZombieMovement>();
        m_Perception = GetComponent<ZombiePerception>();

        // Prevent automatic graph execution.
        m_BehaviorAgent.enabled = false;

        if (m_Config == null)
        {
            Debug.LogError(
                $"{name}: ZombieConfig is not assigned.",
                this
            );
        }
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
        {
            m_Movement.SetServerAuthority(false);
            m_BehaviorAgent.enabled = false;
            return;
        }

        if (!ValidateSetup())
            return;

        InitializeBlackboard();

        m_Movement.SetServerAuthority(true);
        m_Movement.SetSpeed(m_Config.MoveSpeed);

        if (!SyncBlackboardToGraph())
        {
            Debug.LogError(
                $"{name}: Failed to initialize Behavior Graph variables.",
                this
            );

            return;
        }

        m_BehaviorAgent.Init();
        m_BehaviorAgent.Start();

        // Stagger initial graph updates.
        m_NextGraphUpdateTime =
            Time.time + Random.Range(
                0f,
                m_Config.AIUpdateInterval
            );

        m_IsInitialized = true;
    }

    private void Update()
    {
        if (!IsServer || !m_IsInitialized)
            return;

        if (!m_Movement.IsReady)
            return;

        if (Time.time < m_NextGraphUpdateTime)
            return;

        m_NextGraphUpdateTime =
            Time.time + m_Config.AIUpdateInterval;

        // Update player perception and debug its result.
        if (m_Perception != null)
        {
            bool perceptionChanged = m_Perception.Tick();

            Debug.Log(
                $"[{name}] Perception Tick | " +
                $"HasTarget: {m_Blackboard.HasTarget} | " +
                $"Target: {(m_Blackboard.Target != null ? m_Blackboard.Target.name : "None")} | " +
                $"Changed: {perceptionChanged}",
                this
            );


        }
        else
        {
            Debug.LogError(
                $"{name}: ZombiePerception component is missing!",
                this
            );
        }

        UpdateAttackRange();

        SyncTargetToGraph();
        // Execute the Behavior Graph.
        m_BehaviorAgent.Update();
    }

    private bool ValidateSetup()
    {
        if (m_Config == null)
            return false;

        if (m_BehaviorAgent == null ||
            m_BehaviorAgent.Graph == null)
        {
            Debug.LogError(
                $"{name}: Behavior Graph is not assigned.",
                this
            );

            return false;
        }

        if (m_Movement == null)
        {
            Debug.LogError(
                $"{name}: ZombieMovement component is missing.",
                this
            );

            return false;
        }

        return true;
    }

    private void InitializeBlackboard()
    {
        m_Blackboard = new ZombieBlackboard();

        ZombieWorldManager manager =
            ZombieWorldManager.Instance;

        m_Blackboard.IsGroupRoamer =
            Random.value < m_Config.GroupRoamChance &&
            manager != null &&
            manager.HasGroupAnchors;

        m_Blackboard.GroupId =
            Random.Range(0, 10000);
    }

    private bool SyncBlackboardToGraph()
    {
        bool success = true;

        success &= m_BehaviorAgent.SetVariableValue("Self", gameObject);

        success &= m_BehaviorAgent.SetVariableValue(
            "Target",
            m_Blackboard.Target != null
                ? m_Blackboard.Target.gameObject
                : null
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "HasTarget",
            m_Blackboard.HasTarget
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "LastKnownPosition",
            m_Blackboard.LastKnownPosition
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "IsGroupRoamer",
            m_Blackboard.IsGroupRoamer
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "IsForcedChaser",
            m_Blackboard.IsForcedChaser
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "IsMovementLocked",
            m_Blackboard.IsMovementLocked
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "GroupId",
            m_Blackboard.GroupId
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "IsChasing",
            m_Blackboard.IsChasing
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "Zombie",
            this
        );

        success &= m_BehaviorAgent.SetVariableValue(
            "IsSearching",
            m_Blackboard.IsSearching
        );
        success &= m_BehaviorAgent.SetVariableValue(
            "IsInvestigating",
            m_Blackboard.IsInvestigating
        );

        return success;
    }

    public void ForceChase(Transform target)
    {
        if (!IsServer ||
            !m_IsInitialized ||
            target == null ||
            m_Blackboard == null)
        {
            return;
        }

        m_Blackboard.IsForcedChaser = true;
        m_Blackboard.SetTarget(target);


        SyncTargetToGraph();
    }


    private void SyncTargetToGraph()
    {
        bool targetSet = m_BehaviorAgent.SetVariableValue(
            "Target",
            m_Blackboard.Target != null
                ? m_Blackboard.Target.gameObject
                : null
        );

        bool hasTargetSet = m_BehaviorAgent.SetVariableValue(
            "HasTarget",
            m_Blackboard.HasTarget
        );

        bool positionSet = m_BehaviorAgent.SetVariableValue(
            "LastKnownPosition",
            m_Blackboard.LastKnownPosition
        );

        bool chasingSet = m_BehaviorAgent.SetVariableValue(
            "IsChasing",
            m_Blackboard.IsChasing
        );

        m_BehaviorAgent.SetVariableValue(
            "IsSearching",
            m_Blackboard.IsSearching
        );

        m_BehaviorAgent.SetVariableValue(
             "IsInvestigating",
             m_Blackboard.IsInvestigating
         );

        Debug.Log(
    $"[{name}] Graph Sync Results | " +
    $"Target Assigned: {targetSet} | " +
    $"HasTarget Assigned: {hasTargetSet} | " +
    $"IsChasing Assigned: {chasingSet} | " +
    $"C# Values: " +
    $"HasTarget={m_Blackboard.HasTarget}, " +
    $"IsChasing={m_Blackboard.IsChasing}, " +
    $"IsInvestigating={m_Blackboard.IsInvestigating}, " +
    $"IsSearching={m_Blackboard.IsSearching}",
    this
    );
    }



    private void UpdateAttackRange()
    {
        Transform target = m_Blackboard.Target;

        bool isInRange = false;

        if (target != null && target.gameObject.activeInHierarchy)
        {
            float distance = Vector3.Distance(
                transform.position,
                target.position
            );

            isInRange = distance <= m_Config.AttackRange;
        }

        m_Blackboard.IsTargetInAttackRange = isInRange;

        m_BehaviorAgent.SetVariableValue(
            "IsTargetInAttackRange",
            isInRange
        );
    }


    public void SetMovementLocked(bool isLocked)
    {
        if (!IsServer || m_Blackboard == null)
            return;

        m_Blackboard.IsMovementLocked = isLocked;
        m_Movement.SetMovementLocked(isLocked);

        m_BehaviorAgent.SetVariableValue(
            "IsMovementLocked",
            isLocked
        );
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && m_IsInitialized)
        {
            m_BehaviorAgent.End();
        }

        m_IsInitialized = false;

        m_BehaviorAgent.enabled = false;
        m_Movement.SetServerAuthority(false);
    }
}
