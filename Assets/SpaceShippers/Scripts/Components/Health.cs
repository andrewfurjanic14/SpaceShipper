using System;
using SpaceShippers.Scripts;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

public class Health : MonoBehaviour
{
    [SerializeField] private float _maxHealth = 100f;
    [SerializeField] private ItemTable _debrisTable;

    public event Action<float, float> Changed; // Current, Max
    public event Action Died;

    public bool IsDead { get; private set; }
    public float Current { get; private set; }
    public float Max => _maxHealth;
    public void ScaleMaxHealth(float mult) { _maxHealth *= mult; Current = _maxHealth; }
    public float ScoreGivenOnDeath = 100f;
    private GameManager _gameManager;


    private void Awake()
    {
        Current = _maxHealth;
        _gameManager = FindAnyObjectByType<GameManager>();
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;

        Current = Mathf.Max(0f, Current - amount);

        // Changed
        Changed?.Invoke(Current, _maxHealth);

        // Died
        if (Current <= 0f)
            Die();
    }

    public void AdjustMaxHealth(float amount)
    {
        float newMax = _maxHealth + amount;
        _maxHealth = Mathf.Max(newMax, 0.1f);

        if (amount < 0)
            Current = Mathf.Min(Current, _maxHealth);
        else if (amount > 0)
            Current += amount;

        Changed?.Invoke(Current, _maxHealth);
    }

    public void UpgradeMaxHealth(float flat, float multiplier)
    {
        float newMax = (_maxHealth + flat) * multiplier;
        AdjustMaxHealth(newMax - _maxHealth); // also raises current HP by the same amount
    }

    private void Die()
    {
        IsDead = true;
        if (_gameManager != null)
        {
            _gameManager.PlayerController.CurrentScore += ScoreGivenOnDeath;
        }

            
        if (Died != null) 
            Died.Invoke();
        else 
            Destroy(gameObject); // nobody handled it, so default to removal
    }

    public void Revive(float HP)
    {
        IsDead = false;
        Current = HP;
        Changed?.Invoke(HP, _maxHealth);
    }
    
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        Current = Mathf.Min(_maxHealth, Current + amount);

        // Changed
        if (Changed != null)
            Changed.Invoke(Current, _maxHealth);
    }
}