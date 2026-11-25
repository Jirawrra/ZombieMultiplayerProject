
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

    private float m_NextAttackTime;

    protected override Status OnStart()
    {
        if (Zombie?.Value == null)
            return Status.Failure;

        m_NextAttackTime = Time.time;

        Debug.Log($"[Attack] {Zombie.Value.name} started attacking.");

        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        ZombieBrain zombie = Zombie?.Value;

        if (zombie == null || zombie.Blackboard == null)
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

        if (Time.time >= m_NextAttackTime)
        {
            IDamageable damageable = target.GetComponent<IDamageable>();

            if (damageable == null)
                return Status.Failure;

            damageable.TakeDamage(zombie.Config.AttackDamage);

            m_NextAttackTime = Time.time + zombie.Config.AttackCooldown;

            Debug.Log(
                $"[Attack] {zombie.name} damaged {target.name} " +
                $"for {zombie.Config.AttackDamage} damage."
            );
        }

        return Status.Running;
    }

    protected override void OnEnd()
    {
        // No movement cleanup is needed here.
    }
}
