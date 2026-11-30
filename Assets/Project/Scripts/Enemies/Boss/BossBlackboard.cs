
using UnityEngine;

public enum BossState
{
    Idle,
    Wandering,
    Chasing,
    Attacking,
    Charging,
    Blocking,
    Recovering,
    Summoning,
    Dead
}

public class BossBlackboard : MonoBehaviour
{
    [Header("Target")]
    public Transform Target;
    public Vector3 LastKnownPosition;
    public bool HasTarget;

    [Header("Boss State")]
    public BossState State = BossState.Idle;
    public bool IsEnraged;
}
