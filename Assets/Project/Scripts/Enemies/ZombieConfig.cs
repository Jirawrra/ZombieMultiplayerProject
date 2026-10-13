
using UnityEngine;

[CreateAssetMenu(
    fileName = "ZombieConfig",
    menuName = "Game/Zombies/Zombie Config"
)]
public class ZombieConfig : ScriptableObject
{

    [Header("Attack")]
    public int AttackDamage = 10;
    public float AttackRange = 1.5f;
    public float AttackCooldown = 1.2f;

    [Header("Movement")]
    public float MoveSpeed = 3.5f;

    [Header("Detection")]
    public float DetectionRange = 12f;
    public float TargetCheckInterval = 0.35f;

    [Header("Wandering")]
    public float WanderRadius = 7f;
    public float WanderPauseMin = 1f;
    public float WanderPauseMax = 4f;

    [Range(0f, 1f)]
    public float GroupRoamChance = 0.35f;

    [Header("Lost Target")]
    public float LostPauseDuration = 1.5f;
    public float SearchDuration = 4f;

    [Header("Performance")]
    public float AIUpdateInterval = 0.15f;
    public float NearPathInterval = 0.25f;
    public float FarPathInterval = 0.8f;
    public float FarDistance = 15f;
    public float DestinationReachDistance = 1.2f;

    [Header("Horde Movement")]
    public float ApproachRadius = 2.5f;
    public float ApproachRadiusVariation = 1f;

    [Header("Horde Coordination")]
    public float RepositionInterval = 1f;
}
