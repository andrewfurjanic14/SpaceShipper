using UnityEngine;

[CreateAssetMenu(fileName = "StatCraftable", menuName = "Scriptable Objects/Craftable/StatCraftable")]
public class StatCraftable : Craftable
{
    public enum Kind
    {
        Health, 
        Attack, 
        SpecialAttack, 
        Speed, 
        CargoShipHealth,
    }
    public Kind Stat;
}
