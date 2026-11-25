
using UnityEngine;

[RequireComponent(typeof(ZombieBrain))]
public class ZombiePerception : MonoBehaviour
{
    private ZombieBrain m_Brain;
    private float m_NextCheckTime;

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

        // Keep tracking an existing target.
        if (blackboard.HasTarget)
        {
            Transform currentTarget = blackboard.Target;

            if (currentTarget != null &&
                currentTarget.gameObject.activeInHierarchy)
            {
                blackboard.UpdateLastKnownPosition();

                blackboard.IsChasing = true;
                return true;
            }

            // Target is no longer available.
            blackboard.ClearTarget();
            return true;
        }

        // Acquire a new target.
        ZombieWorldManager manager =
            ZombieWorldManager.Instance;

        if (manager == null)
            return false;

        Transform nearestPlayer =
            manager.GetNearestPlayer(
                transform.position,
                m_Brain.Config.DetectionRange
            );

        if (nearestPlayer == null)
            return false;

        blackboard.SetTarget(nearestPlayer);
        blackboard.IsChasing = true;

        Debug.Log(
            $"{name}: Detected player {nearestPlayer.name}. " +
            $"HasTarget = {blackboard.HasTarget}",
            this
        );

        return true;

    }

    private void OnDrawGizmosSelected()
    {
        ZombieBrain brain = GetComponent<ZombieBrain>();

        if (brain == null || brain.Config == null)
            return;

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position,
            brain.Config.DetectionRange
        );
    }
}
