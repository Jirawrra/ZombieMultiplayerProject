
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(BossBlackboard))]
public class BossAIDebugGizmos : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BossBlackboard m_Blackboard;
    [SerializeField] private BossPerception m_Perception;
    [SerializeField] private BossCombat m_Combat;
    [SerializeField] private BossMovement m_Movement;

    [Header("Display")]
    [SerializeField] private bool m_ShowRuntimeInfo = true;
    [SerializeField] private bool m_ShowSceneLabel = true;
    [SerializeField] private bool m_ShowGizmos = true;
    [SerializeField] private bool m_ShowLastKnownPosition = true;
    [SerializeField] private bool m_ShowChargeGizmos = true;

    [Header("Gizmo Colors")]
    [SerializeField] private Color m_DetectionColor = Color.yellow;
    [SerializeField] private Color m_MeleeRangeColor = Color.red;
    [SerializeField] private Color m_MeleeAoeColor = Color.magenta;
    [SerializeField] private Color m_ThrowRangeColor = Color.cyan;
    [SerializeField] private Color m_ChargeRangeColor = new Color(1f, 0.5f, 0f);
    [SerializeField] private Color m_TargetColor = Color.green;
    [SerializeField] private Color m_LastKnownColor = Color.blue;
    [SerializeField] private Color m_ChargeTargetColor = Color.white;

    [Header("Gizmo Appearance")]
    [SerializeField, Min(0f)] private float m_TargetMarkerRadius = 0.5f;
    [SerializeField, Min(0f)] private float m_ChargeTargetMarkerRadius = 0.6f;
    [SerializeField, Min(0f)] private float m_LabelHeight = 2.5f;

    private float m_TargetDistance = -1f;

    private void Awake()
    {
        FindReferences();
    }

    private void FindReferences()
    {
        if (m_Blackboard == null)
            m_Blackboard = GetComponent<BossBlackboard>();

        if (m_Perception == null)
            m_Perception = GetComponent<BossPerception>();

        if (m_Combat == null)
            m_Combat = GetComponent<BossCombat>();

        if (m_Movement == null)
            m_Movement = GetComponent<BossMovement>();
    }

    private void Update()
    {
        if (m_Blackboard == null)
            return;

        m_TargetDistance = m_Blackboard.Target != null
            ? Vector3.Distance(transform.position, m_Blackboard.Target.position)
            : -1f;
    }

    private void OnDrawGizmos()
    {
        if (!m_ShowGizmos)
            return;

        FindReferences();

        if (m_Perception != null)
        {
            Gizmos.color = m_DetectionColor;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Perception.DetectionRange
            );
        }

        if (m_Combat != null)
        {
            Gizmos.color = m_MeleeRangeColor;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Combat.AttackTriggerRange
            );

            Gizmos.color = m_ThrowRangeColor;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Combat.ThrowTriggerRange
            );

            Gizmos.color = m_ChargeRangeColor;

            if (m_ShowChargeGizmos)
            {
                Gizmos.DrawWireSphere(
                    transform.position,
                    m_Combat.ChargeTriggerRange
                );
            }

            Gizmos.color = m_MeleeAoeColor;
            Gizmos.DrawWireSphere(
                transform.position,
                m_Combat.AttackAoeRadius
            );
        }

        if (m_Blackboard == null)
            return;

        if (m_Blackboard.Target != null)
        {
            Gizmos.color = m_TargetColor;
            Gizmos.DrawLine(transform.position, m_Blackboard.Target.position);
            Gizmos.DrawWireSphere(
                m_Blackboard.Target.position,
                m_TargetMarkerRadius
            );
        }

        if (m_ShowLastKnownPosition && !m_Blackboard.HasTarget)
        {
            Gizmos.color = m_LastKnownColor;
            Gizmos.DrawWireSphere(
                m_Blackboard.LastKnownPosition,
                m_TargetMarkerRadius
            );
            Gizmos.DrawLine(
                transform.position,
                m_Blackboard.LastKnownPosition
            );
        }

        DrawChargeTarget();
    }

    private void DrawChargeTarget()
    {
        if (!m_ShowChargeGizmos || m_Combat == null)
            return;

        Vector3 targetPosition = m_Combat.ChargeTargetPosition;

        if (targetPosition == Vector3.zero)
            return;

        Gizmos.color = m_ChargeTargetColor;
        Gizmos.DrawLine(transform.position, targetPosition);
        Gizmos.DrawWireSphere(
            targetPosition,
            m_ChargeTargetMarkerRadius
        );
    }

    private void OnGUI()
    {
        if (!Application.isPlaying ||
            !m_ShowRuntimeInfo ||
            m_Blackboard == null)
            return;

        FindReferences();

        GUILayout.BeginArea(
            new Rect(15f, 15f, 310f, 460f),
            GUI.skin.box
        );

        GUILayout.Label("=== BOSS DEBUG ===");
        GUILayout.Label("State: " + m_Blackboard.State);
        GUILayout.Label(
            "Target: " +
            (m_Blackboard.Target != null
                ? m_Blackboard.Target.name
                : "None")
        );

        GUILayout.Label(
            "Target Distance: " +
            (m_TargetDistance >= 0f
                ? m_TargetDistance.ToString("F2")
                : "N/A")
        );

        GUILayout.Space(8f);
        GUILayout.Label("=== STATUS ===");
        GUILayout.Label("Has Target: " + m_Blackboard.HasTarget);
        GUILayout.Label("Enraged: " + m_Blackboard.IsEnraged);

        if (m_Combat != null)
        {
            GUILayout.Label("Combat Busy: " + m_Combat.IsBusy);
            GUILayout.Label("Charge Windup: " + m_Combat.IsChargeWindup);
            GUILayout.Label("Charge Recovery: " + m_Combat.IsChargeRecovery);
            GUILayout.Label(
                "Charge Cooldown: " +
                m_Combat.ChargeCooldownRemaining.ToString("F1") + "s"
            );
        }

        if (m_Movement != null)
        {
            GUILayout.Space(8f);
            GUILayout.Label("=== MOVEMENT ===");
            GUILayout.Label("Is Charging: " + m_Movement.IsCharging);
            GUILayout.Label(
                "Movement Speed: " + m_Movement.CurrentSpeed.ToString("F1")
            );
            GUILayout.Label(
                "Charge Speed: " + m_Movement.ChargeSpeed.ToString("F1")
            );
        }

        GUILayout.EndArea();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!m_ShowSceneLabel)
            return;

        FindReferences();

        if (m_Blackboard == null)
            return;

        string targetName = m_Blackboard.Target != null
            ? m_Blackboard.Target.name
            : "None";

        string debugText =
            "BOSS\n" +
            "State: " + m_Blackboard.State + "\n" +
            "Target: " + targetName + "\n" +
            "Enraged: " + m_Blackboard.IsEnraged;

        Handles.Label(
            transform.position + Vector3.up * m_LabelHeight,
            debugText
        );
    }
#endif
}
