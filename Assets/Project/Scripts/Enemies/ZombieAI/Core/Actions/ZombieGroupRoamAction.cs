
using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using UnityEngine.AI;

using Action = Unity.Behavior.Action;
using Status = Unity.Behavior.Node.Status;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Zombie Group Roam",
    story: "Moves the zombie around its assigned group anchor using [Zombie]",
    category: "Zombie",
    id: "zombie-group-roam-action"
)]
public partial class ZombieGroupRoamAction : Action
{
    [SerializeReference]
    public BlackboardVariable<ZombieBrain> Zombie;

    private bool m_IsWaiting;
    private float m_NextDecisionTime;

    protected override Status OnStart()
    {
        if (Zombie?.Value == null)
            return Status.Failure;

        m_IsWaiting = false;

        return ChooseDestination()
            ? Status.Running
            : Status.Failure;
    }

    protected override Status OnUpdate()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null)
            return Status.Failure;

        if (zombie.Blackboard.IsMovementLocked)
            return Status.Running;

        if (m_IsWaiting)
        {
            if (Time.time < m_NextDecisionTime)
                return Status.Running;

            m_IsWaiting = false;

            return ChooseDestination()
                ? Status.Running
                : Status.Failure;
        }

        if (zombie.Movement.HasReachedDestination)
        {
            zombie.Movement.StopMovement();

            m_IsWaiting = true;

            m_NextDecisionTime = Time.time +
                UnityEngine.Random.Range(
                    zombie.Config.WanderPauseMin,
                    zombie.Config.WanderPauseMax
                );
        }

        return Status.Running;
    }

    private bool ChooseDestination()
    {
        ZombieBrain zombie = Zombie.Value;

        ZombieWorldManager manager =
            ZombieWorldManager.Instance;

        if (manager == null)
            return false;

        Vector3 destination =
            manager.GetGroupRoamDestination(
                zombie.Blackboard.GroupId
            );

        if (!NavMesh.SamplePosition(
            destination,
            out NavMeshHit hit,
            zombie.Config.WanderRadius,
            NavMesh.AllAreas))
        {
            return false;
        }

        zombie.Movement.ResumeMovement();

        return zombie.Movement.SetDestination(hit.position);
    }

    protected override void OnEnd()
    {
        m_IsWaiting = false;

        if (Zombie?.Value != null)
            Zombie.Value.Movement.StopMovement();
    }
}
