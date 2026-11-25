using UnityEngine;

public class ZombieBlackboard
{
    public Transform Target { get; private set; }

    public Vector3 LastKnownPosition { get; private set; }

    public bool HasTarget { get; private set; }

    public bool IsTargetInAttackRange { get; set; }

    public bool IsChasing { get; set; }

    public bool IsGroupRoamer { get; set; }

    public bool IsForcedChaser { get; set; }

    public bool IsMovementLocked { get; set; }

    public int GroupId { get; set; }

    public void SetTarget(Transform target)
    {
        Target = target;
        HasTarget = target != null;

        if (target != null)
            UpdateLastKnownPosition();
    }

    public void UpdateLastKnownPosition()
    {
        if (Target == null)
            return;

        LastKnownPosition = Target.position;
    }

    public void ClearTarget()
    {
        Target = null;
        HasTarget = false;
        IsChasing = false;
    }
}