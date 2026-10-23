
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(Collider))]
public class LootCrate : NetworkBehaviour
{
    private bool m_HasBeenCollected;
    private LootCrateSpawner m_Spawner;

    public void Initialize(LootCrateSpawner spawner)
    {
        m_Spawner = spawner;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer || m_HasBeenCollected)
            return;

        if (m_Spawner == null)
            return;

        PlayerWeaponManager weaponManager =
            other.GetComponentInParent<PlayerWeaponManager>();

        if (weaponManager == null)
            return;

        LevelProgressionManager progression =
            FindFirstObjectByType<LevelProgressionManager>();

        if (progression == null || !progression.IsSpawned)
            return;

        List<int> availableWeapons = new List<int>();

        for (int i = 0; i < weaponManager.CatalogCount; i++)
        {
            if (weaponManager.GetWeaponData(i) == null)
                continue;

            if (!m_Spawner.IsWeaponUnlocked(
                i,
                progression.CurrentLevel))
                continue;

            availableWeapons.Add(i);
        }

        if (availableWeapons.Count == 0)
        {
            Debug.LogWarning(
                "LootCrate: No eligible weapons are unlocked " +
                "for the current level."
            );
            return;
        }

        int randomIndex = Random.Range(
            0,
            availableWeapons.Count
        );

        int weaponIndex = availableWeapons[randomIndex];

        WeaponData weaponData =
            weaponManager.GetWeaponData(weaponIndex);

        if (weaponData == null)
            return;

        int ammoAmount = weaponManager.OwnsWeapon(weaponIndex)
            ? weaponData.AmmoPickupAmount
            : weaponData.StartingAmmo;

        bool rewardAccepted = weaponManager.TryAddWeapon(
            weaponIndex,
            ammoAmount
        );

        if (!rewardAccepted)
            return;

        m_HasBeenCollected = true;

        if (NetworkObject.IsSpawned)
            NetworkObject.Despawn(true);
    }
}
