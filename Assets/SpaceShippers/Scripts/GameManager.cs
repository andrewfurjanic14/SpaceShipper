using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using SpaceShippers.Scripts.UI.Controllers;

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

    public bool CheatsEnabled { get; private set; } = false;
    
    public event Action<bool> ToggleCheatsEvent;
    public event Action PauseGameEvent;
    public event Action ResumeGameEvent;
    public event Action<LogEntry> LogEvent;
    public event Action CargoShipDeathEvent;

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

    public void OnCargoShipDeath()
    {
        CargoShipDeathEvent?.Invoke();
    }
}