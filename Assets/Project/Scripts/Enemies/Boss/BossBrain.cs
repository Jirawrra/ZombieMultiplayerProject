
using Unity.Netcode;
using UnityEngine;
using System.Collections;
using UnityEngine.AI;

[RequireComponent(typeof(BossHealth))]
[RequireComponent(typeof(BossBlackboard))]
[RequireComponent(typeof(BossPerception))]
[RequireComponent(typeof(BossMovement))]
[RequireComponent(typeof(BossCombat))]
public class BossBrain : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private BossHealth m_Health;
    [SerializeField] private BossBlackboard m_Blackboard;
    [SerializeField] private BossPerception m_Perception;
    [SerializeField] private BossMovement m_Movement;
    [SerializeField] private BossCombat m_Combat;

    [Header("Targeting")]
    [SerializeField, Min(0.05f)]
    private float m_TargetCheckInterval = 0.5f;

    [Header("Reinforcements")]
    [SerializeField, Min(0)]
    private int m_ReinforcementCount = 5;

    [SerializeField, Min(0f)]
    private float m_MinSpawnRadius = 8f;

    [SerializeField, Min(0f)]
    private float m_MaxSpawnRadius = 12f;

    [SerializeField, Min(0f)]
    private float m_SummonDuration = 2f;

    [Header("Wandering")]
    [SerializeField, Min(0f)]
    private float m_WanderRadius = 8f;

    [SerializeField, Min(0f)]
    private float m_WanderPauseMin = 1f;

    [SerializeField, Min(0f)]
    private float m_WanderPauseMax = 3f;

    [SerializeField, Min(0f)]
    private float m_WanderArrivalDistance = 1.5f;

    private Vector3 m_WanderDestination;
    private bool m_HasWanderDestination;
    private float m_NextWanderTime;

    private ZombieSpawner m_ZombieSpawner;

    private float m_NextTargetCheckTime;
    private bool m_HasTriggeredEnrage;

    private void Awake()
    {
        if (m_Health == null)
            m_Health = GetComponent<BossHealth>();

        if (m_Blackboard == null)
            m_Blackboard = GetComponent<BossBlackboard>();

        if (m_Perception == null)
            m_Perception = GetComponent<BossPerception>();

        if (m_Movement == null)
            m_Movement = GetComponent<BossMovement>();

        if (m_Combat == null)
            m_Combat = GetComponent<BossCombat>();
    }

    public override void OnNetworkSpawn()
    {
        m_Movement.InitializeServer(IsServer);
        m_Combat.InitializeServer(IsServer);

        if (!IsServer)
            return;

        if (!ValidateReferences())
            return;

        m_Health.OnLowHealth += HandleLowHealth;

        m_ZombieSpawner =
            FindFirstObjectByType<ZombieSpawner>();

        m_Blackboard.State = BossState.Idle;

        Debug.Log("[BossBrain] Boss AI initialized.");
    }


    private void Update()
    {
        if (!IsServer || m_Blackboard == null)
            return;

        if (m_Blackboard.State == BossState.Dead)
        {
            m_Movement.SetMovementLocked(true);
            return;
        }

        if (Time.time >= m_NextTargetCheckTime)
        {
            m_NextTargetCheckTime =
                Time.time + m_TargetCheckInterval;

            m_Perception.UpdateTarget();
        }

        bool isCharging =
            m_Blackboard.State == BossState.Charging;

        bool shouldLockMovement =
            (m_Combat.IsBusy && !isCharging) ||
            m_Blackboard.State == BossState.Summoning ||
            m_Blackboard.State == BossState.Dead;

        m_Movement.SetMovementLocked(shouldLockMovement);

        // Let BossCombat control movement during the charge.
        if (isCharging)
            return;

        if (shouldLockMovement)
            return;

        UpdateBehavior();
    }


    private void UpdateBehavior()
    {
        Transform target = m_Blackboard.Target;

        // No player detected: wander around.
        if (target == null)
        {
            UpdateWandering();
            return;
        }

        m_HasWanderDestination = false;

        float distance = Vector3.Distance(
            transform.position,
            target.position
        );

        // Priority 1: Melee attack.
        if (distance <= m_Combat.AttackTriggerRange)
        {
            if (m_Combat.CanUseMelee)
            {
                m_Movement.Stop();
                m_Combat.TryStartMeleeAttack();
                return;
            }

            if (m_Combat.CanUseThrow)
            {
                m_Movement.Stop();
                m_Combat.TryStartThrowAttack(target.position);
                return;
            }

            m_Blackboard.State = BossState.Chasing;
            m_Movement.MoveTo(target.position);
            return;
        }

        // Priority 2: Charge attack.
        if (distance <= m_Combat.ChargeTriggerRange &&
            m_Combat.CanUseCharge)
        {
            m_Movement.Stop();

            m_Combat.TryStartCharge(target.position);
            return;
        }

        // Priority 3: Throwable attack.
        if (distance <= m_Combat.ThrowTriggerRange &&
            m_Combat.CanUseThrow)
        {
            m_Movement.Stop();
            m_Combat.TryStartThrowAttack(target.position);
            return;
        }

        // Priority 4: Chase player.
        m_Blackboard.State = BossState.Chasing;
        m_Movement.MoveTo(target.position);
    }


    private void HandleLowHealth()
    {
        if (!IsServer || m_HasTriggeredEnrage)
            return;

        m_HasTriggeredEnrage = true;

        StartCoroutine(SummonReinforcements());
    }

    private IEnumerator SummonReinforcements()
    {
        m_Blackboard.State = BossState.Summoning;

        m_Movement.Stop();

        Debug.Log("[BossBrain] Calling for reinforcements!");

        yield return new WaitForSeconds(m_SummonDuration);

        if (m_Blackboard.State == BossState.Dead)
            yield break;

        if (m_ZombieSpawner == null)
        {
            m_ZombieSpawner =
                FindFirstObjectByType<ZombieSpawner>();
        }

        if (m_ZombieSpawner != null)
        {
            m_ZombieSpawner.SpawnReinforcements(
                m_ReinforcementCount,
                transform.position,
                m_MinSpawnRadius,
                m_MaxSpawnRadius
            );
        }
        else
        {
            Debug.LogWarning(
                "[BossBrain] ZombieSpawner was not found."
            );
        }

        EnterEnragedPhase();

        m_Blackboard.State = BossState.Idle;
    }

    private void EnterEnragedPhase()
    {
        m_Blackboard.IsEnraged = true;

        m_Movement.SetEnraged(true);

        Debug.Log("[BossBrain] Entered enraged phase!");
    }

    private bool ValidateReferences()
    {
        if (m_Health == null ||
            m_Blackboard == null ||
            m_Perception == null ||
            m_Movement == null ||
            m_Combat == null)
        {
            Debug.LogError(
                "[BossBrain] Missing component references.",
                this
            );

            return false;
        }

        return true;
    }

    private void UpdateWandering()
    {
        // Already moving toward a wandering destination.
        if (m_HasWanderDestination)
        {
            float distance = Vector3.Distance(
                transform.position,
                m_WanderDestination
            );

            if (distance > m_WanderArrivalDistance)
                return;

            // Reached destination.
            m_HasWanderDestination = false;

            m_Movement.Stop();

            m_NextWanderTime =
                Time.time + Random.Range(
                    m_WanderPauseMin,
                    m_WanderPauseMax
                );

            m_Blackboard.State = BossState.Idle;
            return;
        }

        // Wait before choosing another destination.
        if (Time.time < m_NextWanderTime)
        {
            m_Blackboard.State = BossState.Idle;
            return;
        }

        Vector2 randomDirection =
            Random.insideUnitCircle * m_WanderRadius;

        Vector3 randomPosition = transform.position +
            new Vector3(
                randomDirection.x,
                0f,
                randomDirection.y
            );

        if (NavMesh.SamplePosition(
            randomPosition,
            out NavMeshHit hit,
            m_WanderRadius,
            NavMesh.AllAreas))
        {
            m_WanderDestination = hit.position;
            m_HasWanderDestination = true;

            m_Blackboard.State = BossState.Wandering;

            m_Movement.MoveTo(m_WanderDestination);
        }
        else
        {
            // Try again after a short pause if no valid point was found.
            m_NextWanderTime = Time.time + 1f;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && m_Health != null)
            m_Health.OnLowHealth -= HandleLowHealth;

        StopAllCoroutines();
    }
}
