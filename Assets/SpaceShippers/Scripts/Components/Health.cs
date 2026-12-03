using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

public class Health : MonoBehaviour
{
    [SerializeField] private float _max = 100f;

    public event Action<float, float> Changed; // Current, Max
    public event Action Died;

    public bool IsDead { get; private set; }
    public float Current { get; private set; }
    public float Max => _max;
    public void ScaleMaxHealth(float mult) { _max *= mult; Current = _max; }
    public float ScoreGivenOnDeath = 100f;
    private GameManager _gameManager;


    private void Awake()
    {
        Current = _max;
        _gameManager = FindAnyObjectByType<GameManager>();
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;

        Current = Mathf.Max(0f, Current - amount);

        // Changed
        if (Changed != null)
            Changed.Invoke(Current, _max);

        // Died
        if (Current <= 0f)
            Die();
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
    }
    
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        Current = Mathf.Min(_max, Current + amount);

        // Changed
        if (Changed != null)
            Changed.Invoke(Current, _max);
    }
}