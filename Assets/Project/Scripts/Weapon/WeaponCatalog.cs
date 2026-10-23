
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "WeaponCatalog",
    menuName = "Weapons/Weapon Catalog"
)]
public class WeaponCatalog : ScriptableObject
{
    [SerializeField] private List<WeaponData> m_Weapons = new();

    public int Count => m_Weapons.Count;

    public WeaponData GetWeapon(int index)
    {
        if (index < 0 || index >= m_Weapons.Count)
            return null;

        return m_Weapons[index];
    }
    
}
