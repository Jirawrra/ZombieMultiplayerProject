
using UnityEngine;

[RequireComponent(typeof(ZombieBrain))]
public class ZombiePerception : MonoBehaviour
{
    [Header("Vision")]
    [SerializeField] private Transform m_VisionOrigin;
    [SerializeField] private Transform m_VisualModel;

    private ZombieBrain m_Brain;
    private float m_NextCheckTime;

    private float m_LostTargetTimer;

    public Transform VisionOrigin => m_VisionOrigin;
    public Transform VisualModel => m_VisualModel;

    private void Awake()
    {
        m_Brain = GetComponent<ZombieBrain>();
    }

    public bool Tick()
    {
        if (m_Brain == null ||
            !m_Brain.IsServer ||
            m_Brain.Blackboard == null ||
            m_Brain.Config == null)
        {
            return false;
        }

        if (Time.time < m_NextCheckTime)
            return false;

        m_NextCheckTime =
            Time.time + m_Brain.Config.TargetCheckInterval;

        ZombieBlackboard blackboard = m_Brain.Blackboard;

        // Check the existing target.
        if (blackboard.HasTarget)
        {
            Transform currentTarget = blackboard.Target;

            // Target is no longer available.
            if (currentTarget == null ||
                !currentTarget.gameObject.activeInHierarchy)
            {
                blackboard.ClearTarget();
                return true;
            }

            float distanceSqr =
                (currentTarget.position - transform.position).sqrMagnitude;

            float detectionRange = m_Brain.Config.DetectionRange;

            // Forced chasers continue pursuing active targets.
            bool isOutsideRange =
                distanceSqr > detectionRange * detectionRange;

            if (isOutsideRange && !blackboard.IsForcedChaser)
            {
                blackboard.ClearTarget();
                return true;
            }

            // Target is still detected.
            // Check whether the current target is still visible.
            bool isVisible =
                IsInsideFieldOfView(currentTarget) &&
                HasLineOfSight(currentTarget);

            if (isVisible)
            {
                m_LostTargetTimer = 0f;

                blackboard.UpdateLastKnownPosition();

                return false;
            }

            // Target is temporarily out of sight.
            if (m_LostTargetTimer <= 0f)
            {
                m_LostTargetTimer = Time.time;
            }

            // Wait before giving up on the target.
            float lostDuration = Time.time - m_LostTargetTimer;

            if (lostDuration < m_Brain.Config.LostTargetGracePeriod)
                return false;

            // Target has been lost.
            m_LostTargetTimer = 0f;

            blackboard.ClearTarget();

            return true;
        }

        // Acquire a new target.
        ZombieWorldManager manager = ZombieWorldManager.Instance;

        if (manager == null)
            return false;

        Transform visiblePlayer = null;
        float closestDistanceSqr = float.MaxValue;

        for (int i = 0; i < manager.PlayerCount; i++)
        {
            Transform player = manager.GetPlayerAt(i);

            if (player == null || !player.gameObject.activeInHierarchy)
                continue;

            float distanceSqr =
                (player.position - transform.position).sqrMagnitude;

            float detectionRange = m_Brain.Config.DetectionRange;

            if (distanceSqr > detectionRange * detectionRange)
                continue;

            if (!IsInsideFieldOfView(player))
                continue;

            if (!HasLineOfSight(player))
                continue;


            if (distanceSqr < closestDistanceSqr)
            {
                closestDistanceSqr = distanceSqr;
                visiblePlayer = player;
            }
        }

        if (visiblePlayer == null)
            return false;

        m_LostTargetTimer = 0f;
        blackboard.SetTarget(visiblePlayer);

        Debug.Log($"{name}: Detected player {visiblePlayer.name}.", this);

        return true;


    }

    private bool HasLineOfSight(Transform target)
    {
        if (m_VisionOrigin == null || target == null)
            return false;

        Vector3 direction =
            target.position - m_VisionOrigin.position;

        float distance = direction.magnitude;

        if (distance <= 0f)
            return true;

        direction /= distance;

        if (Physics.Raycast(
            m_VisionOrigin.position,
            direction,
            out RaycastHit hit,
            distance,
            m_Brain.Config.VisionBlockerMask,
            QueryTriggerInteraction.Ignore))
        {
            // Something is blocking the zombie's vision.
            return false;
        }

        return true;
    }

    private bool IsInsideFieldOfView(Transform target)

    {
        if (m_VisualModel == null || target == null)
            return false;

        Vector3 directionToTarget =
            (target.position - m_VisualModel.position).normalized;

        float angle = Vector3.Angle(
            m_VisualModel.forward,
            directionToTarget
        );

        return angle <= m_Brain.Config.FieldOfViewAngle * 0.5f;
    }


    private void OnEnable()
    {
        GunshotNoise.GunshotEmitted += OnGunshotHeard;
    }

    private void OnDisable()
    {
        GunshotNoise.GunshotEmitted -= OnGunshotHeard;
    }

    private void OnGunshotHeard(
        Vector3 gunshotPosition,
        float noiseRadius)
    {
        if (m_Brain == null ||
            !m_Brain.IsServer ||
            m_Brain.Blackboard == null ||
            m_Brain.Config == null)
            return;

        ZombieBlackboard blackboard = m_Brain.Blackboard;

        if (blackboard.HasTarget)
            return;

        // Use the smaller of the weapon's noise radius
        // and this zombie's hearing range.
        float effectiveRange = Mathf.Min(
            noiseRadius,
            m_Brain.Config.HearingRange
        );

        float distanceSqr =
            (gunshotPosition - transform.position).sqrMagnitude;

        if (distanceSqr > effectiveRange * effectiveRange)
            return;

        blackboard.SetHeardPosition(gunshotPosition);

        Debug.Log(
            $"{name}: Heard gunshot from {gunshotPosition}.",
            this
        );
    }

}
