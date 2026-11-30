
using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;

using Action = Unity.Behavior.Action;
using Status = Unity.Behavior.Node.Status;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Zombie Attack",
    story: "Attacks the current target using [Zombie]",
    category: "Zombie",
    id: "zombie-attack-action"
)]
public partial class ZombieAttackAction : Action
{
    [SerializeReference]
    public BlackboardVariable<ZombieBrain> Zombie;

    private ZombieAnimation m_Animation;
    private float m_NextAttackTime;
    private bool m_IsWaitingForPunch;

    protected override Status OnStart()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null)
            return Status.Failure;

        m_Animation = zombie.GetComponent<ZombieAnimation>();

        zombie.Movement.HoldPosition();

        m_NextAttackTime = Time.time;
        m_IsWaitingForPunch = false;

        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null || m_Animation == null)
            return Status.Failure;

        if (zombie.Blackboard.IsMovementLocked)
            return Status.Running;

        Transform target = zombie.Blackboard.Target;

        if (target == null || !target.gameObject.activeInHierarchy)
            return Status.Failure;

        float distance = Vector3.Distance(
            zombie.transform.position,
            target.position
        );

        if (distance > zombie.Config.AttackRange)
            return Status.Failure;

        if (m_IsWaitingForPunch)
        {
            if (!m_Animation.IsPunchFinished)
                return Status.Running;

            m_IsWaitingForPunch = false;
            m_NextAttackTime = Time.time + zombie.Config.AttackCooldown;
        }

        if (Time.time >= m_NextAttackTime)
        {
            m_Animation.SetAttacking(true);
            m_IsWaitingForPunch = true;
        }

        return Status.Running;
    }

    protected override void OnEnd()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (m_Animation != null)
            m_Animation.SetAttacking(false);

        if (zombie != null &&
            zombie.Blackboard != null &&
            !zombie.Blackboard.IsMovementLocked)
        {
            zombie.Movement.HoldPosition();
        }

        m_IsWaitingForPunch = false;
    }
}
