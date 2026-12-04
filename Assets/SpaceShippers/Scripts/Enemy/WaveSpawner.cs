using System;
using System.Collections;
using System.Collections.Generic;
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
    
    private int AliveCount { get; set; }
    private GameManager _gameManager = null; 
    
    private void Awake()
    {
        var levelManagers = FindObjectsByType<LevelManager>(FindObjectsSortMode.InstanceID);
        foreach (var levelManager in levelManagers)
        {
            Debug.Log($"Found LevelManager {levelManager.name} at {levelManager.transform.position} with activation range {levelManager.ActivationRange}");
            levelManager.OnLevelActivated += SpawnWaveTriggered;
        }
        
        _gameManager = FindAnyObjectByType<GameManager>();
        if (_gameManager == null)
        {
            Debug.LogError("GameManager not found in the scene. Please ensure a GameManager exists.");
        }
        else
        {
            _gameManager.lastWaveTime = DateTime.Now;
            StartCoroutine(InactivitySpawner());
        }
    }

    private void SpawnWaveTriggered(GameObject playerTrigger, LevelManager levelManager)
    {
        levelManager.OnLevelActivated -= SpawnWaveTriggered;
        SpawnWave(Random.Range(levelManager.MinMaxEnemyCount.x, levelManager.MinMaxEnemyCount.y + 1), 
            levelManager.LevelDifficulty, levelManager.gameObject.transform.position, 
            levelManager.ActivationRange, levelManager.LevelEnemyData.enemyPrefabs);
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

        var waveNumber = _gameManager != null ? _gameManager.BeginWave() : 0;
        var waveRemaining = 0;

        for (var i = 0; i < count; i++)
        {
            var pos = spawnCenter + Random.onUnitSphere * spawnDistance;
            var rot = Quaternion.LookRotation(spawnCenter - pos);
            if (enemyPrefab[i % len] == null) continue;
            var enemy = Instantiate(enemyPrefab[i % len], pos, rot);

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
    }

    private IEnumerator InactivitySpawner()
    {
        yield return new WaitForSeconds(secondsOfInactivity);
        
        while (_gameManager != null && _gameManager.GameActive && _gameManager.player != null)
        {
            var targetTime = _gameManager.lastWaveTime + TimeSpan.FromSeconds(secondsOfInactivity);
            if (targetTime < DateTime.Now)
            {
                _gameManager.lastWaveTime = DateTime.Now;
                Debug.Log("No enemies alive for a while, spawning a new wave.");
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