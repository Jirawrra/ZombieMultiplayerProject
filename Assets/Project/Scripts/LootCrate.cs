
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(Collider))]
public class LootCrate : NetworkBehaviour
{
    private bool m_HasBeenCollected;

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer || m_HasBeenCollected)
            return;

        PlayerWeaponManager weaponManager =
            other.GetComponentInParent<PlayerWeaponManager>();

        if (weaponManager == null)
            return;

        List<int> availableWeapons = new List<int>();

        for (int i = 0; i < weaponManager.CatalogCount; i++)
        {
            if (weaponManager.GetWeaponData(i) != null)
                availableWeapons.Add(i);
        }

        if (availableWeapons.Count == 0)
            return;

        int randomIndex = Random.Range(
            0,
            availableWeapons.Count
        );

        int weaponIndex = availableWeapons[randomIndex];

        WeaponData weaponData =
            weaponManager.GetWeaponData(weaponIndex);

        if (weaponData == null)
            return;

        // New weapons receive their configured starting ammo.
        // Duplicate weapons receive their configured ammo pickup amount.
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
