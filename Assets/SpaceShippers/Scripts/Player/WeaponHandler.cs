using System.Collections.Generic;
using UnityEngine;

public class WeaponHandler : MonoBehaviour
{
    [SerializeField] private CraftingUI _craftingUI;
    private Shooter _shooter;
    private Dictionary<Weapon, WeaponInstance> _weaponInstances = new();

    private void OnEnable() => _craftingUI.Crafted += OnCrafted;
    private void OnDisable() => _craftingUI.Crafted -= OnCrafted;

    private void Awake()
    {
        _shooter = GetComponent<Shooter>();
    }

    public void OnWeaponEquipped(Weapon weapon)
    {
        _shooter.EquipWeapon(_weaponInstances[weapon]);
    }

    private void OnCrafted(Craftable craftable, int level)
    {
        if (craftable is not WeaponCraftable wc) return;

        var weapon = wc.Weapon;
        if (level == 1) // Crafted for first time (no upgrades yet)
        {
            _weaponInstances.Add(weapon, new WeaponInstance(weapon));
        } 
        else
        {
            var upgrade = wc.WeaponUpgrades[level - 2]; // First Upgrade is level 2
            _weaponInstances[weapon].AddUpgrade(upgrade);
        }
    }
}
