using SpaceShippers.Scripts.Player;
using UnityEngine;

public class StatHandler : MonoBehaviour
{
    [SerializeField] private CraftingUI _craftingUI;
    private PlayerStats _stats;

    public void Initialize(PlayerStats stats)
    {
        _stats = stats;
    }

    private void OnEnable() => _craftingUI.Crafted += OnCrafted;
    private void OnDisable() => _craftingUI.Crafted -= OnCrafted;

    private void OnCrafted(Craftable craftable, int level)
    {
        if (craftable is WeaponCraftable w)
        {
            
            return; 
        }
        
        if (craftable is not StatCraftable s) return;

        switch (s.Stat)
        {
            case StatCraftable.Kind.Health:
                _stats.IncrementHealthLevel(); 
                break;
            case StatCraftable.Kind.Attack:
                _stats.IncrementAttackLevel(); 
                break;
            case StatCraftable.Kind.SpecialAttack: 
                _stats.IncrementSpecialAttackLevel(); 
                break;
            case StatCraftable.Kind.CargoShipHealth:
                _stats.IncrementCargoShipHealthLevel();
                break; 
            default: 
                break;
        }
    }
}
