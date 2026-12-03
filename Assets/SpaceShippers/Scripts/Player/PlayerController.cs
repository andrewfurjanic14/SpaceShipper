using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(UIController))]
[RequireComponent(typeof(CraftingStationDetector))]
[RequireComponent(typeof(Shooter))]
[RequireComponent(typeof(Miner))]
[DefaultExecutionOrder(-100)]
public class PlayerController : MonoBehaviour
{
    #region Dependencies
    private PlayerMovement _playerMovement;
    private Health _health;
    private UIController _UIController;
    private CraftingStationDetector _craftingStationDetector; 
    private Shooter _shooter;
    private Miner _miner;
    private PlayerStats _playerStats;
    private StatHandler _statHandler;

    #endregion

    #region UI
    [SerializeField] private Slider _dashMeter;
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
    private Vector2 _movementInput;
    private float _rollInput;
    #endregion

    private void Awake()
    {
        _inputSystem = new PlayerInputActions();

        _playerMovement = GetComponent<PlayerMovement>();
        _UIController = GetComponent<UIController>();
        _craftingStationDetector = GetComponent<CraftingStationDetector>();
        _shooter = GetComponent<Shooter>();
        _miner = GetComponent<Miner>();
        _health = GetComponent<Health>();
        _statHandler = GetComponent<StatHandler>();

        _playerStats = new();
        _statHandler.Initialize(_playerStats, _UIController.CraftingUI);
    }

    private void OnEnable()
    {
        if (_inputSystem == null) return;
        _inputSystem.Player.Dash.performed += _playerMovement.Dash;
        _inputSystem.Player.Shoot.started  += OnShootStarted;
        _inputSystem.Player.Shoot.canceled += OnShootCanceled;
        _inputSystem.Player.Mine.started  += OnMineStarted;
        // _inputSystem.Player.Mine.canceled += OnMineCanceled;
        _inputSystem.Player.ToggleUI.performed += OnToggleUI;
        
        _inputSystem.Player.Enable();

        _playerStats.OnMaxHealthChanged += _health.AdjustMaxHealth;
        _health.AdjustMaxHealth(_playerStats.MaxHealth); // Sync
    }
    private void OnDisable()
    {
        _inputSystem.Player.Dash.performed -= _playerMovement.Dash;
        _inputSystem.Player.Shoot.started  -= OnShootStarted;
        _inputSystem.Player.Shoot.canceled -= OnShootCanceled;
        _inputSystem.Player.Mine.started  -= OnMineStarted;
        // _inputSystem.Player.Mine.canceled -= OnMineCanceled;
        _inputSystem.Player.ToggleUI.performed -= OnToggleUI;
        
        _inputSystem.Player.Disable();

        if (_shooter != null)
            _shooter.StopFiring();
    }

    void Update()
    {
        if (!_playerMovement) return;
        // read inputs
        _movementInput = _inputSystem.Player.Steer.ReadValue<Vector2>();
        _rollInput = _inputSystem.Player.Roll.ReadValue<float>();
        _isForwardThrusting = _inputSystem.Player.ForwardThrust.IsPressed();
        _isReverseThrusting = _inputSystem.Player.ReverseThrust.IsPressed();
        _isBraking = _inputSystem.Player.Brake.IsPressed();
        _isShooting = _inputSystem.Player.Shoot.IsPressed(); // hold to fire
        _isMining = _inputSystem.Player.Mine.IsPressed();

        // update UI
        _dashMeter.value = _playerMovement.DashPercent;
        _ticksSinceLastStart++;
    }

    private void FixedUpdate()
    {
        // movement
        _playerMovement.Steer(_movementInput);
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
    private void OnShootStarted(InputAction.CallbackContext ctx)
    {
        _shooter.StartFiring();
    } 
    private void OnShootCanceled(InputAction.CallbackContext ctx) => _shooter.StopFiring();
    private void OnMineStarted(InputAction.CallbackContext ctx)
    {
        if (!_miner || _ticksSinceLastStart < 5) return;
        if (_miner._isMining) _miner.StopMining();
        else _miner.StartMining();
    } 
    private void OnMineCanceled(InputAction.CallbackContext ctx) => _miner.StopMining();
    private void OnToggleUI(InputAction.CallbackContext ctx)
    {
       _UIController.ToggleOpen(canCraft: _craftingStationDetector.StationInRange);
    }
}