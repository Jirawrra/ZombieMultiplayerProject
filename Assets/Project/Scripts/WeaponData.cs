
using UnityEngine;

[CreateAssetMenu(fileName = "WeaponData", menuName = "Weapons/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("Equipment")]
    public GameObject WeaponPrefab;

    [Header("Weapon Stats")]
    public string WeaponName = "Pistol";
    public float Damage = 25f;
    public float FireRate = 0.25f;
    public float ShootRange = 20f;

    [Header("Ammo")]
    public int MaxAmmo = 90;
    public int StartingAmmo = 30;
    public int AmmoPickupAmount = 15;

    [Header("Knockback")]
    public float KnockbackForce = 2.5f;
    public float KnockbackDuration = 0.15f;

    [Header("Visual Effects")]
    public GameObject MuzzleFlashPrefab;
    public Material TracerMaterial;
    public GameObject ImpactEffectPrefab;

    [Header("Recoil")]
    public float RecoilDistance = 0.08f;
    public float RecoilRecoverySpeed = 12f;

    [Header("Firing Feel")]
    public float FireMovementLockDuration = 0.03f;
    public float FireMovementSpeedMultiplier = 0.75f;
}
