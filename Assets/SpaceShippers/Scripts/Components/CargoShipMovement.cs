using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Moves a cargo ship with a kinematic Rigidbody using acceleration and rotation
/// limits, parks at a standoff distance from a planet while tracking its motion,
/// trails the player when idle, and decelerates the player into hyperspace.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Health))]
public class CargoShipMovement : MonoBehaviour
{
    [Header("Movement & Arrival")]
    [SerializeField, Min(0f)] private float _moveSpeed = 5f;
    [SerializeField, Min(0.01f)] private float _maxAcceleration = 10f;
    [SerializeField, Min(0.01f)] private float _accelerationDelta = 10f;
    [SerializeField, Min(0f), Tooltip("Distance away from the target/planet surface where the ship parks.")]
    private float _arrivalDistance = 1500f;
    [SerializeField, Min(0f), Tooltip("Deadband radius around the parking point before snapping/completing arrival.")]
    private float _parkSnapRadius = 1f;
    [SerializeField, Min(0f), Tooltip("Max turn rate in degrees per second.")]
    private float _maxRotationSpeed = 90f;
    [SerializeField, Min(0f), Tooltip("Angular acceleration in degrees per second squared.")]
    private float _rotationAcceleration = 180f;

    [Header("Player Following")]
    [SerializeField, Min(0f), Tooltip("Distance to maintain behind the player while not parked at a planet.")]
    private float _followDistance = 5f;

    [Header("Hyperspace")]
    [SerializeField, Min(0.01f), Tooltip("Top player ship travel speed in units per second during hyperspace.")]
    private float _hyperspaceSpeed = 100f;
    [SerializeField, Min(0.01f), Tooltip("Deceleration rate in units/s^2 when slowing down out of hyperspace.")]
    private float _hyperspaceDeceleration = 80f;
    [SerializeField, Min(0f), Tooltip("Desired stop range (in units) away from this cargo ship.")]
    private float _hyperspaceStopDistance = 25f;
    [SerializeField, Min(0f), Tooltip("How long the hyperspace prompt remains available after parking, in seconds.")]
    private float _hyperspacePromptDuration = 30f;
    
    [Header("Terrestrial Raycast")]
    [SerializeField, Tooltip("Layer mask containing terrestrial planet surfaces.")]
    private LayerMask _terrestrialLayer;
    [SerializeField, Min(1f), Tooltip("Max distance for the cargo ship's terrestrial raycast.")]
    private float _terrestrialRaycastMaxDistance = 20000f;
    
    [Header("Follow Range Trigger")]
    [SerializeField, Tooltip("Layer mask used to identify the player object(s).")]
    private LayerMask _playerLayer;
    [SerializeField, Tooltip("Optional trigger SphereCollider defining follow range. If assigned, its radius can sync with Follow Distance.")]
    private SphereCollider _followRangeTrigger;
    [SerializeField, Tooltip("Automatically sets the trigger SphereCollider's radius to _followDistance.")]
    private bool _syncTriggerRadiusToFollowDistance = true;

    private bool _playerInFollowRange;
    private bool _isClosingToFollowRange;

    private float _currentSpeed;
    private float _currentAcceleration;
    private float _currentRotationSpeed;
    private float _currentHyperspaceSpeed;

    private Rigidbody _rigidbody;
    private Transform _player;
    private Rigidbody _playerRigidbody;
    private PlayerMovement _playerMovement;
    private PlayerController _playerController;
    private GameManager _gameManager;
    private Health _health;
    [SerializeField] private float _healthPerSecond = 1f;

    private bool _isHyperspaceTraveling;
    private bool _playerWasKinematic;
    private bool _playerMovementWasEnabled;
    private bool _playerControllerWasEnabled;

    // Stored in the planet's local space so a moving planet carries the parking point cleanly.
    private Transform _parkingPoint;
    private Vector3 _parkingLocalPosition;
    private Vector3 _destinationPosition;
    private bool _followsParkingPoint;

    // Periodic route diagnostics.
    private float _nextProgressLogTime;
    private Vector3 _lastProgressLogPosition;
    private int _fixedUpdatesSinceProgressLog;
    private float _commandedDistanceSinceProgressLog;
    private float _hyperspacePromptExpiresAt;

    /// <summary>Raised once the ship reaches its destination and becomes parked.</summary>
    public event Action Parked;

    /// <summary>True while the ship is following a route to its destination.</summary>
    public bool IsTraveling { get; private set; }

    /// <summary>True after arrival. A parked ship can continue following a moving planet.</summary>
    public bool IsParked { get; private set; }

    public float ArrivalDistance
    {
        get => _arrivalDistance;
        set => _arrivalDistance = Mathf.Max(0f, value);
    }

    private bool CanEnterHyperspace =>
        IsParked && _followsParkingPoint && _parkingPoint != null &&
        Time.time < _hyperspacePromptExpiresAt;

    private void Awake()
    {
        _gameManager = FindAnyObjectByType<GameManager>();
        _gameManager.CargoShip = gameObject;
        _gameManager.CargoShipMovement = this;
        _gameManager.CargoShipDeathEvent += OnDeathLog;
        _health = GetComponent<Health>();
        _health.Died += OnDeath;
        _rigidbody = GetComponent<Rigidbody>();

        _rigidbody.useGravity = false;
        _rigidbody.isKinematic = true;

        PlayerController playerController = FindFirstObjectByType<PlayerController>();
        if (playerController == null)
        {
            Debug.LogError("The cargo ship requires a PlayerController to follow when not parked at a planet.", this);
        }
        else
        {
            _playerController = playerController;
            _player = playerController.transform;
            _playerMovement = playerController.GetComponent<PlayerMovement>();
            _playerRigidbody = playerController.GetComponent<Rigidbody>();
        }
        
        if (_terrestrialLayer.value == 0)
        {
            int terrestrialIndex = LayerMask.NameToLayer("Terrestrial");
            if (terrestrialIndex >= 0)
                _terrestrialLayer = 1 << terrestrialIndex;
        }
    }
    
    private void OnDeathLog()
    {
        _gameManager.Log("The cargo ship has been destroyed.", 10f);
    }

    private void OnDeath()
    {
        _gameManager.OnCargoShipDeath();
        gameObject.SetActive(false);
    }

    private void Start()
    {
        if (_gameManager != null && _gameManager.PlayerInputActions != null)
        {
            _gameManager.PlayerInputActions.Player.HyperspeedAccept.performed += OnHyperspeedAccepted;
        }
    }

    private void OnHyperspeedAccepted(InputAction.CallbackContext context)
    {
        if (CanEnterHyperspace && !_isHyperspaceTraveling)
            BeginHyperspaceTravel();
    }

    private void Update()
    {
        if (_gameManager == null || _gameManager.GamePaused)
            return;

        if (!IsTraveling || _isClosingToFollowRange)
        {
            _health.Heal(_healthPerSecond * Time.deltaTime);
        }
        
        if (!IsTraveling || Time.unscaledTime < _nextProgressLogTime)
            return;

        _nextProgressLogTime = Time.unscaledTime + 1f;
        Vector3 position = _rigidbody.position;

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
            Vector3 destination = GetCurrentDestination();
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
        if (IsTraveling && _gameManager != null)
        {
            _gameManager.Log($"Cargo ship collided with '{collision.collider.name}' while traveling.", 7.5f);
            Debug.LogWarning($"Cargo ship collided with '{collision.collider.name}' while traveling.", this);
        }
    }

    private void OnDisable()
    {
        if (Application.isPlaying && IsTraveling)
            Debug.LogWarning("Cargo ship movement was disabled while its route was active.", this);

        if (_isHyperspaceTraveling)
            EndHyperspaceTravel();
    }
    
    /// <summary>
    /// Raycasts against the terrestrial layer from rayOrigin along rayDirection to find
    /// the terrestrial surface, returning a point _arrivalDistance outward from the surface.
    /// </summary>
    public bool TryComputeTerrestrialDestination(
        Vector3 rayOrigin,
        Vector3 rayDirection,
        out Transform hitPlanet,
        out Vector3 standoffWorldPosition)
    {
        hitPlanet = null;
        standoffWorldPosition = Vector3.zero;

        if (rayDirection.sqrMagnitude < 0.0001f)
            return false;

        Vector3 dir = rayDirection.normalized;
        int mask = _terrestrialLayer.value != 0 ? _terrestrialLayer.value : Physics.DefaultRaycastLayers;

        if (!Physics.Raycast(rayOrigin, dir, out RaycastHit hit, _terrestrialRaycastMaxDistance, mask, QueryTriggerInteraction.Ignore))
            return false;

        hitPlanet = hit.collider.transform.root;

        // Outward direction from the planet center if available, otherwise hit.normal.
        Vector3 outwardDir = hit.normal.normalized;
        if (hitPlanet != null)
        {
            Vector3 fromCenter = hit.point - hitPlanet.position;
            if (fromCenter.sqrMagnitude > 0.0001f)
                outwardDir = fromCenter.normalized;
        }

        float standoff = Mathf.Max(0f, _arrivalDistance);
        standoffWorldPosition = hit.point + outwardDir * standoff;
        return true;
    }
    
    /// <summary>
    /// Resolves a safe parking point for a terrestrial landing, ensuring the position is not inside the planet.
    /// </summary>
    private Vector3 ResolveSafeTerrestrialParkingPoint(Transform planet, Vector3 candidateWorldPos)
    {
        if (planet == null)
            return candidateWorldPos;

        int mask = _terrestrialLayer.value != 0 ? _terrestrialLayer.value : Physics.DefaultRaycastLayers;
        Vector3 fromPlanet = candidateWorldPos - planet.position;
        float candidateRadius = fromPlanet.magnitude;
        Vector3 radialDir = candidateRadius > 0.0001f
            ? fromPlanet / candidateRadius
            : Vector3.up;

        // Start well outside the planet along the radial direction and cast inward
        // to find the true terrestrial surface radius along this direction.
        float probeDistance = Mathf.Max(candidateRadius, 1000f) + 10000f;
        Vector3 rayStart = planet.position + radialDir * probeDistance;

        if (Physics.Raycast(rayStart, -radialDir, out RaycastHit hit, probeDistance + 1000f, mask, QueryTriggerInteraction.Ignore))
        {
            float surfaceRadius = Vector3.Distance(planet.position, hit.point);
            float requiredRadius = surfaceRadius + Mathf.Max(0f, _arrivalDistance);
            return planet.position + radialDir * requiredRadius;
        }

        return candidateWorldPos;
    }

    private void OnDestroy()
    {
        if (_gameManager != null && _gameManager.PlayerInputActions != null)
        {
            _gameManager.PlayerInputActions.Player.HyperspeedAccept.performed -= OnHyperspeedAccepted;
        }
    }

    /// <summary>
    /// Computes a parking point at _arrivalDistance away from a surface hit along the
    /// incoming ray direction (or outward from the hit normal if rayDirection is zero).
    /// </summary>
    public Vector3 ComputeSurfaceStandoffPoint(RaycastHit hit, Vector3 rayDirection, float? customArrivalDistance = null)
    {
        float standoff = Mathf.Max(0f, customArrivalDistance ?? _arrivalDistance);
        Vector3 retreatDir = rayDirection.sqrMagnitude > 0.0001f
            ? -rayDirection.normalized
            : hit.normal.normalized;

        return hit.point + retreatDir * standoff;
    }

    /// <summary>
    /// Travels to a parking point offset by _arrivalDistance from the planet surface hit
    /// along the player's aim ray, then follows that relative point on the planet.
    /// </summary>
    public void MoveToPlanetSurfaceHit(Transform planet, RaycastHit hit, Vector3 rayDirection)
    {
        if (planet == null)
        {
            Debug.LogError("A planet is required to move the cargo ship.", this);
            return;
        }

        Vector3 standoffWorldPos = ComputeSurfaceStandoffPoint(hit, rayDirection);
        MoveToPlanet(planet, standoffWorldPos);
    }

    /// <summary>
    /// Travels to the supplied parking transform and follows it thereafter.
    /// </summary>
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
    public void MoveToPlanet(Transform planet, Vector3 worldParkingPosition)
    {
        if (planet == null)
        {
            Debug.LogError("A planet is required to move the cargo ship.", this);
            return;
        }

        Vector3 safeWorldPosition = ResolveSafeTerrestrialParkingPoint(planet, worldParkingPosition);
        _parkingPoint = planet;
        _parkingLocalPosition = planet.InverseTransformPoint(safeWorldPosition);
        _followsParkingPoint = true;
        BeginTravel();
    }

    /// <summary>
    /// Travels to a fixed world-space position that is not attached to a planet.
    /// </summary>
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

        if (_followsParkingPoint && _parkingPoint == null)
        {
            Debug.LogError("The cargo ship's planet or parking point was destroyed.", this);
            StopTravel();
            return;
        }

        if (!IsTraveling)
        {
            if (IsParked && _followsParkingPoint)
            {
                // Keep the parked ship smoothly aligned with its moving planet parking spot.
                Vector3 parkedTarget = _parkingPoint.TransformPoint(_parkingLocalPosition);
                _rigidbody.MovePosition(parkedTarget);
            }
            else
            {
                FollowPlayer();
            }
            return;
        }

        Vector3 destination = GetCurrentDestination();
        float distanceToDestination = Vector3.Distance(_rigidbody.position, destination);

        if (distanceToDestination <= _parkSnapRadius)
        {
            CompleteTravel(destination);
            return;
        }

        Vector3 nextPosition = StepTowardTargetWithAcceleration(
            destination,
            _moveSpeed,
            ref _currentSpeed,
            ref _currentAcceleration,
            ref _currentRotationSpeed,
            _parkSnapRadius);

        float distanceMoved = Vector3.Distance(_rigidbody.position, nextPosition);
        _commandedDistanceSinceProgressLog += distanceMoved;
        _rigidbody.MovePosition(nextPosition);

        if (Vector3.Distance(nextPosition, destination) <= _parkSnapRadius)
            CompleteTravel(nextPosition);
    }
    
    private void ConfigureFollowRangeTrigger()
    {
        if (_followRangeTrigger == null)
            return;

        _followRangeTrigger.isTrigger = true;
        if (_syncTriggerRadiusToFollowDistance)
            _followRangeTrigger.radius = Mathf.Max(0f, _followDistance);
    }
    
    private bool IsPlayerObject(Collider other)
    {
        if (other == null)
            return false;

        if (_player != null && (other.transform == _player || other.transform.IsChildOf(_player)))
            return true;

        if (_playerLayer.value != 0)
            return ((1 << other.gameObject.layer) & _playerLayer.value) != 0;

        return false;
    }

    private void HandlePlayerEnteredFollowRange(Collider other)
    {
        if (!IsPlayerObject(other))
            return;

        _playerInFollowRange = true;
        _isClosingToFollowRange = false;
        IsParked = false; 
        _followsParkingPoint = false; 
        _parkingPoint = null; 
        _isClosingToFollowRange = false;
    }

    private void HandlePlayerExitedFollowRange(Collider other)
    {
        if (!IsPlayerObject(other))
            return;

        _playerInFollowRange = false;

        if (!IsTraveling && !IsParked)
            _isClosingToFollowRange = true;
    }

    private void OnTriggerEnter(Collider other) => HandlePlayerEnteredFollowRange(other);
    private void OnTriggerExit(Collider other) => HandlePlayerExitedFollowRange(other);

    private void FollowPlayer()
    {
        if (_player == null || IsParked)
            return;

        // If no SphereCollider trigger is assigned, fall back to a distance check.
        if (_followRangeTrigger == null)
        {
            float dist = Vector3.Distance(_rigidbody.position, _player.position);
            float outer = Mathf.Max(0f, _followDistance) + Mathf.Max(_parkSnapRadius, 2f);
            float inner = Mathf.Max(0f, _followDistance) * 0.85f;

            if (dist > outer) _isClosingToFollowRange = true;
            else if (dist <= inner) _isClosingToFollowRange = false;
        }

        if (!_isClosingToFollowRange)
        {
            _currentAcceleration = Mathf.MoveTowards(
                _currentAcceleration,
                0f,
                _accelerationDelta * Time.fixedDeltaTime);
            _currentSpeed = Mathf.MoveTowards(
                _currentSpeed,
                0f,
                Mathf.Max(_maxAcceleration, _accelerationDelta) * Time.fixedDeltaTime);
            _currentRotationSpeed = Mathf.MoveTowards(
                _currentRotationSpeed,
                0f,
                _rotationAcceleration * Time.fixedDeltaTime);

            if (_currentSpeed <= 0.01f)
            {
                _currentSpeed = 0f;
                _currentAcceleration = 0f;
            }
            else
            {
                Vector3 forward = _rigidbody.rotation * Vector3.forward;
                _rigidbody.MovePosition(_rigidbody.position + forward * (_currentSpeed * Time.fixedDeltaTime));
            }
            return;
        }

        Vector3 trailingAnchor = _player.position - _player.forward * Mathf.Max(0f, _followDistance);
        Vector3 nextPosition = StepTowardTargetWithAcceleration(
            trailingAnchor,
            _moveSpeed,
            ref _currentSpeed,
            ref _currentAcceleration,
            ref _currentRotationSpeed,
            Mathf.Max(_parkSnapRadius, 1f));

        _rigidbody.MovePosition(nextPosition);
    }

    private Vector3 StepTowardTargetWithAcceleration(
        Vector3 targetPosition,
        float maxSpeed,
        ref float currentSpeed,
        ref float currentAcceleration,
        ref float currentRotationSpeed,
        float arrivalBuffer)
    {
        Vector3 currentPos = _rigidbody.position;
        Vector3 toTarget = targetPosition - currentPos;
        float distance = toTarget.magnitude;

        if (distance <= 0.0001f)
        {
            currentSpeed = 0f;
            currentAcceleration = 0f;
            return targetPosition;
        }

        Vector3 desiredDirection = toTarget / distance;

        // Rotate smoothly toward the travel direction.
        if (desiredDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(desiredDirection, Vector3.up);
            currentRotationSpeed = Mathf.MoveTowards(
                currentRotationSpeed,
                _maxRotationSpeed,
                _rotationAcceleration * Time.fixedDeltaTime);

            Quaternion nextRot = Quaternion.RotateTowards(
                _rigidbody.rotation,
                targetRot,
                currentRotationSpeed * Time.fixedDeltaTime);
            _rigidbody.MoveRotation(nextRot);
        }

        // Compute kinematic braking distance so the ship slows down smoothly before arrival.
        float decel = Mathf.Max(_maxAcceleration, 0.01f);
        float stoppingDistance = (currentSpeed * currentSpeed) / (2f * decel);
        bool shouldBrake = distance <= stoppingDistance + arrivalBuffer;

        float targetAccel = shouldBrake ? -_maxAcceleration : _maxAcceleration;
        currentAcceleration = Mathf.MoveTowards(
            currentAcceleration,
            targetAccel,
            _accelerationDelta * Time.fixedDeltaTime);

        currentSpeed += currentAcceleration * Time.fixedDeltaTime;
        currentSpeed = Mathf.Clamp(currentSpeed, 0f, maxSpeed);

        // Blend slightly toward desiredDirection if turning sharply so long-range routes stay accurate.
        Vector3 forward = _rigidbody.rotation * Vector3.forward;
        float alignment = Vector3.Dot(forward, desiredDirection);
        Vector3 moveDirection = alignment < 0.5f
            ? Vector3.Slerp(forward, desiredDirection, 0.5f).normalized
            : desiredDirection;

        float step = Mathf.Min(currentSpeed * Time.fixedDeltaTime, distance);
        return currentPos + moveDirection * step;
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

        if (!_isHyperspaceTraveling)
        {
            _playerWasKinematic = _playerRigidbody.isKinematic;
            _playerMovementWasEnabled = _playerMovement.enabled;
            _playerControllerWasEnabled = _playerController.enabled;
        }

        _playerController.enabled = false;
        _playerMovement.enabled = false;
        _playerRigidbody.isKinematic = true;

        _currentHyperspaceSpeed = _hyperspaceSpeed;
        _isHyperspaceTraveling = true;
    }

    private void MovePlayerThroughHyperspace()
    {
        if (!_isHyperspaceTraveling)
            return;

        if (_playerRigidbody == null)
        {
            Debug.LogError("The player Rigidbody was destroyed during hyperspace travel.", this);
            EndHyperspaceTravel();
            return;
        }

        Vector3 shipPosition = _rigidbody.position;
        Vector3 playerPos = _playerRigidbody.position;
        Vector3 toShip = shipPosition - playerPos;
        float distanceToShip = toShip.magnitude;
        float desiredStandoff = Mathf.Max(0f, _hyperspaceStopDistance);
        float arrivalTolerance = Mathf.Max(1f, desiredStandoff * 0.02f);

        // Arrived at or inside the requested standoff distance from the cargo ship.
        if (distanceToShip <= desiredStandoff + arrivalTolerance)
        {
            Vector3 settleDir = distanceToShip > 0.0001f
                ? toShip / distanceToShip
                : -(_playerRigidbody.rotation * Vector3.forward);
            _playerRigidbody.MovePosition(shipPosition - settleDir * desiredStandoff);
            EndHyperspaceTravel();
            return;
        }

        Vector3 dirToShip = toShip / distanceToShip;
        float distanceToStopBoundary = distanceToShip - desiredStandoff;

        float decel = Mathf.Max(_hyperspaceDeceleration, 0.01f);
        float stoppingDistance = (_currentHyperspaceSpeed * _currentHyperspaceSpeed) / (2f * decel);

        if (distanceToStopBoundary <= stoppingDistance)
        {
            _currentHyperspaceSpeed = Mathf.MoveTowards(
                _currentHyperspaceSpeed,
                0f,
                decel * Time.fixedDeltaTime);
        }
        else
        {
            _currentHyperspaceSpeed = Mathf.MoveTowards(
                _currentHyperspaceSpeed,
                _hyperspaceSpeed,
                decel * Time.fixedDeltaTime);
        }

        // Keep a minimum creep speed once inside the final approach window so it never stalls.
        float minApproachSpeed = distanceToStopBoundary < 250f ? 25f : 0f;
        float effectiveSpeed = Mathf.Max(_currentHyperspaceSpeed, minApproachSpeed);

        float maxAllowedStep = Mathf.Max(0f, distanceToShip - desiredStandoff);
        float stepDistance = Mathf.Min(effectiveSpeed * Time.fixedDeltaTime, maxAllowedStep);

        if (stepDistance >= maxAllowedStep - 0.05f)
        {
            _playerRigidbody.MovePosition(shipPosition - dirToShip * desiredStandoff);
            EndHyperspaceTravel();
            return;
        }

        _playerRigidbody.MovePosition(playerPos + dirToShip * stepDistance);
    }

    private void EndHyperspaceTravel()
    {
        _isHyperspaceTraveling = false;
        _currentHyperspaceSpeed = 0f;

        if (_playerRigidbody != null)
        {
            // Player ships normally use non-kinematic physics; restore saved state safely.
            bool targetKinematic = _playerWasKinematic;
            _playerRigidbody.isKinematic = targetKinematic;
            if (!targetKinematic)
            {
                _playerRigidbody.linearVelocity = Vector3.zero;
                _playerRigidbody.angularVelocity = Vector3.zero;
            }
        }

        if (_playerMovement != null)
            _playerMovement.enabled = _playerMovementWasEnabled || !_playerWasKinematic;
        if (_playerController != null)
            _playerController.enabled = _playerControllerWasEnabled || !_playerWasKinematic;
    }

    private void OnGUI()
    {
        if (!CanEnterHyperspace || _isHyperspaceTraveling)
            return;

        GUI.Box(
            new Rect(Screen.width * 0.5f - 120f, Screen.height - 100f, 240f, 40f),
            "Press R-Ctrl or A-Button \n(on controller) to enter hyperspace");
    }

    private void CompleteTravel(Vector3 finalPosition)
    {
        _rigidbody.MovePosition(finalPosition);
        IsTraveling = false;
        _isClosingToFollowRange = false; 
        IsParked = true;
        ResetMotionKinematics();

        string targetName = _followsParkingPoint && _parkingPoint != null
            ? _parkingPoint.name
            : "fixed destination";
        Debug.Log($"Cargo ship parked at '{targetName}' at {finalPosition}.", this);

        if (_followsParkingPoint && _parkingPoint != null)
            _hyperspacePromptExpiresAt = Time.time + _hyperspacePromptDuration;

        Parked?.Invoke();
    }

    private void BeginTravel()
    {
        IsTraveling = true;
        IsParked = false;
        _isClosingToFollowRange = false; 
        ResetMotionKinematics();

        Vector3 destination = GetCurrentDestination();
        string targetName = _followsParkingPoint && _parkingPoint != null
            ? _parkingPoint.name
            : "fixed destination";
        float distance = Vector3.Distance(_rigidbody.position, destination);

        _lastProgressLogPosition = _rigidbody.position;
        _nextProgressLogTime = Time.unscaledTime + 1f;
        _fixedUpdatesSinceProgressLog = 0;
        _commandedDistanceSinceProgressLog = 0f;

        if (_gameManager != null)
            _gameManager.Log($"Cargo ship route started to '{targetName}', {distance:F1} units away at {_moveSpeed:F1} units/s.", 7.5f);

        Debug.Log($"Cargo ship route started to '{targetName}', {distance:F1} units away at {_moveSpeed:F1} units/s.", this);
    }

    private void StopTravel()
    {
        _parkingPoint = null;
        _parkingLocalPosition = Vector3.zero;
        _isClosingToFollowRange = false; 
        _followsParkingPoint = false;
        IsTraveling = false;
        IsParked = false;
        ResetMotionKinematics();
    }

    private void ResetMotionKinematics()
    {
        _currentSpeed = 0f;
        _currentAcceleration = 0f;
        _currentRotationSpeed = 0f;
    }

    private Vector3 GetCurrentDestination()
    {
        return _followsParkingPoint && _parkingPoint != null
            ? _parkingPoint.TransformPoint(_parkingLocalPosition)
            : _destinationPosition;
    }
}