
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(ZombieBrain))]
public class ZombieAIDebugGizmos : MonoBehaviour
{
    [Header("Debug Display")]
    [SerializeField] private bool m_ShowLabel = true;
    [SerializeField] private float m_LabelHeight = 2.5f;

    [Header("Perception Gizmos")]
    [SerializeField] private bool m_ShowDetectionRadius = true;
    [SerializeField] private bool m_ShowAttackRadius = true;
    [SerializeField] private bool m_ShowHearingRadius = true;
    [SerializeField] private bool m_ShowLastKnownPosition = true;
    [SerializeField] private bool m_ShowForwardDirection = true;
    [SerializeField] private bool m_ShowVisionCone = true;

    [Header("Hearing Gizmo Settings")]
    [SerializeField] private Color m_HearingColor = Color.green;

    private ZombieBrain m_Brain;
    private ZombiePerception m_Perception;

    private void Awake()
    {
        InitializeReferences();
    }

    private void InitializeReferences()
    {
        if (m_Brain == null)
            m_Brain = GetComponent<ZombieBrain>();

        if (m_Perception == null)
            m_Perception = GetComponent<ZombiePerception>();
    }

#if UNITY_EDITOR

    private void OnDrawGizmos()
    {
        InitializeReferences();

        if (m_Brain == null || m_Brain.Config == null)
            return;

        DrawPerceptionGizmos();

        if (m_ShowLabel && m_Brain.Blackboard != null)
        {
            Handles.Label(
                transform.position + Vector3.up * m_LabelHeight,
                GetCurrentState(m_Brain.Blackboard),
                GetLabelStyle()
            );
        }
    }

    private void DrawPerceptionGizmos()
    {
        if (m_ShowDetectionRadius)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Brain.Config.DetectionRange
            );
        }

        if (m_ShowAttackRadius)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Brain.Config.AttackRange
            );
        }

        // Hearing radius
        if (m_ShowHearingRadius)
        {
            Gizmos.color = m_HearingColor;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Brain.Config.HearingRange
            );
        }

        if (m_Brain.Blackboard != null &&
            m_ShowLastKnownPosition &&
            m_Brain.Blackboard.LastKnownPosition != Vector3.zero)
        {
            Vector3 lastKnownPosition =
                m_Brain.Blackboard.LastKnownPosition;

            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(lastKnownPosition, 0.25f);

            Gizmos.DrawLine(
                transform.position,
                lastKnownPosition
            );
        }

        if (m_ShowForwardDirection &&
            m_Perception != null &&
            m_Perception.VisualModel != null)
        {
            Gizmos.color = Color.blue;

            Gizmos.DrawRay(
                m_Perception.VisualModel.position,
                m_Perception.VisualModel.forward * 3f
            );
        }

        if (m_ShowVisionCone)
        {
            DrawVisionCone();
        }
    }

    private void DrawVisionCone()
    {
        if (m_Perception == null ||
            m_Perception.VisualModel == null)
            return;

        float range = m_Brain.Config.DetectionRange;
        float halfAngle = m_Brain.Config.FieldOfViewAngle * 0.5f;

        Vector3 origin = m_Perception.VisualModel.position;
        Vector3 forward = m_Perception.VisualModel.forward;

        Gizmos.color = new Color(1f, 1f, 0f, 0.8f);

        Vector3 leftDirection =
            Quaternion.Euler(0f, -halfAngle, 0f) * forward;

        Vector3 rightDirection =
            Quaternion.Euler(0f, halfAngle, 0f) * forward;

        Gizmos.DrawRay(origin, leftDirection * range);
        Gizmos.DrawRay(origin, rightDirection * range);

        int segments = 30;

        Vector3 previousPoint =
            origin + leftDirection * range;

        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Lerp(
                -halfAngle,
                halfAngle,
                i / (float)segments
            );

            Vector3 direction =
                Quaternion.Euler(0f, angle, 0f) * forward;

            Vector3 currentPoint = origin + direction * range;

            Gizmos.DrawLine(previousPoint, currentPoint);

            previousPoint = currentPoint;
        }
    }

    private string GetCurrentState(ZombieBlackboard blackboard)
    {
        if (blackboard.HasTarget && blackboard.IsTargetInAttackRange)
            return "ATTACKING";

        if (blackboard.HasTarget)
            return "CHASING";

        if (blackboard.IsInvestigating)
            return "INVESTIGATING";

        if (blackboard.IsSearching)
            return "SEARCHING";

        if (blackboard.IsGroupRoamer)
            return "GROUP ROAMING";

        return "WANDERING";
    }

    private GUIStyle GetLabelStyle()
    {
        GUIStyle style = new GUIStyle(EditorStyles.boldLabel);

        style.fontSize = 14;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = Color.white;

        return style;
    }

#endif
}
