using System;
using System.Collections.Generic;
using UnityEngine;

/// Put this on the player ship (the object with the Rigidbody + PlayerMovement).
/// Damage scales with how fast the player was flying TOWARD the thing it hit,
/// Set the Rammable layer mask to your Enemy layer
[RequireComponent(typeof(Rigidbody))]
public class Rammer : MonoBehaviour
{
    [SerializeField] private LayerMask _rammable;

    [SerializeField] private float _minImpactSpeed = 6f;
    [SerializeField] private float _damagePerSpeed = 4f;
    [SerializeField] private float _maxDamage = 200f;
    [SerializeField] private float _dashMultiplier = 2f; 
    [SerializeField] private float _hitCooldown = 0.5f; // prevent double hits

    public event Action<Health, float> Rammed;

    private Rigidbody _rb;
    private PlayerMovement _movement;
    private Vector3 _velocityBeforePhysics;
    private readonly Dictionary<Health, float> _lastHitTime = new Dictionary<Health, float>();

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _movement = GetComponent<PlayerMovement>();
    }

    // runs before the physics step, so this is our velocity
    // before the collision gets resolved and changes it.
    private void FixedUpdate()
    {
        _velocityBeforePhysics = _rb.linearVelocity;
    }
 
    private void OnCollisionEnter(Collision collision)
    {

        Collider other = collision.collider;

        // Only rammable layers
        if ((_rammable.value & (1 << other.gameObject.layer)) == 0)
        {
            return;
        }

        Health target = other.GetComponentInParent<Health>();
        if (target == null || target.IsDead)
        {
            return;
        }

        // cooldown
        if (_lastHitTime.TryGetValue(target, out float last) && Time.time < last + _hitCooldown) {
            return;
        }

        // get speed
        Vector3 toContact = (collision.GetContact(0).point - _rb.worldCenterOfMass).normalized;
        float closingSpeed = Vector3.Dot(_velocityBeforePhysics, toContact);

        float damage = (closingSpeed - _minImpactSpeed) * _damagePerSpeed;
        if (damage <= 0f) {
            return;
        }

        if (_movement != null && _movement.IsDashing)
            damage *= _dashMultiplier;

        damage = Mathf.Min(damage, _maxDamage);

        if (_lastHitTime.Count > 64) _lastHitTime.Clear();
        _lastHitTime[target] = Time.time;

        target.TakeDamage(damage);
        Rammed?.Invoke(target, damage);
    }
}