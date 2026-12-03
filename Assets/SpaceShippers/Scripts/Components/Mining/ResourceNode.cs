using System;
using UnityEngine;

[RequireComponent(typeof(Health))]
public class ResourceNode : MonoBehaviour
{
    [SerializeField] public ItemTable _itemTable;
    [SerializeField] private bool shrinkWithHealth = false;
    [SerializeField] private float minDamageScaleMultiplier = 0.45f;
    private Health _health;
    private Vector3 _baseScale = Vector3.one;

    private void Awake()
    {
        _health = GetComponent<Health>();
    }
    
    public void SetBaseScale(Vector3 baseScale)
    {
        _baseScale = baseScale;
        transform.localScale = _baseScale;
    }

    private void OnEnable()
    {
        _health.Changed += OnChanged;
        _health.Died += OnDied;
    }
    private void OnDisable()
    {
        _health.Changed -= OnChanged;
        _health.Died -= OnDied;
    }

    public void YieldHarvest(float damage, Inventory collector)
    {
        if (_health == null || _health.IsDead || _itemTable == null) return;

        _health.TakeDamage(damage);

        if (_itemTable.TryRoll(out var item, out int amount) && collector != null)
        {
            collector.Add(item, amount);
        }
    }

    private void OnChanged(float currentHealth, float maxHealth)
    {
        if (!shrinkWithHealth || maxHealth <= 0f) return;

        float ratio = Mathf.Clamp01(currentHealth / maxHealth);
        float mult = Mathf.Lerp(minDamageScaleMultiplier, 1f, ratio);
        transform.localScale = _baseScale * mult;
    }

    private void OnDied()
    {
        Destroy(gameObject);
    }
}
