
using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;

using Action = Unity.Behavior.Action;
using Status = Unity.Behavior.Node.Status;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Zombie Search",
    story: "Looks around at the last known player position using [Zombie]",
    category: "Zombie",
    id: "zombie-search-action"
)]
public partial class ZombieSearchAction : Action
{
    [SerializeReference]
    public BlackboardVariable<ZombieBrain> Zombie;

    private ZombieAnimation m_Animation;

    private float m_NextLookTime;
    private bool m_LookLeftNext;
    private bool m_IsWaitingForLook;

    private const float LookInterval = 1.5f;
    private const float InitialLookDelay = 1f;

    protected override Status OnStart()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null ||
            zombie.Blackboard == null ||
            zombie.Movement == null)
            return Status.Failure;

        m_Animation = zombie.GetComponent<ZombieAnimation>();

        if (m_Animation == null)
        {
            Debug.LogWarning(
                $"{zombie.name}: ZombieAnimation component is missing.",
                zombie
            );

            return Status.Failure;
        }

        zombie.Movement.HoldPosition();

        m_LookLeftNext = true;
        m_IsWaitingForLook = false;

        m_NextLookTime = Time.time + InitialLookDelay;

        m_Animation.PlaySearchIdle();

        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null)
            return Status.Failure;

        ZombieBlackboard blackboard = zombie.Blackboard;

        if (blackboard.HasTarget || !blackboard.IsSearching)
            return Status.Failure;

        if (Time.time >= blackboard.SearchEndTime)
        {
            blackboard.EndSearch();
            m_Animation.PlaySearchIdle();

            Debug.Log(
                $"{zombie.name}: Search finished. Returning to roaming.",
                zombie
            );

            return Status.Success;
        }

        // Wait until the current look animation has finished.
        if (m_IsWaitingForLook)
        {
            if (!m_Animation.IsSearchLookFinished)
                return Status.Running;

            m_IsWaitingForLook = false;
            m_NextLookTime = Time.time + LookInterval;
        }

        // Start the next look animation when ready.
        if (Time.time >= m_NextLookTime)
        {
            bool lookLeft = m_LookLeftNext;

            if (!m_Animation.PlaySearchLook(lookLeft))
                return Status.Failure;

            m_LookLeftNext = !m_LookLeftNext;
            m_IsWaitingForLook = true;
        }

        return Status.Running;
    }

    protected override void OnEnd()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null)
            return;

        m_Animation?.PlaySearchIdle();

        if (!zombie.Blackboard.IsMovementLocked)
            zombie.Movement.ResumeMovement();
    }
}
