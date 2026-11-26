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

    public bool IsSearching { get; set; }

    public float SearchEndTime { get; set; }

    public bool IsInvestigating { get; set; }


    public void SetTarget(Transform target)
    {
        Target = target;
        HasTarget = target != null;

        if (target != null)
        {
            UpdateLastKnownPosition();


            IsInvestigating = false;
            IsSearching = false;
        }
    }

    public void UpdateLastKnownPosition()
    {
        if (Target == null)
            return;

        LastKnownPosition = Target.position;
    }
    public void ClearTarget()
    {
        if (!HasTarget)
            return;

        Target = null;
        HasTarget = false;
        IsChasing = false;
        IsTargetInAttackRange = false;

        IsInvestigating = true;
        IsSearching = false;
    }

    public void BeginSearch(float duration)
    {
        IsChasing = false;
        IsInvestigating = false;
        IsSearching = true;

        SearchEndTime = Time.time + duration;
    }

    public void EndSearch()
    {
        IsSearching = false;
        SearchEndTime = 0f;
    }

    public void SetHeardPosition(Vector3 position)
    {
        // Don't interrupt an active chase.
        if (HasTarget)
            return;

        LastKnownPosition = position;

        IsChasing = false;
        IsInvestigating = true;
        IsSearching = false;

        SearchEndTime = 0f;
    }
}