using System;
using System.Collections;
using System.Collections.Generic;
using SpaceShippers.Scripts;
using SpaceShippers.Scripts.Components;
using SpaceShippers.Scripts.Enemy;
using UnityEngine;
using Random = UnityEngine.Random;

public class WaveSpawner : MonoBehaviour
{
    [SerializeField] private LevelEnemies PhantomLevelEnemies;
    [SerializeField] private int secondsOfInactivity = 120;
    [SerializeField] private float LevelDifficulty = 1.0f;
    [SerializeField] private Vector2Int MinMaxEnemyCount = new Vector2Int(5, 10);
    [SerializeField] private float ActivationRange = 250f;
    [SerializeField] private float WaveTime = 15f;
    [SerializeField] private int NumberOfWaves = 3;

    [Tooltip("ON: one wave at a time, starting small and growing every wave. Ignores the LevelManager triggers and the inactivity spawner.")]
    [SerializeField] private bool sequentialWaves = true;
    [SerializeField] private int firstWaveEnemies = 2;

    [SerializeField] private float extraEnemiesPerWave = 1f;
    [Tooltip("Makes the growth curve upward. 0 =  linear.")]
    [SerializeField] private float growthPerWave = 0.2f;
    [SerializeField] private int maxEnemiesPerWave = 60;

    [SerializeField] private float timeBetweenWaves = 10f;
    [SerializeField] private int wave = 0; // number of the most recently started wave
    
    private List<GameObject> _activeEnemies = new List<GameObject>();

    private int AliveCount { get; set; }
    private int _activeChains; // wave chains (WaveTimer) currently running
    private GameManager _gameManager = null;

    private void Awake()
    {
        // In sequential mode the level triggers are ignored, so only one wave is ever active
        if (!sequentialWaves)
        {
            var levelManagers = FindObjectsByType<LevelManager>(FindObjectsSortMode.InstanceID);
            foreach (var levelManager in levelManagers)
            {
                Debug.Log($"Found LevelManager {levelManager.name} at {levelManager.transform.position} with activation range {levelManager.ActivationRange}");
                levelManager.OnLevelActivated += SpawnWaveTriggered;
            }
        }

        _gameManager = FindAnyObjectByType<GameManager>();
        if (_gameManager == null)
        {
            Debug.LogError("GameManager not found in the scene. Please ensure a GameManager exists.");
        }
        else
        {
            _gameManager.lastWaveTime = DateTime.Now;
            if (sequentialWaves) StartCoroutine(SequentialWaveLoop());
            else StartCoroutine(InactivitySpawner());
        }
    }

    private void OnManagerLoad()
    {
        foreach (var enemy in _activeEnemies)
        {
            if (enemy == null) continue;
            Destroy(enemy);
            AliveCount--;
        }
        
        _activeEnemies.Clear();
        AliveCount = 0; 
        _gameManager.ResetEnemyCount();
        
        SpawnWave(EnemiesForWave(_gameManager.CurrentWave), LevelDifficulty, _gameManager.player.transform.position,
            ActivationRange, PhantomLevelEnemies.enemyPrefabs);
    }

    /// Enemies in a wave: starts at firstWaveEnemies and grows a little faster each wave.</summary>
    private int EnemiesForWave(int wave)
    {
        float n = wave - 1;
        float count = firstWaveEnemies + extraEnemiesPerWave * n + growthPerWave * n * n;
        return Mathf.Clamp(Mathf.FloorToInt(count + 0.5f), 1, maxEnemiesPerWave);
    }

    /// One wave at a time: wait, spawn, then wait until every enemy is dead
    private IEnumerator SequentialWaveLoop()
    {
        if (PhantomLevelEnemies == null)
        {
            Debug.LogError("WaveSpawner: assign Phantom Level Enemies to use sequential waves.", this);
            yield break;
        }

        // The player is registered with the GameManager at runtime
        while (_gameManager != null && _gameManager.player == null)
            yield return null;
        
        while (_gameManager != null && _gameManager.GameActive && _gameManager.player != null)
        {
            yield return new WaitForSeconds(timeBetweenWaves);

            SpawnWave(EnemiesForWave(_gameManager.CurrentWave + 1), LevelDifficulty, _gameManager.player.transform.position,
                ActivationRange, PhantomLevelEnemies.enemyPrefabs);

            // The next wave only begins once this one is cleared
            yield return new WaitUntil(() => AliveCount <= 0);
        }
    }

    private void SpawnWaveTriggered(GameObject playerTrigger, LevelManager levelManager)
    {
        levelManager.OnLevelActivated -= SpawnWaveTriggered;
        SpawnWave(Random.Range(levelManager.MinMaxEnemyCount.x, levelManager.MinMaxEnemyCount.y + 1),
            levelManager.LevelDifficulty, levelManager.gameObject.transform.position,
            levelManager.ActivationRange, levelManager.LevelEnemyData.enemyPrefabs);
        _activeChains++;
        StartCoroutine(WaveTimer(levelManager.WaveTime, levelManager.MinMaxEnemyCount,
            levelManager.LevelDifficulty, levelManager.gameObject.transform.position,
            levelManager.ActivationRange, levelManager.NumberOfWaves, levelManager.LevelEnemyData.enemyPrefabs));
    }

    // difficulty: 1 = base stats, 2 = double health / speed / fire rate, etc.
    public void SpawnWave(int count, float difficulty, Vector3 spawnCenter, float spawnDistance, List<GameObject> enemyPrefab)
    {
        var len = enemyPrefab.Count;
        if (_gameManager != null) _gameManager.lastWaveTime = DateTime.Now;
        else Debug.LogWarning("GameManager not found, cannot update lastWaveTime.");

        Debug.Log($"Spawning wave of {count} enemies with difficulty {difficulty} at {spawnCenter} within {spawnDistance} units.");

        // Each call is one wave: it has its own number and its own enemy count
        var waveNumber = _gameManager != null ? _gameManager.BeginWave() : 0;
        var waveRemaining = 0;

        for (var i = 0; i < count; i++)
        {
            var pos = spawnCenter + Random.onUnitSphere * spawnDistance;
            var rot = Quaternion.LookRotation(spawnCenter - pos);
            if (enemyPrefab[i % len] == null) continue;
            var enemy = Instantiate(enemyPrefab[i % len], pos, rot, transform);

            var health = enemy.GetComponent<Health>();
            health.ScaleMaxHealth(difficulty);
            enemy.GetComponent<EnemyMovement>().ScaleSpeed(difficulty);
            enemy.GetComponentInChildren<Shooter>().FireRateMultiplier = difficulty;

            // Count the enemy as gone the first time it dies
            AliveCount++;
            waveRemaining++;
            if (_gameManager != null) _gameManager.OnEnemySpawned();

            Action onDied = null;
            onDied = () =>
            {
                AliveCount--;
                _activeEnemies.Remove(enemy);
                health.Died -= onDied;

                if (_gameManager == null) return;
                _gameManager.OnEnemyDied();

                // Last enemy of this wave: the wave is over
                waveRemaining--;
                if (waveRemaining <= 0) _gameManager.OnWaveCleared(waveNumber);
            };
            health.Died += onDied;
        }

        // Nothing actually spawned (e.g. empty prefab slots): the wave is over immediately
        if (waveRemaining == 0 && _gameManager != null) _gameManager.OnWaveCleared(waveNumber);
    }

    private IEnumerator WaveTimer(float time, Vector2Int minMaxEnemyCount, float levelDifficulty, Vector3 spawnCenter,
        float spawnDistance, int numberOfWaves, List<GameObject> enemyPrefabs)
    {
        yield return new WaitForSeconds(time);

        SpawnWave(Random.Range(minMaxEnemyCount.x, minMaxEnemyCount.y + 1), levelDifficulty, spawnCenter,
            spawnDistance, enemyPrefabs);
        if (numberOfWaves > 1) StartCoroutine(WaveTimer(time, minMaxEnemyCount, levelDifficulty,
            spawnCenter, spawnDistance, numberOfWaves - 1, enemyPrefabs));
        else _activeChains--; // that was the last wave of this chain
    }

    private IEnumerator InactivitySpawner()
    {
        yield return new WaitForSeconds(secondsOfInactivity);

        while (_gameManager != null && _gameManager.GameActive && _gameManager.player != null)
        {
            var targetTime = _gameManager.lastWaveTime + TimeSpan.FromSeconds(secondsOfInactivity);
            if (targetTime < DateTime.Now && _activeChains > 0)
            {
                // A wave chain is still running: don't stack another one on top of it
                yield return new WaitForSeconds(1f);
            }
            else if (targetTime < DateTime.Now)
            {
                _gameManager.lastWaveTime = DateTime.Now;
                Debug.Log("No enemies alive for a while, spawning a new wave.");
                _activeChains++;
                StartCoroutine(WaveTimer(WaveTime, MinMaxEnemyCount, LevelDifficulty,
                    _gameManager.player.transform.position, ActivationRange,
                    NumberOfWaves, PhantomLevelEnemies.enemyPrefabs));
                LevelDifficulty *= 1.1f; // Increase difficulty for next wave
                MinMaxEnemyCount += new Vector2Int(1, 1); // Increase enemy count for next wave
            }
            else
            {
                yield return new WaitForSeconds((float)((targetTime - DateTime.Now).TotalSeconds));
            }
        }
    }
}