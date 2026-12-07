using System;

namespace SpaceShippers.Scripts.Player
{
    [Serializable]
    public class PlayerStats
    {
        public int HealthLevel { get; private set; } = 1;
        public const float HealthFlatPerUpgrade = 30f;
        public const float HealthMultiplierPerUpgrade = 1.08f;
        public event Action<float, float> OnMaxHealthChanged; // flat, multiplier

        public int AttackLevel { get; private set; } = 1;
        public float Attack => 1f + AttackLevel * 0.1f;
        public event Action<float> OnAttackChanged;

    public int SpecialAttackLevel { get; private set; } = 1;
    public float SpecialAttack => 1f + SpecialAttackLevel * 0.1f;
    public event Action<float> OnSpecialAttackChanged;
    
        public int CargoShipHealthLevel { get; private set; } = 1;
        public float CargoShipHealth => 500f + CargoShipHealthLevel * 25f;
        public float CargoShipHealthMultiplier = 1.25f;   // each upgrade multiplies max HP by this
        public event Action<float> OnCargoMaxShipHealthChanged;

        public void IncrementHealthLevel()
        {
            HealthLevel++;
            OnMaxHealthChanged?.Invoke(HealthFlatPerUpgrade, HealthMultiplierPerUpgrade);
        }

        public void IncrementAttackLevel()
        {
            AttackLevel++;
            OnAttackChanged?.Invoke(Attack);
        }

        public void IncrementSpecialAttackLevel()
        {
            SpecialAttackLevel++;
            OnSpecialAttackChanged?.Invoke(SpecialAttack);
        }
    
        public void IncrementCargoShipHealthLevel()
        {
            CargoShipHealthLevel++;
            OnCargoMaxShipHealthChanged?.Invoke(CargoShipHealthMultiplier);
        }
    }
}
