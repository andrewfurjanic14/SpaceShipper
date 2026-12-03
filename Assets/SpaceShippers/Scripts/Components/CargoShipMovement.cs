using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Moves a cargo ship with a kinematic Rigidbody and optionally keeps the parked
/// ship at a position relative to a moving planet.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CargoShipMovement : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 5f;
    [SerializeField] private float _arrivalDistance = 0.25f;
    [Header("Player Following")]
    [SerializeField, Min(0f), Tooltip("Distance to maintain behind the player while not parked at a planet.")]
    private float _followDistance = 5f;
    [Header("Hyperspace")]
    [SerializeField, Min(0.01f), Tooltip("Player ship travel speed in units per second during hyperspace.")]
    private float _hyperspaceSpeed = 100f;
    [SerializeField, Min(0f), Tooltip("How long the hyperspace prompt remains available after parking, in seconds.")]
    private float _hyperspacePromptDuration = 30f;

    private Rigidbody _rigidbody;
    private Transform _player;
    private Rigidbody _playerRigidbody;
    private PlayerMovement _playerMovement;
    private PlayerController _playerController;
    private bool _isHyperspaceTraveling;
    private bool _playerWasKinematic;
    private bool _playerMovementWasEnabled;
    private bool _playerControllerWasEnabled;

    // A followed destination is stored in the planet's local space so it can be
    // converted back to world space after the planet moves.
    private Transform _parkingPoint;
    private Vector3 _parkingLocalPosition;
    private Vector3 _destinationPosition;
    private bool _followsParkingPoint;

    // State used only to produce periodic diagnostics while a route is active.
    private float _nextProgressLogTime;
    private Vector3 _lastProgressLogPosition;
    private int _fixedUpdatesSinceProgressLog;
    private float _commandedDistanceSinceProgressLog;
    private float _hyperspacePromptExpiresAt;

    /// <summary>Raised once the ship reaches its destination and becomes parked.</summary>
    public event Action Parked;

    private GameManager _gameManager;

    /// <summary>True while the ship is following a route to its destination.</summary>
    public bool IsTraveling { get; private set; }

    /// <summary>True after arrival. A parked ship can continue following a moving planet.</summary>
    public bool IsParked { get; private set; }

    private void Awake()
    {
        _gameManager = FindAnyObjectByType<GameManager>();
        _rigidbody = GetComponent<Rigidbody>();

        // Movement is controlled explicitly in FixedUpdate rather than by gravity
        // or forces, so make this Rigidbody kinematic.
        _rigidbody.useGravity = false;
        _rigidbody.isKinematic = true;

        PlayerController playerController = FindFirstObjectByType<PlayerController>();
        if (playerController == null)
            Debug.LogError("The cargo ship requires a PlayerController to follow when not parked at a planet.", this);
        else
        {
            _playerController = playerController;
            _player = playerController.transform;
            _playerMovement = playerController.GetComponent<PlayerMovement>();
            _playerRigidbody = playerController.GetComponent<Rigidbody>();
        }
    }

    private void Start()
    {
        _gameManager.PlayerInputActions.Player.HyperspeedAccept.performed += context =>
        {
            if (CanEnterHyperspace && !_isHyperspaceTraveling)
                BeginHyperspaceTravel();
        };
    }

    private void Update()
    {
        if (_gameManager == null || _gameManager.GamePaused) return;

        // Report once per unscaled second so diagnostics are not tied to game speed.
        if (!IsTraveling || Time.unscaledTime < _nextProgressLogTime)
            return;

        _nextProgressLogTime = Time.unscaledTime + 1f;
        Vector3 position = _rigidbody.position;

        // "Moved" is the Rigidbody's observed displacement since the prior report;
        // "commanded" is the sum of steps requested during that interval.
        float distanceMoved = Vector3.Distance(position, _lastProgressLogPosition);
        _lastProgressLogPosition = position;

        string targetName;
        string remainingDistance;
        if (_followsParkingPoint && _parkingPoint == null)
        {
            targetName = "destroyed target";
            remainingDistance = "unavailable";
        }
        else
        {
            Vector3 destination = _followsParkingPoint
                ? _parkingPoint.TransformPoint(_parkingLocalPosition)
                : _destinationPosition;
            targetName = _followsParkingPoint ? _parkingPoint.name : "fixed destination";
            remainingDistance = $"{Vector3.Distance(position, destination):F1}";
        }

        Debug.Log(
            $"Cargo ship progress to '{targetName}': moved {distanceMoved:F1} units, " +
            $"commanded {_commandedDistanceSinceProgressLog:F1} units, " +
            $"{remainingDistance} units remaining, {_fixedUpdatesSinceProgressLog} fixed updates, " +
            $"traveling {IsTraveling}, parked {IsParked}, time scale {Time.timeScale:F2}.",
            this);
        _fixedUpdatesSinceProgressLog = 0;
        _commandedDistanceSinceProgressLog = 0f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        // Collisions are diagnostic only; they do not cancel or alter the route.
        if (IsTraveling)
        {
            _gameManager.Log($"Cargo ship collided with '{collision.collider.name}' while traveling.", 7.5f);
            Debug.LogWarning($"Cargo ship collided with '{collision.collider.name}' while traveling.", this);
        }
    }

    private void OnDisable()
    {
        // Warn if the component is disabled before its active route can finish.
        if (Application.isPlaying && IsTraveling)
            Debug.LogWarning("Cargo ship movement was disabled while its route was active.", this);

        if (_isHyperspaceTraveling)
            EndHyperspaceTravel();
    }

    /// <summary>
    /// Travels to the supplied parking transform itself and follows it thereafter.
    /// </summary>
    /// <param name="parkingPoint">A transform representing the desired parking point.</param>
    public void MoveToPlanet(Transform parkingPoint)
    {
        if (parkingPoint == null)
        {
            Debug.LogError("A parking point is required to move the cargo ship.", this);
            return;
        }

        _parkingPoint = parkingPoint;
        _parkingLocalPosition = Vector3.zero;
        _followsParkingPoint = true;
        BeginTravel();
    }

    /// <summary>
    /// Travels to a world-space parking position, then follows that point relative
    /// to the planet as the planet moves.
    /// </summary>
    /// <param name="planet">The moving planet whose local space defines the parking point.</param>
    /// <param name="worldParkingPosition">The desired parking position in world space.</param>
    public void MoveToPlanet(Transform planet, Vector3 worldParkingPosition)
    {
        if (planet == null)
        {
            Debug.LogError("A planet is required to move the cargo ship.", this);
            return;
        }

        _parkingPoint = planet;
        _parkingLocalPosition = planet.InverseTransformPoint(worldParkingPosition);
        _followsParkingPoint = true;
        BeginTravel();
    }

    /// <summary>
    /// Travels to a fixed world-space position that is not attached to a planet.
    /// </summary>
    /// <param name="parkingPosition">The destination in world space.</param>
    public void MoveToPlanet(Vector3 parkingPosition)
    {
        _parkingPoint = null;
        _parkingLocalPosition = Vector3.zero;
        _destinationPosition = parkingPosition;
        _followsParkingPoint = false;
        BeginTravel();
    }

    private void FixedUpdate()
    {
        if (_isHyperspaceTraveling)
            MovePlayerThroughHyperspace();

        _fixedUpdatesSinceProgressLog++;

        // A followed target must still exist. Stop explicitly rather than
        // attempting to calculate a destination from a destroyed transform.
        if (_followsParkingPoint && _parkingPoint == null)
        {
            Debug.LogError("The cargo ship's planet or parking point was destroyed.", this);
            StopTravel();
            return;
        }

        // Travel takes priority over following. When idle, keep the ship parked
        // at its planet or trail behind the player.
        if (!IsTraveling)
        {
            if (IsParked && _followsParkingPoint)
                _rigidbody.MovePosition(_parkingPoint.TransformPoint(_parkingLocalPosition));
            else
                FollowPlayer();
            return;
        }

        // Recompute a followed destination every physics tick so a moving planet
        // does not leave the ship chasing an obsolete world-space position.
        Vector3 destination = _followsParkingPoint
            ? _parkingPoint.TransformPoint(_parkingLocalPosition)
            : _destinationPosition;
        Vector3 position = _rigidbody.position;
        float distanceToDestination = Vector3.Distance(position, destination);
        if (distanceToDestination <= 0f)
        {
            CompleteTravel(destination);
            return;
        }

        // Use the exact remaining distance for the final approach; otherwise
        // convert speed to a per-physics-tick step.
        float requestedDistance = distanceToDestination <= _arrivalDistance
            ? distanceToDestination
            : _moveSpeed * Time.fixedDeltaTime;
        Vector3 nextPosition = Vector3.MoveTowards(position, destination, requestedDistance);
        float distanceMoved = Vector3.Distance(position, nextPosition);
        _commandedDistanceSinceProgressLog += distanceMoved;
        _rigidbody.MovePosition(nextPosition);

        if (nextPosition == destination)
            CompleteTravel(destination);
    }

    private void FollowPlayer()
    {
        if (_player == null)
            return;

        Vector3 followPosition = _player.position - _player.forward * _followDistance;
        Vector3 nextPosition = Vector3.MoveTowards(
            _rigidbody.position,
            followPosition,
            _moveSpeed * Time.fixedDeltaTime);
        _rigidbody.MovePosition(nextPosition);
    }

    private void BeginHyperspaceTravel()
    {
        if (_playerRigidbody == null || _playerMovement == null || _playerController == null)
        {
            Debug.LogError("Hyperspace requires a player Rigidbody, PlayerMovement, and PlayerController.", this);
            return;
        }

        if (_hyperspaceSpeed <= 0f)
        {
            Debug.LogError("Hyperspace speed must be greater than zero.", this);
            return;
        }

        _playerWasKinematic = _playerRigidbody.isKinematic;
        _playerMovementWasEnabled = _playerMovement.enabled;
        _playerControllerWasEnabled = _playerController.enabled;
        _playerController.enabled = false;
        _playerMovement.enabled = false;
        _playerRigidbody.isKinematic = true;
        _isHyperspaceTraveling = true;
    }

    private void MovePlayerThroughHyperspace()
    {
        if (_parkingPoint == null || _playerRigidbody == null)
        {
            Debug.LogError("The hyperspace destination or player Rigidbody was destroyed during travel.", this);
            EndHyperspaceTravel();
            return;
        }

        Vector3 destination = _parkingPoint.TransformPoint(_parkingLocalPosition);
        Vector3 nextPosition = Vector3.MoveTowards(
            _playerRigidbody.position,
            destination,
            _hyperspaceSpeed * Time.fixedDeltaTime);

        if (nextPosition == destination)
        {
            _playerRigidbody.position = destination;
            EndHyperspaceTravel();
        }
        else
        {
            _playerRigidbody.MovePosition(nextPosition);
        }
    }

    private void EndHyperspaceTravel()
    {
        _isHyperspaceTraveling = false;

        if (_playerRigidbody != null)
            _playerRigidbody.isKinematic = _playerWasKinematic;
        if (_playerMovement != null)
            _playerMovement.enabled = _playerMovementWasEnabled;
        if (_playerController != null)
            _playerController.enabled = _playerControllerWasEnabled;
    }

    private void OnGUI()
    {
        if (!CanEnterHyperspace || _isHyperspaceTraveling)
            return;

        GUI.Box(
            new Rect(Screen.width * 0.5f - 120f, Screen.height - 100f, 240f, 40f),
            "Press Ctrl to enter hyperspace");
    }

    private void CompleteTravel(Vector3 destination)
    {
        _rigidbody.MovePosition(destination);
        IsTraveling = false;
        IsParked = true;

        // Keep the followed planet and local offset so FixedUpdate can maintain
        // the parking position as that planet continues to move.
        string targetName = _followsParkingPoint && _parkingPoint != null
            ? _parkingPoint.name
            : "fixed destination";
        Debug.Log($"Cargo ship parked at '{targetName}' at {destination}.", this);
        if (_followsParkingPoint && _parkingPoint != null)
            _hyperspacePromptExpiresAt = Time.time + _hyperspacePromptDuration;
        Parked?.Invoke();
    }

    private bool CanEnterHyperspace =>
        IsParked && _followsParkingPoint && _parkingPoint != null &&
        Time.time < _hyperspacePromptExpiresAt;

    private void BeginTravel()
    {
        IsTraveling = true;
        IsParked = false;

        // Initialize progress diagnostics and report the route's starting range.
        Vector3 destination = _followsParkingPoint
            ? _parkingPoint.TransformPoint(_parkingLocalPosition)
            : _destinationPosition;
        string targetName = _followsParkingPoint ? _parkingPoint.name : "fixed destination";
        float distance = Vector3.Distance(_rigidbody.position, destination);
        _lastProgressLogPosition = _rigidbody.position;
        _nextProgressLogTime = Time.unscaledTime + 1f;
        _fixedUpdatesSinceProgressLog = 0;
        _commandedDistanceSinceProgressLog = 0f;
        _gameManager.Log($"Cargo ship route started to '{targetName}', {distance:F1} units away at {_moveSpeed:F1} units/s.", 7.5f);
        Debug.Log($"Cargo ship route started to '{targetName}', {distance:F1} units away at {_moveSpeed:F1} units/s.", this);
    }

    private void StopTravel()
    {
        // Clear all target state so the ship neither continues nor follows a
        // previously selected planet after an error.
        _parkingPoint = null;
        _parkingLocalPosition = Vector3.zero;
        _followsParkingPoint = false;
        IsTraveling = false;
        IsParked = false;
    }
}
