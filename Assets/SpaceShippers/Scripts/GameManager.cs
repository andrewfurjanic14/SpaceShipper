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
        public PlayerInputActions PlayerInputActions;
        public GameObject CargoShip;
        public CargoShipMovement CargoShipMovement;
        [SerializeField] private Health cargoShipHealth;
        [SerializeField] private float regenDuration = 1.5f;
        public PlayerStats playerStats;
        public PauseUI PauseUI;

        public bool CheatsEnabled { get; private set; } = false;

        public event Action<bool> ToggleCheatsEvent;
        public event Action PauseGameEvent;
        public event Action ResumeGameEvent;
        public event Action<LogEntry> LogEvent;
        public event Action CargoShipDeathEvent;
        public event Action PlayerDiedEvent;

        // number of the most recently started wave
        public int CurrentWave { get; private set; }
        public int EnemiesAlive { get; private set; } // num enemies currently alive
        public int TotalEnemiesSpawned { get; private set; } // total enemies spawned in the current wave
        public event Action WaveStatusChanged;
        public event Action<int> WaveClearedEvent;
        private Coroutine _regenRoutine;

        public bool CargoShipAlive { get; private set; } = true; 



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
            WaveStatusChanged?.Invoke();
            return CurrentWave;
        }

        public void OnEnemySpawned()
        {
            EnemiesAlive++;
            TotalEnemiesSpawned++;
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
        }

        // Cargo ship regen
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

        private IEnumerator RegenRoutine(Health health)
        {
            float healPerSecond = (health.Max - health.Current) / regenDuration;
            while (health != null && !health.IsDead && health.Current < health.Max)
            {
                if (!GamePaused) health.Heal(healPerSecond * Time.deltaTime);
                yield return null;
            }

            _regenRoutine = null;
        }
    }
}