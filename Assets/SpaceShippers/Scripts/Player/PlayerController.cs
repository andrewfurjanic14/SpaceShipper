using SpaceShippers.Scripts.Player;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(Shooter))]
[RequireComponent(typeof(Miner))]
public class PlayerController : MonoBehaviour
{
    #region Dependencies
    [SerializeField] private Canvas _inventoryCanvas;
    private PlayerMovement _playerMovement;
    private Shooter _shooter;
    private Miner _miner;
    private Health _health;
    private Energy _energy;
    #endregion

    #region States
    private bool _isForwardThrusting;
    private bool _isReverseThrusting;
    private bool _isBraking;
    private bool _isShooting;
    private bool _isMining;
    private uint _ticksSinceLastStart; 
    #endregion

    #region Input Handling
    private PlayerInputActions _inputSystem;
    private Vector2 _steerInput;
    private float _rollInput;
    #endregion

    private GameManager _gameManager;
    public float CurrentScore { get; set; } = 0f;

    private void Awake()
    {
        _inputSystem = new PlayerInputActions();
        
        _playerMovement = GetComponent<PlayerMovement>();
        _health = GetComponent<Health>();
        _energy = GetComponent<Energy>();

        if (_shooter == null)
            _shooter = GetComponent<Shooter>();
        if (_miner == null)
            _miner = GetComponent<Miner>();
        
        _gameManager = FindAnyObjectByType<GameManager>();
        _gameManager.player = gameObject; 
        _gameManager.PlayerController = this;
        _gameManager.PauseGameEvent += OnPause;
        _gameManager.PlayerInputActions = _inputSystem;
    }

    private void OnEnable()
    {
        if (_inputSystem == null) return;
        _inputSystem.Player.Dash.performed += OnDash;
        _playerMovement.DashStateChanged += OnDashStateChanged;

        _inputSystem.Player.Shoot.started  += OnShoot;
        _inputSystem.Player.Shoot.canceled += OnShoot;

        _inputSystem.Player.Mine.started   += OnMine;
        
        _inputSystem.Player.ToggleCheats.performed += ToggleCheats;
        _inputSystem.Player.Pause.performed += TogglePause;

        if (_inventoryCanvas != null && _inventoryCanvas.TryGetComponent<InventoryUI>(out var inventoryUI))
        {
            _inputSystem.Player.ToggleUI.performed += inventoryUI.OnTogglePressed;
        }

        _inputSystem.Player.Enable();
    }
    
    private void ToggleCheats(InputAction.CallbackContext ctx)
    {
        _gameManager.ToggleCheats();
    }
    
    private void TogglePause(InputAction.CallbackContext ctx)
    {
        _gameManager.TogglePause();
    }
    
    private void OnDisable()
    {
        _inputSystem.Player.Dash.performed -= OnDash;

        _inputSystem.Player.Shoot.started  -= OnShoot;
        _inputSystem.Player.Shoot.canceled -= OnShoot;

        _inputSystem.Player.Mine.started   -= OnMine;
        
        _inputSystem.Player.ToggleCheats.performed -= ToggleCheats;
        _inputSystem.Player.Pause.performed -= TogglePause;

        if (_inventoryCanvas != null && _inventoryCanvas.TryGetComponent<InventoryUI>(out var inventoryUI))
        {
            _inputSystem.Player.ToggleUI.performed -= inventoryUI.OnTogglePressed;
        }

        _inputSystem.Player.Disable();

        if (_shooter.IsFiring)
            _shooter.StopFiring();
        if (_miner.IsMining)
            _miner.StopMining();
    }

    void Update()
    {
        if (_gameManager == null || _gameManager.GamePaused) return;
        // Read inputs
        _steerInput = _inputSystem.Player.Steer.ReadValue<Vector2>();
        _rollInput = _inputSystem.Player.Roll.ReadValue<float>();

        // var shootInput = (_inputSystem.Player.Shoot.ReadValue<float>() > 0.2f) ? true : false;
        // if (shootInput) OnShoot(new InputAction.CallbackContext());

        _isForwardThrusting = _inputSystem.Player.ForwardThrust.IsPressed();
        _isReverseThrusting = _inputSystem.Player.ReverseThrust.IsPressed();
        _isBraking = _inputSystem.Player.Brake.IsPressed() || _inputSystem.Player.Brake.ReadValue<float>() > 0.1f;

        _ticksSinceLastStart++;
    }

    private void FixedUpdate()
    {
        if (_gameManager == null || _gameManager.GamePaused) return;
        // Movement
        _playerMovement.Steer(_steerInput);
        _playerMovement.Roll(_rollInput);

        if (_isBraking)
        {
            _playerMovement.Brake();
        } 
        else if (_isForwardThrusting)
        {
            _playerMovement.ForwardThrust();
        }
        else if (_isReverseThrusting)
        {
            _playerMovement.ReverseThrust();
        }
    }
    private void OnShoot(InputAction.CallbackContext ctx)
    {
        if (_playerMovement.IsDashing) return;
        if (ctx.action.IsPressed() || ctx.ReadValue<float>() > 0.1f)
        {
            if (_miner.IsMining)
                _miner.StopMining();
            _shooter.StartFiring();
        } 
        else
        {
            _shooter.StopFiring();
        }
    } 
    private void OnMine(InputAction.CallbackContext ctx)
    {
        if (_playerMovement.IsDashing || _ticksSinceLastStart < 5 || _gameManager == null || _gameManager.GamePaused) return;

        if (!_miner.IsMining)
        {
            if (_shooter.IsFiring)
                _shooter.StopFiring();
            _miner.StartMining();
            _isMining = true;
        }
        else
        {
            _miner.StopMining();
            _isMining = false;
        }
    } 
    private void OnDash(InputAction.CallbackContext ctx)
    {
        if (_gameManager == null || _gameManager.GamePaused) return;
        
        if (_miner.IsMining)
            _miner.StopMining();
        else if (_shooter.IsFiring)
            _shooter.StopFiring();
        
        _playerMovement.Dash();
    }
    private void OnDashStateChanged(bool isDashing)
    {
        if (_playerMovement.IsDashing) return;

        if (_gameManager == null || _gameManager.GamePaused) return;

        if (_isShooting)
            _shooter.StartFiring();
        else if (_isMining)
            _miner.StartMining();
    }
    
    public void GiveHealth(float amount)
    {
        if (_health != null)
        {
            _health.Heal(amount);
        }
    }
    
    public void GiveEnergy(float amount)
    {
        if (_energy != null)
        {
            _energy.Recharge(amount);
        }
    }

    private void OnPause()
    {
        _gameManager.Log("Game Paused", 3f);
    }
}