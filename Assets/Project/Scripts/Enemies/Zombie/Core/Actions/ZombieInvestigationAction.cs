
using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;

using Action = Unity.Behavior.Action;
using Status = Unity.Behavior.Node.Status;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Zombie Investigate",
    story: "Moves toward the last known player position using [Zombie]",
    category: "Zombie",
    id: "zombie-investigate-action"
)]
public partial class ZombieInvestigateAction : Action
{
    [SerializeReference]
    public BlackboardVariable<ZombieBrain> Zombie;

    private bool m_HasSetDestination;

    protected override Status OnStart()
    {
        ZombieBrain zombie = Zombie?.Value;

        Debug.Log(
    $"{zombie.name}: INVESTIGATE ACTION STARTED",
    zombie
);

        if (zombie == null || zombie.Blackboard == null)
            return Status.Failure;

        m_HasSetDestination = false;

        zombie.Movement.ResumeMovement();

        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        ZombieBrain zombie = Zombie?.Value;
        Debug.Log(
    $"{zombie.name}: INVESTIGATE ACTION UPDATING | " +
    $"Investigating={zombie.Blackboard.IsInvestigating}",
    zombie
);
        if (zombie == null || zombie.Blackboard == null)
            return Status.Failure;

        ZombieBlackboard blackboard = zombie.Blackboard;

        if (blackboard.HasTarget || !blackboard.IsInvestigating)
            return Status.Failure;

        if (blackboard.IsMovementLocked)
            return Status.Running;

        if (!m_HasSetDestination)
        {
            if (!zombie.Movement.SetDestination(
                blackboard.LastKnownPosition))
            {
                return Status.Running;
            }

            m_HasSetDestination = true;
        }

        if (zombie.Movement.HasReachedDestination)
        {
            zombie.Movement.HoldPosition();

            blackboard.BeginSearch(
                zombie.Config.SearchDuration
            );

            Debug.Log(
                $"{zombie.name}: Investigation complete. Starting search.",
                zombie
            );

            return Status.Success;
        }

        return Status.Running;
    }

    protected override void OnEnd()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null)
            return;

        if (zombie.Blackboard.IsSearching)
            return;

        if (!zombie.Blackboard.IsMovementLocked)
            zombie.Movement.ResumeMovement();
    }
}
