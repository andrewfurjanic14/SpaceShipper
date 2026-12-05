using System;

namespace SpaceShippers.Scripts.Player
{
    [Serializable]
    public class PlayerStats
    {
        public int HealthLevel { get; private set; } = 1;
        public float MaxHealth => 100f + HealthLevel * 20f;
        public event Action<float> OnMaxHealthChanged;

        public int AttackLevel { get; private set; } = 1;
        public float Attack => 1f + AttackLevel * 0.1f;
        public event Action<float> OnAttackChanged;

        public int SpecialAttackLevel { get; private set; } = 1;
        public float SpecialAttack => 1f + AttackLevel * 0.1f;
        public event Action<float> OnSpecialAttackChanged;
    
        public int CargoShipHealthLevel { get; private set; } = 1;
        public float CargoShipHealth => 5000f + CargoShipHealthLevel * 500f;
        public event Action<float> OnCargoMaxShipHealthChanged;

        public void IncrementHealthLevel()
        {
            HealthLevel++;
            OnMaxHealthChanged?.Invoke(MaxHealth);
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
            OnCargoMaxShipHealthChanged?.Invoke(CargoShipHealth);
        }
    }
}
