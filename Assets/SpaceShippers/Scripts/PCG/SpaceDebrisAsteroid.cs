using System;
using UnityEngine;

namespace SpaceShippers.Scripts.PCG
{
    public enum DebrisMode
    {
        PlanetAnchored,
        FarSpaceStagnant
    }
    
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(SphereCollider))]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(ResourceNode)), RequireComponent(typeof(Health))]
    public class SpaceDebrisAsteroid : MonoBehaviour
    {
        [Header("Collision & Explosion")]
        [SerializeField] private LayerMask terrestrialLayers;
        [SerializeField] private ParticleSystem explosionPrefab;
        [SerializeField] private float explosionScaleMultiplier = 1.5f;

        private MeshFilter _meshFilter;
        private SphereCollider _sphereCollider;
        private Rigidbody _rb;
        private Orbit _orbit;
        private Action<SpaceDebrisAsteroid> _releaseToPool;
        private float _boundingRadius = 1f;
        private bool _isExploded;
        
        private ResourceNode _resourceNode;
        private Health _health;

        public float BoundingRadius => _boundingRadius;
        
        private DebrisMode _mode = DebrisMode.PlanetAnchored;

        public void ConfigureStagnant(bool freezeRigidbody = true)
        {
            _mode = DebrisMode.FarSpaceStagnant;

            if (_orbit != null)
            {
                _orbit.CurrentlyOrbiting = null;
                _orbit.enabled = false;
            }

            if (_rb != null)
            {
                _rb.useGravity = false;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.isKinematic = freezeRigidbody;
            }
        }

        public void SetStagnantFrozen(bool frozen)
        {
            if (_mode != DebrisMode.FarSpaceStagnant || _rb == null) return;
            _rb.isKinematic = frozen;
            if (frozen)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        private void Awake()
        {
            _meshFilter = GetComponent<MeshFilter>();
            _sphereCollider = GetComponent<SphereCollider>();
            _rb = GetComponent<Rigidbody>();
            _orbit = GetComponent<Orbit>();
            _health = GetComponent<Health>();
            _resourceNode = GetComponent<ResourceNode>();

            _rb.useGravity = false;
            _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }

        public void Initialize(
            Mesh sharedMesh,
            Material sharedMaterial,
            float scale,
            float estimatedMaxRadius,
            LayerMask terrestrialMask,
            ParticleSystem explosionVfx,
            Action<SpaceDebrisAsteroid> releaseCallback)
        {
            _isExploded = false;
            _releaseToPool = releaseCallback;
            terrestrialLayers = terrestrialMask;
            explosionPrefab = explosionVfx;

            _meshFilter.sharedMesh = sharedMesh;
            if (sharedMaterial != null)
            {
                GetComponent<MeshRenderer>().sharedMaterial = sharedMaterial;
            }

            transform.localScale = Vector3.one * scale;
            _boundingRadius = estimatedMaxRadius * scale;

            _sphereCollider.isTrigger = false;
            _sphereCollider.center = Vector3.zero;
            _sphereCollider.radius = estimatedMaxRadius; // Scaled by transform.localScale

            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        public void ConfigureOrbit(GameObject targetPlanet, float speed, Vector3 axis, bool tidallyLocked = false)
        {
            if (_orbit == null) return;
            _orbit.enabled = true;
            _orbit.CurrentlyOrbiting = targetPlanet;
            _orbit.moveSpeed = speed;
            _orbit.orbitAxis = axis.normalized;
            _orbit.tidallyLocked = tidallyLocked;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_isExploded) return;

            int otherLayerBit = 1 << collision.gameObject.layer;
            if ((terrestrialLayers.value & otherLayerBit) == 0) return;

            Explode(collision.GetContact(0).point);
        }

        private void Explode(Vector3 impactPoint)
        {
            _isExploded = true;

            if (explosionPrefab != null)
            {
                ParticleSystem vfx = Instantiate(explosionPrefab, impactPoint, Quaternion.identity);
                vfx.transform.localScale = Vector3.one * Mathf.Max(0.25f, _boundingRadius * explosionScaleMultiplier);
                vfx.Play();
                Destroy(vfx.gameObject, vfx.main.duration + vfx.main.startLifetime.constantMax + 0.5f);
            }

            if (_orbit != null)
            {
                _orbit.CurrentlyOrbiting = null;
                _orbit.enabled = false;
            }

            _releaseToPool?.Invoke(this);
        }
        
        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Died += HandleHealthDepleted;
            }
        }

        private void OnDisable()
        {
            if (_resourceNode != null && _health != null)
            {
                _health.Died -= HandleHealthDepleted;
            }
        }

        private void HandleHealthDepleted()
        {
            if (_isExploded) return;
            Explode(transform.position);
        }
    }
}