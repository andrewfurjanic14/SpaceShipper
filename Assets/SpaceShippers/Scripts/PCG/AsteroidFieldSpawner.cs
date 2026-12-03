using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace SpaceShippers.Scripts.PCG
{
    public class AsteroidFieldSpawner : MonoBehaviour
    {
        [Header("Target Planet & Belt Geometry")]
        [SerializeField] private Transform targetPlanet;
        [SerializeField] private float minOrbitDistance = 25f;
        [SerializeField] private float maxOrbitDistance = 60f;
        [SerializeField] private float verticalBeltHalfHeight = 6f;
        [SerializeField] private Vector3 beltAxis = Vector3.up;

        [Header("Spawn Count & Clearance")]
        [SerializeField] private int desiredAsteroidCount = 250;
        [SerializeField] private int maxPlacementAttemptsPerAsteroid = 25;
        [SerializeField] private float extraClearancePadding = 1.5f;
        [SerializeField] private LayerMask obstacleAndDebrisLayers;
        [SerializeField] private LayerMask terrestrialLayers;

        [Header("Mesh & Visual Settings")]
        [SerializeField] private SpaceDebrisAsteroid asteroidPrefab;
        [SerializeField] private Material sharedAsteroidMaterial;
        [SerializeField] private ParticleSystem explosionPrefab;
        [SerializeField] private int meshVariantCount = 12;
        [SerializeField] private float baseMeshRadius = 1f;
        [SerializeField] private float noiseAmplitude = 0.28f;
        [SerializeField] private float noiseScale = 1.6f;
        [SerializeField] private int lonSegments = 18;
        [SerializeField] private int latSegments = 12;
        [SerializeField] private Vector2 scaleRange = new Vector2(0.5f, 2.2f);
        [SerializeField] private int seed = 42069;
        
        [Header("Player Proximity Streaming")]
        [SerializeField] private float spawnActivationRadius = 150f;
        [SerializeField] private float maxPlayerDistance = 220f;
        [SerializeField] private float checkInterval = 0.5f;

        private GameManager _gameManager;
        private Vector3 _fieldOrigin;
        private bool _fieldActive;
        private float _nextCheckTime;

        private readonly List<Mesh> _meshVariants = new List<Mesh>();
        private readonly Collider[] _overlapBuffer = new Collider[32];
        private readonly List<SpaceDebrisAsteroid> _activeAsteroids = new List<SpaceDebrisAsteroid>();
        private ObjectPool<SpaceDebrisAsteroid> _pool;
        private System.Random _rng;

        private void Awake()
        {
            _rng = new System.Random(seed);

            var builtMeshes = AsteroidMeshFactory.CreateMeshVariantPool(
                meshVariantCount,
                baseMeshRadius,
                lonSegments,
                latSegments,
                noiseScale,
                noiseAmplitude,
                seed);
            _meshVariants.AddRange(builtMeshes);

            _pool = new ObjectPool<SpaceDebrisAsteroid>(
                createFunc: CreatePooledAsteroid,
                actionOnGet: OnTakeFromPool,
                actionOnRelease: OnReturnToPool,
                actionOnDestroy: ast => Destroy(ast.gameObject),
                collectionCheck: false,
                defaultCapacity: desiredAsteroidCount,
                maxSize: desiredAsteroidCount * 2);
            
            _gameManager = FindFirstObjectByType<GameManager>();
        }

        private void Start()
        {
            SpawnField();
        }
        
        private void Update()
        {
            if (Time.time < _nextCheckTime) return;
            _nextCheckTime = Time.time + checkInterval;

            if (_gameManager == null || _gameManager.player == null || _gameManager.GamePaused) return;

            Vector3 playerPos = _gameManager.player.transform.position;

            if (!_fieldActive)
            {
                // Spawn only once the player is within range of the target planet/area
                if (targetPlanet != null && Vector3.Distance(playerPos, targetPlanet.position) <= spawnActivationRadius)
                {
                    _fieldOrigin = targetPlanet.position;
                    SpawnField();
                    _fieldActive = true;
                }
            }
            else if (Vector3.Distance(playerPos, _fieldOrigin) > maxPlayerDistance)
            {
                // Player moved too far away: unspawn current field and respawn near the new area
                DespawnField();

                if (targetPlanet != null && Vector3.Distance(playerPos, targetPlanet.position) <= spawnActivationRadius)
                {
                    _fieldOrigin = targetPlanet.position;
                    SpawnField();
                    _fieldActive = true;
                }
                else
                {
                    _fieldActive = false;
                }
            }
        }

        public void DespawnField()
        {
            // Copy list first because OnReturnToPool mutates _activeAsteroids
            var snapshot = new List<SpaceDebrisAsteroid>(_activeAsteroids);
            foreach (var ast in snapshot)
            {
                if (ast != null && ast.gameObject.activeSelf)
                {
                    _pool.Release(ast);
                }
            }
            _activeAsteroids.Clear();
        }

        public void SpawnField()
        {
            if (targetPlanet == null || asteroidPrefab == null || _meshVariants.Count == 0)
            {
                Debug.LogWarning("AsteroidFieldSpawner missing targetPlanet, asteroidPrefab, or mesh variants.");
                return;
            }

            // If targetPlanet has a SphereGen, automatically push minOrbitDistance outside its surface
            float effectiveMinRadius = minOrbitDistance;
            var planetSphere = targetPlanet.GetComponent<SphereGen>();
            if (planetSphere != null)
            {
                float maxPlanetExtent = planetSphere.radius * Mathf.Max(
                    targetPlanet.lossyScale.x,
                    targetPlanet.lossyScale.y,
                    targetPlanet.lossyScale.z);
                effectiveMinRadius = Mathf.Max(minOrbitDistance, maxPlanetExtent + extraClearancePadding);
            }

            float maxPossibleUnscaledRadius = baseMeshRadius + noiseAmplitude;
            Vector3 normAxis = beltAxis.normalized;

            Vector3 basisRight = Vector3.Cross(normAxis, Vector3.up);
            if (basisRight.sqrMagnitude < 0.001f) basisRight = Vector3.Cross(normAxis, Vector3.forward);
            basisRight.Normalize();
            Vector3 basisForward = Vector3.Cross(normAxis, basisRight).normalized;

            int spawned = 0;
            for (int i = 0; i < desiredAsteroidCount; i++)
            {
                float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, NextFloat());
                float checkRadius = maxPossibleUnscaledRadius * scale + extraClearancePadding;

                if (TryFindClearPosition(
                        targetPlanet.position,
                        effectiveMinRadius,
                        Mathf.Max(effectiveMinRadius + 1f, maxOrbitDistance),
                        verticalBeltHalfHeight,
                        normAxis,
                        basisRight,
                        basisForward,
                        checkRadius,
                        out Vector3 validPos))
                {
                    SpaceDebrisAsteroid ast = GetValidAsteroidFromPool();
                    ast.transform.position = validPos;
                    ast.transform.rotation = Random.rotation;

                    Mesh chosenMesh = _meshVariants[_rng.Next(_meshVariants.Count)];
                    ast.Initialize(
                        chosenMesh,
                        sharedAsteroidMaterial,
                        scale,
                        maxPossibleUnscaledRadius,
                        terrestrialLayers,
                        explosionPrefab,
                        ReleaseAsteroid);

                    ast.ConfigureOrbit(targetPlanet.gameObject, 6f, normAxis, false);
                    _activeAsteroids.Add(ast);
                    ast.gameObject.GetComponent<Health>().Died += () => OnReturnToPool(ast);
                    spawned++;
                }
            }

            Debug.Log($"Spawned {spawned}/{desiredAsteroidCount} clear asteroids around {targetPlanet.name}.");
        }
        
        private SpaceDebrisAsteroid GetValidAsteroidFromPool()
        {
            SpaceDebrisAsteroid ast = _pool.Get();
            if (ast == null)
            {
                // Remove the dead reference if needed and instantiate a replacement
                ast = CreatePooledAsteroid();
            }
            return ast;
        }

        private bool TryFindClearPosition(
            Vector3 center,
            float minR,
            float maxR,
            float halfHeight,
            Vector3 axis,
            Vector3 right,
            Vector3 forward,
            float checkRadius,
            out Vector3 result)
        {
            for (int attempt = 0; attempt < maxPlacementAttemptsPerAsteroid; attempt++)
            {
                float angle = NextFloat() * Mathf.PI * 2f;
                // Sqrt gives a more uniform area distribution across the radial band
                float r = Mathf.Sqrt(Mathf.Lerp(minR * minR, maxR * maxR, NextFloat()));
                float yOffset = Mathf.Lerp(-halfHeight, halfHeight, NextFloat());

                Vector3 candidate = center
                    + (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * r
                    + axis * yOffset;

                int hitCount = Physics.OverlapSphereNonAlloc(
                    candidate,
                    checkRadius,
                    _overlapBuffer,
                    obstacleAndDebrisLayers,
                    QueryTriggerInteraction.Ignore);

                if (hitCount == 0)
                {
                    result = candidate;
                    return true;
                }
            }

            result = Vector3.zero;
            return false;
        }

        private SpaceDebrisAsteroid CreatePooledAsteroid()
        {
            SpaceDebrisAsteroid instance = Instantiate(asteroidPrefab, transform);
            instance.gameObject.SetActive(false);
            return instance;
        }

        private void OnTakeFromPool(SpaceDebrisAsteroid ast)
        {
            if (ast == null)
            {
                // If a pooled entry was destroyed externally, create a fresh one so Get() still returns a valid asteroid
                ast = CreatePooledAsteroid();
            }
            
            ast.gameObject.SetActive(true);
        }

        private void OnReturnToPool(SpaceDebrisAsteroid ast)
        {
            _activeAsteroids.Remove(ast);
            ast.gameObject.SetActive(false);
        }

        private void ReleaseAsteroid(SpaceDebrisAsteroid ast)
        {
            _pool.Release(ast);
        }

        private float NextFloat() => (float)_rng.NextDouble();

        private void OnDestroy()
        {
            foreach (var m in _meshVariants)
            {
                if (m != null) Destroy(m);
            }
            _meshVariants.Clear();
        }
    }
}