using System;
using SpaceShippers.Scripts;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using SpaceShippers.Scripts.Player;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Ship")]
    [SerializeField] private Renderer _shipRenderer;
    private Rigidbody _rb;

    [Header("Steering & Movement Forces")]
    [SerializeField] private float _maxSpeed;
    public float MaxSpeed => _maxSpeed;
    [SerializeField] private float _acceleration = 1.0f;
    public float _currentSpeed { get; private set; } = 0; 
    [SerializeField] private float _steerSpeed;
    [SerializeField] private float _brakeForce;
    [SerializeField] private float _linearDampening;
    [SerializeField] private float _rollSpeed = 1.0f; 
    [SerializeField] private float _rollDampening;

    [Header("Dash")]
    [SerializeField] private Energy _energy;
    [SerializeField] private float _dashForce;
    [SerializeField] private float _dashCost;
    [SerializeField] private float _dashDuration;

    [Space]
    [SerializeField] private Color _dashColor = Color.cyan;
    [SerializeField] private Color _dashFailColor = Color.red;
    
    [Header("Steering & Movement Forces (Cheats)")]
    [SerializeField] private float _maxMoveSpeedCheat;
    [SerializeField] private float _accelerationCheat = 1.0f;
    [SerializeField] private float _steerSpeedCheat;
    [SerializeField] private float _brakeForceCheat;
    [SerializeField] private float _linearDampeningCheat;
    [SerializeField] private float _rollSpeedCheat = 1.0f; 
    [SerializeField] private float _rollDampeningCheat;

    [Header("Audio")]
    [SerializeField] private SoundPlayer boostSoundPlayer;
    [SerializeField] private SoundPlayer engineSoundPlayer;

    [SerializeField] private float minEnginePitch = 0.7f;
    [SerializeField] private float maxEnginePitch = 1.5f;
    [SerializeField] private float minEngineVolume = 0.05f;
    [SerializeField] private float maxEngineVolume = 0.4f;
    [SerializeField] private float engineSmoothSpeed = 3f;

    private float currentEnginePitch = 0.7f;
    private float currentEngineVolume = 0.05f;

    private Vector3 _savedSpeed = Vector3.zero; 
    private Vector3 _savedAngularVelocity = Vector3.zero;

    // Defaults
    private Color _defaultColor;
    
    private GameManager _gameManager;

    // Runtime Status
    public bool IsDashing { get; private set; }

    private bool _localPause = false; 

    // Events
    public event Action<bool> DashStateChanged;

    private void Awake()
    {
        // Get components
        _rb = GetComponent<Rigidbody>();

        // Set physics rules
        _rb.linearDamping = _linearDampening;
        _rb.angularDamping = _rollDampening;

        // Set defaults
        // _defaultColor = _shipRenderer.material.color;
        
        _gameManager = FindAnyObjectByType<GameManager>();
        if (_gameManager != null)
        {
            _gameManager.ToggleCheatsEvent += ToggleCheats;
            _gameManager.PlayerMovement = this;
        }

        // Engine Audio
        currentEnginePitch = minEnginePitch;
        currentEngineVolume = minEngineVolume;

        if (engineSoundPlayer != null)
        {
            engineSoundPlayer.StartLoop();
            engineSoundPlayer.SetPitch(currentEnginePitch);
            engineSoundPlayer.SetVolume(currentEngineVolume);
        }
    }

    private void ToggleCheats(bool enables)
    { 
        var maxMoveSpeedStore = _maxSpeed;
        var accelerationStore = _acceleration;
        var steerSpeedStore = _steerSpeed;
        var brakeForceStore = _brakeForce;
        var linearDampeningStore = _linearDampening;
        var rollSpeedStore = _rollSpeed;
        var rollDampeningStore = _rollDampening;
        _maxSpeed = _maxMoveSpeedCheat;
        _acceleration = _accelerationCheat;
        _steerSpeed = _steerSpeedCheat;
        _brakeForce = _brakeForceCheat;
        _linearDampening = _linearDampeningCheat;
        _rollSpeed = _rollSpeedCheat;
        _rollDampening = _rollDampeningCheat;
        _maxMoveSpeedCheat = maxMoveSpeedStore;
        _accelerationCheat = accelerationStore;
        _steerSpeedCheat = steerSpeedStore;
        _brakeForceCheat = brakeForceStore;
        _linearDampeningCheat = linearDampeningStore;
        _rollSpeedCheat = rollSpeedStore;
        _rollDampeningCheat = rollDampeningStore;
        
        _gameManager.Log($"Cheats {(enables ? "Enabled" : "Disabled")}");
    }

    public void Pause()
    {
        _savedAngularVelocity = _rb.angularVelocity;
        _savedSpeed = _rb.linearVelocity;
        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        _localPause = true; 
    }

    public void Resume()
    {
        _localPause = false;
        _rb.linearVelocity = _savedSpeed;
        _rb.angularVelocity = _savedAngularVelocity;
    }

    public void Update()
    {
        if (_gameManager.GamePaused || _localPause) return;
        _rb.AddForce(transform.forward * _currentSpeed, ForceMode.Force);
    }

    public void Steer(Vector2 input)
    {
        if (_gameManager.GamePaused || _localPause) return;
        transform.Rotate(new Vector3(-input.y, input.x, 0) * _steerSpeed);
    }
    
    public void Roll(float input)
    {
        if (_gameManager.GamePaused || _localPause) return;
        transform.Rotate(new Vector3(0, 0, -input) * _rollSpeed);
    }

    public void ForwardThrust()
    {
        if (_gameManager.GamePaused || _localPause) return;
        _currentSpeed += (_acceleration * Time.deltaTime);
        if (_currentSpeed > _maxSpeed) _currentSpeed = _maxSpeed;
        else if (_currentSpeed < -_maxSpeed) _currentSpeed = -_maxSpeed;
    }

    public void ReverseThrust()
    {
        if (_gameManager.GamePaused || _localPause) return;
        _currentSpeed -= (_acceleration * Time.deltaTime);

        if (_currentSpeed < -_maxSpeed) _currentSpeed = -_maxSpeed;
        else if (_currentSpeed > _maxSpeed) _currentSpeed = _maxSpeed;
    }

    public void Dash()
    {
        if (_gameManager.GamePaused || _localPause) return;
        if (IsDashing) return;
        
        // Not used with new model
        
        // if (!_energy.TrySpend(_dashCost))
        // {
        //     _shipRenderer.material.color = _dashFailColor;
        //     Invoke(nameof(SetDefaultColor), 0.1f);
        //     return;
        // }

        _rb.AddForce(transform.forward * _dashForce, ForceMode.Impulse);
        // _shipRenderer.material.color = _dashColor;
        IsDashing = true;
        DashStateChanged?.Invoke(IsDashing);

        Invoke(nameof(EndDash), _dashDuration);

        if (boostSoundPlayer != null)
        {
            boostSoundPlayer.PlaySound();
        }
    }

    public void EndDash()
    {
        SetDefaultColor();
        IsDashing = false;
        DashStateChanged?.Invoke(IsDashing);
    }
    
    public void Brake()
    {
        if (_gameManager.GamePaused || _localPause) return;
        if (_currentSpeed > 0)
        {
            _currentSpeed -= (_brakeForce * Time.deltaTime);
            if (_currentSpeed < 0) _currentSpeed = 0;
        }
        else if (_currentSpeed < 0)
        {
            _currentSpeed += (_brakeForce * Time.deltaTime);
            if (_currentSpeed > 0) _currentSpeed = 0;
        } 
        else
            _currentSpeed = 0;
        
        if (Mathf.Abs(_currentSpeed) < 0.1f)
            _currentSpeed = 0;
    }

    private void SetDefaultColor()
    {
        _shipRenderer.material.color = _defaultColor;
    }
}
