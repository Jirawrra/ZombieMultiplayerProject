
using UnityEngine;

[CreateAssetMenu(fileName = "WeaponData", menuName = "Weapons/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("Weapon Stats")]
    public string WeaponName = "Pistol";
    public float Damage = 25f;
    public float FireRate = 0.25f;
    public float ShootRange = 20f;

    [Header("Visual Effects")]
    public GameObject MuzzleFlashPrefab;
    public Material TracerMaterial;
    public GameObject ImpactEffectPrefab;

    [Header("Recoil")]
    public float RecoilDistance = 0.08f;
    public float RecoilRecoverySpeed = 12f;
}
