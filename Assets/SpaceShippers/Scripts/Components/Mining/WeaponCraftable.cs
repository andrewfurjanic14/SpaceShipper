using System;
using UnityEngine;

[CreateAssetMenu(fileName = "WeaponCraftable", menuName = "Scriptable Objects/Craftable/WeaponCraftable")]
public class WeaponCraftable : Craftable
{
    public Weapon Weapon;
    public WeaponUpgrade[] WeaponUpgrades;

    // Match upgrade array length to the exact number of upgrades
    private void OnValidate() 
    {
        if (WeaponUpgrades == null || WeaponUpgrades.Length != MaxLevel - 1)
        {
            Array.Resize(ref WeaponUpgrades, MaxLevel - 1);
        }
    }
}


