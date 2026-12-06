using System.Collections.Generic;

public class WeaponInstance
{
    public Weapon Base { get; }
    public Projectile ProjectilePrefab => Base.ProjectilePrefab;

    public float Damage { get; private set; }
    public float FireRate { get; private set; }
    public float ProjectileSpeed { get; private set; }
    public float ProjectileLifetime { get; private set; }
    public float SpreadDegrees { get; private set; }
    public float EnergyCost { get; private set; }

    private readonly List<WeaponUpgrade> _upgrades = new();

    public WeaponInstance(Weapon baseWeapon)
    {
        Base = baseWeapon;
        Recalculate();
    }

    public void AddUpgrade(WeaponUpgrade upgrade)
    {
        _upgrades.Add(upgrade);
        Recalculate();
    }

    private void Recalculate() 
    {
        Damage = Compute(WeaponStat.Damage, Base.Damage);
        FireRate = Compute(WeaponStat.FireRate, Base.FireRate);
        ProjectileSpeed = Compute(WeaponStat.ProjectileSpeed, Base.ProjectileSpeed);
        ProjectileLifetime = Compute(WeaponStat.ProjectileLifetime, Base.ProjectileLifetime);
        SpreadDegrees = Compute(WeaponStat.SpreadDegrees, Base.SpreadDegrees);
        EnergyCost = Compute(WeaponStat.EnergyCost, Base.EnergyCost);
    }

    // Adds apply before multipliers
    private float Compute(WeaponStat stat, float baseValue)
    {
        float add = 0f, mult = 1f;
        foreach (var upgrade in _upgrades)
            foreach (var m in upgrade.Modifiers)
            {
                if (m.Stat != stat) continue;
                if (m.Op == ModOp.Add) 
                    add += m.Value;
                else 
                    mult *= m.Value;
            }
        return (baseValue + add) * mult;
    }
}
