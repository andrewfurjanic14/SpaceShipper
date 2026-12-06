using System;
using System.Collections;
using SpaceShippers.Scripts.Player;
using SpaceShippers.Scripts.UI.Controllers;
using UnityEngine;

namespace SpaceShippers.Scripts
{
    public class GameManager : MonoBehaviour
    {
        public System.DateTime lastWaveTime;
        public bool GameActive = true;
        public bool GamePaused = false;
        public GameObject player = null;
        public PlayerController PlayerController;
        public PlayerMovement PlayerMovement;
        public PlayerInputActions PlayerInputActions;
        public GameObject CargoShip;
        public CargoShipMovement CargoShipMovement;
        [SerializeField] private Health cargoShipHealth;
        [SerializeField] private float regenDuration = 1.5f;
        public PlayerStats playerStats;
        public PauseUI PauseUI;
        public CraftingInventory CraftingInventory;
        public Inventory Inventory;
        public bool inPauseMenu = false;

        public bool CheatsEnabled { get; private set; } = false;

        public event Action<bool> ToggleCheatsEvent;
        public event Action PauseGameEvent;
        public event Action ResumeGameEvent;
        public event Action<LogEntry> LogEvent;
        public event Action CargoShipDeathEvent;
        public event Action PlayerDiedEvent;
        public event Action OnGameManagerLoadEvent;

        // number of the most recently started wave
        public int CurrentWave { get; private set; }
        public int EnemiesAlive { get; private set; } // num enemies currently alive
        public int TotalEnemiesSpawned { get; private set; } // total enemies spawned in the current wave
        public event Action WaveStatusChanged;
        public event Action<int> WaveClearedEvent;
        private Coroutine _regenRoutine;
        private Coroutine _playerRegenRoutine;


        public bool CargoShipAlive { get; private set; } = true;

        public string SerializeGameState()
        {
            return $"Wave: {CurrentWave}, Enemies Alive: {EnemiesAlive}, Total Enemies Spawned: {TotalEnemiesSpawned}";
        }

        public void DeserializeGameState(string state)
        {
            var parts = state.Split(',');
            if (parts.Length >= 3)
            {
                CurrentWave = int.Parse(parts[0].Split(':')[1].Trim());
                EnemiesAlive = int.Parse(parts[1].Split(':')[1].Trim());
                TotalEnemiesSpawned = int.Parse(parts[2].Split(':')[1].Trim());
            }
            
            OnGameManagerLoadEvent?.Invoke();
        }

        public void ToggleCheats()
        {
            CheatsEnabled = !CheatsEnabled;
            ToggleCheatsEvent?.Invoke(CheatsEnabled);
        }

        public void TogglePause()
        {
            GamePaused = !GamePaused;
            if (GamePaused)
            {
                PauseGame();
            }
            else
            {
                ResumeGame();
            }
        }

        private void PauseGame()
        {
            PauseGameEvent?.Invoke();
        }

        private void ResumeGame()
        {
            ResumeGameEvent?.Invoke();
        }

        public void Log(string message, float duration = 5f)
        {
            var logEntry = new LogEntry(message, duration);
            LogEvent?.Invoke(logEntry);
        }
        
        public void PlayerDied()
        {
            PlayerDiedEvent?.Invoke();
        }

        public void OnCargoShipDeath()
        {
            CargoShipAlive = false; 
            CargoShipDeathEvent?.Invoke();
        }


        // Wave tracking for wavespawner
        public int BeginWave()
        {
            CurrentWave++;
            // New wave: restart the total, keeping any enemies still alive from before
            TotalEnemiesSpawned = EnemiesAlive;
            WaveStatusChanged?.Invoke();
            return CurrentWave;
        }

        public void OnEnemySpawned()
        {
            EnemiesAlive++;
            TotalEnemiesSpawned++;
            WaveStatusChanged?.Invoke();
        }
        
        public void ResetEnemyCount()
        {
            TotalEnemiesSpawned -= EnemiesAlive;
            TotalEnemiesSpawned = Mathf.Max(0, TotalEnemiesSpawned);
            EnemiesAlive = 0;
            WaveStatusChanged?.Invoke();
        }

        public void OnEnemyDied()
        {
            EnemiesAlive = Mathf.Max(0, EnemiesAlive - 1);
            WaveStatusChanged?.Invoke();
        }

        public void OnWaveCleared(int wave)
        {
            WaveClearedEvent?.Invoke(wave);
            HealCargoShip();
            HealPlayer();
        }

        // Healing for player and cargoship
        private Health GetCargoShipHealth()
        {
            // CargoShipMovement registers itself as GameManager.CargoShip on Awake
            if (cargoShipHealth == null && CargoShip != null)
                cargoShipHealth = CargoShip.GetComponent<Health>();
            return cargoShipHealth;
        }

        private void HealCargoShip()
        {
            var health = GetCargoShipHealth();
            if (health == null || health.IsDead) return;

            // Waves can finish close together: never run two regens at once
            if (_regenRoutine != null) StopCoroutine(_regenRoutine);

            if (regenDuration <= 0f)
                health.Heal(health.Max - health.Current);
            else
                _regenRoutine = StartCoroutine(RegenRoutine(health));
        }

        private void HealPlayer()
        {
            // The player registers itself as GameManager.player on Awake
            var health = player != null ? player.GetComponent<Health>() : null;
            StartRegen(health, ref _playerRegenRoutine);
        }

        private void StartRegen(Health health, ref Coroutine routine)
        {
            if (health == null || health.IsDead) return;

            // never run two regens on the same target.. prob can delete
            if (routine != null) StopCoroutine(routine);

            if (regenDuration <= 0f)
                health.Heal(health.Max - health.Current);
            else
                routine = StartCoroutine(RegenRoutine(health));
        }

        private IEnumerator RegenRoutine(Health health)
        {
            float healPerSecond = (health.Max - health.Current) / regenDuration;
            while (health != null && !health.IsDead && health.Current < health.Max)
            {
                if (!GamePaused) health.Heal(healPerSecond * Time.deltaTime);
                yield return null;
            }

        }
    }
}