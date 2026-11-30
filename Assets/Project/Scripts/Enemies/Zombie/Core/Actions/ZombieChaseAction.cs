
using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using UnityEngine.AI;

using Action = Unity.Behavior.Action;
using Status = Unity.Behavior.Node.Status;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Zombie Chase",
    story: "Chases the detected player using [Zombie]",
    category: "Zombie",
    id: "zombie-chase-action"
)]
public partial class ZombieChaseAction : Action
{
    [SerializeReference]
    public BlackboardVariable<ZombieBrain> Zombie;

    private float m_NextPathUpdateTime;
    private float m_NextDebugTime;

    protected override Status OnStart()
    {
        if (Zombie?.Value == null)
            return Status.Failure;

        ZombieBrain zombie = Zombie.Value;

        if (!Zombie.Value.Blackboard.IsMovementLocked)
            Zombie.Value.Movement.ResumeMovement();

        m_NextPathUpdateTime = 0f;
        m_NextDebugTime = 0f;

        Debug.Log($"[Chase] {zombie.name} started chasing.");

        return Status.Running;
    }
    protected override Status OnUpdate()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null)
            return Status.Failure;

        Debug.Log($"[Chase] {zombie.name} OnUpdate executing.");

        if (zombie.Blackboard.IsMovementLocked)
            return Status.Running;

        Transform target = zombie.Blackboard.Target;

        if (target == null || !target.gameObject.activeInHierarchy)
            return Status.Failure;

        zombie.Blackboard.IsChasing = true;

        float distance =
            Vector3.Distance(zombie.transform.position, target.position);

        float pathInterval =
            distance <= zombie.Config.FarDistance
                ? zombie.Config.NearPathInterval
                : zombie.Config.FarPathInterval;

        if (Time.time >= m_NextPathUpdateTime)
        {
            bool destinationSet =
                zombie.Movement.SetDestination(target.position);

            m_NextPathUpdateTime = Time.time + pathInterval;

            Debug.Log(
                $"[Chase] {zombie.name} | " +
                $"Destination Set: {destinationSet} | " +
                $"Target Distance: {distance:F2}"
            );
        }

        // Print NavMesh diagnostics once per second.
        if (Time.time >= m_NextDebugTime)
        {
            NavMeshAgent agent = zombie.Movement.Agent;

            if (agent != null)
            {
                Debug.Log(
                    $"[NavMesh Diagnostic] {zombie.name}\n" +
                    $"Enabled: {agent.enabled}\n" +
                    $"On NavMesh: {agent.isOnNavMesh}\n" +
                    $"Is Stopped: {agent.isStopped}\n" +
                    $"Has Path: {agent.hasPath}\n" +
                    $"Path Pending: {agent.pathPending}\n" +
                    $"Path Status: {agent.pathStatus}\n" +
                    $"Remaining Distance: {agent.remainingDistance:F2}\n" +
                    $"Velocity: {agent.velocity.magnitude:F2}\n" +
                    $"Speed: {agent.speed:F2}",
                    zombie
                );
            }

            m_NextDebugTime = Time.time + 1f;
        }

        return Status.Running;
    }

    protected override void OnEnd()
    {
        if (Zombie?.Value == null)
            return;

        Zombie.Value.Movement.StopMovement();
    }
}
