using System;
using SpaceShippers.Scripts;
using SpaceShippers.Scripts.Player;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Core cargo-ship controller.
///
/// This script owns all movement state and Rigidbody updates. It does not decide
/// which planet or parking point to use; another component (currently
/// CargoShipPlanetPreview) decides a destination and passes it here through
/// MoveToPlanet(...). While parked, this script converts and stores the parking
/// position in the planet's local coordinate space so a moving planet carries the
/// ship along with it. While not traveling or parked, it trails the player.
///
/// Hyperspace is a second, controlled player-movement mode initiated only after
/// the ship is parked at a planet and within a short acceptance window.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Health))]
public class CargoShipMovement : MonoBehaviour
{
    // Inspector-tunable route and turning behavior.
    [Header("Movement & Arrival")]
    // Maximum linear speed reached by StepTowardTargetWithAcceleration.
    [SerializeField, Min(0f)] private float _moveSpeed = 5f;
    // Limits how strongly linear speed can change per acceleration step.
    [SerializeField, Min(0.01f)] private float _maxAcceleration = 10f;
    // How quickly _currentAcceleration moves toward an accelerating or braking value.
    [SerializeField, Min(0.01f)] private float _accelerationDelta = 10f;
    // Default radius above a detected terrestrial surface where the ship parks.
    [SerializeField, Min(0f), Tooltip("Distance away from the target/planet surface where the ship parks.")]
    private float _arrivalDistance = 1500f;
    // Both an arrival tolerance and a small minimum movement amount for route and following checks.
    [SerializeField, Min(0f), Tooltip("Deadband radius around the parking point before snapping/completing arrival.")]
    private float _parkSnapRadius = 1f;
    // Maximum angular speed in degrees per second.
    [SerializeField, Min(0f), Tooltip("Max turn rate in degrees per second.")]
    private float _maxRotationSpeed = 90f;
    // Angular acceleration/deceleration used to reach _maxRotationSpeed.
    [SerializeField, Min(0f), Tooltip("Angular acceleration in degrees per second squared.")]
    private float _rotationAcceleration = 180f;

    // Inspector-tunable behavior used when the ship is idle.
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

    // Trigger and fallback-follow state. A trigger on the player side can temporarily
    // stop the ship before the ship falls back to its default trailing behavior.
    private bool _playerInFollowRange;
    private bool _isClosingToFollowRange;

    // Current motion values are reset at route boundaries and updated in FixedUpdate.
    private float _currentSpeed;
    private float _currentAcceleration;
    private float _currentRotationSpeed;
    // Separate speed state for the player, not the cargo ship, during hyperspace.
    private float _currentHyperspaceSpeed;

    // Rigidbody is cached because all motion uses MovePosition/MoveRotation instead of
    // AddForce, keeping route and parking behavior deterministic and kinematic.
    private Rigidbody _rigidbody;
    // Player references are found once in Awake and used for following/hyperspace.
    private Transform _player;
    private Rigidbody _playerRigidbody;
    private PlayerMovement _playerMovement;
    private PlayerController _playerController;
    private GameManager _gameManager;
    private Health _health;
    private PlayerStats _playerStats;
    // Passive Health recovery only while the ship is not executing a travel route.
    [SerializeField] private float _healthPerSecond = 1f;

    // Hyperspace preserves the player's original component/physics state so it can
    // restore the state exactly when the player reaches the cargo ship.
    private bool _isHyperspaceTraveling;
    private bool _playerWasKinematic;
    private bool _playerMovementWasEnabled;
    private bool _playerControllerWasEnabled;

    // A planet-relative route stores the planet and a local-space position. This
    // differs from fixed routes, which store only _destinationPosition in world space.
    // Storing planet-local coordinates makes motion of an orbiting/rotating planet
    // update the destination without rebuilding the route every physics frame.
    private Transform _parkingPoint;
    private Vector3 _parkingLocalPosition;
    private Vector3 _destinationPosition;
    private bool _followsParkingPoint;

    // Periodic diagnostics only; these fields do not participate in movement decisions.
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
        // Register with GameManager once so UI/regen/death systems can locate the ship
        // and so CargoShipPlanetPreview and this component share the same GameManager data.
        _gameManager = FindAnyObjectByType<GameManager>();
        _gameManager.CargoShip = gameObject;
        _gameManager.CargoShipMovement = this;
        _gameManager.CargoShipDeathEvent += OnDeathLog;
        // RequireComponent guarantees Health exists, but cache it once for route healing and death.
        _health = GetComponent<Health>();
        _health.Died += OnDeath;
        // Movement is implemented as kinematic Rigidbody interpolation so external forces
        // cannot introduce an unplanned route deviation.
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
            // The serialized mask is optional. Falling back to the named Terrestrial
            // layer keeps the helper methods usable after prefab/scene setup.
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
        // Hyperspace is handled here rather than in the preview: the preview only
        // creates a route, while this script validates whether a parked route is eligible.
        if (_gameManager != null && _gameManager.PlayerInputActions != null)
        {
            _gameManager.PlayerInputActions.Player.HyperspeedAccept.performed += OnHyperspeedAccepted;
        }

        _playerStats = _gameManager.playerStats;
        _playerStats.OnCargoMaxShipHealthChanged += OnMaxHealthChanged;
    }

    private void OnMaxHealthChanged(float multiplier)
    {
        if (_health == null) return;

        // Adds (multiplier - 1) x the current max, so 2x doubles it
        _health.AdjustMaxHealth(_health.Max * (multiplier - 1f));
    }

    private void OnHyperspeedAccepted(InputAction.CallbackContext context)
    {
        // CanEnterHyperspace combines the parked state, planet-relative park, target
        // existence, and prompt timeout. It prevents repeated hyperspace starts or
        // use of the prompt while a route is active.
        if (CanEnterHyperspace && !_isHyperspaceTraveling)
            BeginHyperspaceTravel();
    }

    private void Update()
    {
        if (_gameManager == null || _gameManager.GamePaused)
            return;

        // Traveling routes do not passively heal. Healing resumes when following the
        // player or when parked, so combat damage is not regenerated during a route.
        if (!IsTraveling || _isClosingToFollowRange)
        {
            _health.Heal(_healthPerSecond * Time.deltaTime);
        }
        
        // Progress diagnostics are throttled to one real-time log per second.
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
        // Route collision feedback is informational; physics is kinematic and no
        // collision response is added to the ship's programmed route.
        if (IsTraveling && _gameManager != null)
        {
            _gameManager.Log($"Cargo ship collided with '{collision.collider.name}' while traveling.", 7.5f);
            Debug.LogWarning($"Cargo ship collided with '{collision.collider.name}' while traveling.", this);
        }
    }

    private void OnDisable()
    {
        // OnDisable can happen during scene teardown or explicit shutdown. If this was
        // a physics-controlled hyperspace session, restore the player before disabling.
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

        // A zero-length ray has no meaningful surface direction and is rejected
        // instead of being normalized to an invalid Unity vector.
        if (rayDirection.sqrMagnitude < 0.0001f)
            return false;

        Vector3 dir = rayDirection.normalized;
        int mask = _terrestrialLayer.value != 0 ? _terrestrialLayer.value : Physics.DefaultRaycastLayers;

        if (!Physics.Raycast(rayOrigin, dir, out RaycastHit hit, _terrestrialRaycastMaxDistance, mask, QueryTriggerInteraction.Ignore))
            return false;

        // The root transform represents the planet object, even if the hit was on
        // a child collider. This also supports assembled terrestrial planet hierarchies.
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
        // Planet-relative routes need a collision-safe point even if the preview's
        // supplied candidate or local geometry would place the ship too near the surface.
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
        // Hyperspace temporarily takes control of the player. It runs first so the
        // cargo ship remains stationary/parked while that player-specific state is active.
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
                // TransformPoint applies both planet motion and rotation to the saved
                // local parking point. MovePosition is used instead of parenting because
                // parenting would change Rigidbody hierarchy semantics and this component
                // already owns the ship's physics state.
                Vector3 parkedTarget = _parkingPoint.TransformPoint(_parkingLocalPosition);
                _rigidbody.MovePosition(parkedTarget);
            }
            else
            {
                // No route and no planet-relative park: maintain/trail the player.
                FollowPlayer();
            }
            return;
        }

        // Planet-relative destinations are recomputed every FixedUpdate because the
        // planet transform can move or rotate while the route is in progress.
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

        // This is a proximity/zone detector, not a solid collider.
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
        // Entering the trigger cancels a prior close-to-player route and explicitly
        // clears planet parking state. The next FixedUpdate will follow the player.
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
        // Leaving only starts closing behavior while idle. An active route should retain
        // control until it reaches its destination, rather than being overridden here.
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
        // Player-follow is the fallback state when no active route or parked destination
        // exists. The ship backs up, stops, or accelerates based on its distance/zone
        // state rather than moving in a straight kinematic line every frame.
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

    /// <summary>
    /// Applies one physics-step of linear acceleration, braking, and angular turning.
    /// It returns only a proposed position; callers decide whether to commit it with
    /// Rigidbody.MovePosition. Sharply misaligned targets blend toward the ship's
    /// forward direction to avoid a single frame choosing an unnatural sideways move.
    /// </summary>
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
        // This mode overrides normal player control rather than asking the normal
        // movement system to accelerate. The original enabled/kinematic flags are
        // retained so EndHyperspaceTravel can restore the caller's setup.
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
        // Place the player exactly at that boundary, on whichever side of the ship
        // the player approached from, then restore normal player control.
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

        // Brake only when the remaining approach distance matches the computed
        // stopping distance. Otherwise the speed is raised back toward hyperspaceSpeed.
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
        // CompleteTravel is the only method that should transition a route to parked.
        // Resetting kinematic speeds prevents residual acceleration from leaking into
        // player-follow or hyperspace behavior.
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
        // Reset public and internal route state first, then initialize diagnostics and
        // notify the rest of the game. The route's destination is read on every frame
        // rather than copied once, because planet-relative routes remain live.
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
        // Used when a configured planet is destroyed or movement is otherwise invalid.
        // Clearing both route modes is intentional: no stale planet or fixed target may
        // be reused after this state transition.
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
        // "Kinematic" here means local state for the scripted Rigidbody; it does not
        // mean resetting Rigidbody.isKinematic, which remains true for this ship.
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