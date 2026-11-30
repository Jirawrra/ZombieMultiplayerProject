
using UnityEngine;

public class BossPerception : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField, Min(0f)]
    private float m_DetectionRange = 30f;

    public float DetectionRange => m_DetectionRange;

    private BossBlackboard m_Blackboard;

    private void Awake()
    {
        m_Blackboard = GetComponent<BossBlackboard>();
    }

    public void UpdateTarget()
    {
        if (m_Blackboard == null)
            return;

        ZombieWorldManager manager =
            ZombieWorldManager.Instance;

        if (manager == null)
        {
            ClearTarget();
            return;
        }

        Transform target =
            manager.GetNearestPlayer(transform.position);

        if (target == null)
        {
            ClearTarget();
            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            target.position
        );

        if (distance > m_DetectionRange)
        {
            ClearTarget();
            return;
        }

        m_Blackboard.Target = target;
        m_Blackboard.LastKnownPosition = target.position;
        m_Blackboard.HasTarget = true;
    }

    private void ClearTarget()
    {
        m_Blackboard.Target = null;
        m_Blackboard.HasTarget = false;
    }
}
