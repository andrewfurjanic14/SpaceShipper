using System;
using UnityEngine;

public enum WeaponStat { Damage, FireRate, ProjectileSpeed, ProjectileLifetime, SpreadDegrees, EnergyCost }
public enum ModOp { Add, Multiply }

[Serializable]
public struct StatModifier
{
    public WeaponStat Stat;
    public ModOp Op;
    public float Value;
}

[CreateAssetMenu(fileName = "WeaponUpgrade", menuName = "Scriptable Objects/Weapon Upgrade")]
public class WeaponUpgrade : ScriptableObject
{
    public string Name;
    public string Description;
    public StatModifier[] Modifiers;
}