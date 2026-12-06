using SpaceShippers.Scripts;
using SpaceShippers.Scripts.PCG;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Input and targeting bridge between the player/aim source and CargoShipMovement.
///
/// This component does not move or park the ship. It owns the hold-to-preview
/// interaction, raycasts forward, recognizes supported planet types, and creates
/// a surface-clear parking point. On release it calls the movement component,
/// which begins the route and later owns all position, speed, stopping, and
/// hyperspace behavior. The Ship Preview therefore separates aiming/UI concerns
/// from route execution.
/// </summary>
public class CargoShipPlanetPreview : MonoBehaviour
{
    // Orange marks an aim with no recognized planet; green means releasing G will launch the ship.
    private static readonly Color PreviewColor = new Color(1f, 0.5f, 0f, 1f);
    private static readonly Color TargetColor = Color.green;

    // The ship receives the selected planet and the parking point computed from the raycast hit.
    [SerializeField] private CargoShipMovement _cargoShip;
    // Optional fallback material; the runtime line normally uses Sprites/Default.
    [SerializeField] private Material _lineMaterial;
    // The preview ray is limited to this distance; the line width is in world units.
    [SerializeField] private float _length = 100f;
    [SerializeField] private float _width = 0.1f;
    // Offset from the surface hit along its normal, preventing the ship from targeting the surface itself.
    [SerializeField] private float _parkingClearance = 2.5f;

    private LineRenderer _line;
    private Material _runtimeLineMaterial;
    // The Transform is passed to CargoShipMovement so the parked ship can follow the planet.
    private Transform _targetPlanet;
    // Store the most recent valid planet hit to derive the surface-relative parking point on release.
    private RaycastHit _targetHit;
    private bool _isPreviewing;
    private GameManager _gameManager;

    private void Start()
    {
        // Keep the hold-to-preview and release-to-launch controls discoverable in play mode.
        Debug.Log("Hold G to preview the cargo-ship route; release G while aiming at a planet to send it there.", this);

        // started means G was pressed and canceled means G was released. Subscribing
        // to both halves of the Input System action is what creates the hold behavior.
        _gameManager.PlayerInputActions.Player.SendCargoShip.started += StartPreview;
        _gameManager.PlayerInputActions.Player.SendCargoShip.canceled += SendCargoShip;
    }
    
    private void StartPreview(InputAction.CallbackContext context)
    {
        // context is intentionally unused: no amount, pulse, or repeated state is
        // needed; pressing the action begins a continuous preview until cancellation.
        _isPreviewing = true;
        _line.enabled = true;
    }
    
    private void SendCargoShip(InputAction.CallbackContext context)
    {
        // Release always ends preview immediately, including when the aim is invalid.
        _isPreviewing = false;
        _line.enabled = false;

        if (_targetPlanet != null)
        {
            // The preview chooses a planet-relative world parking point for this moment.
            // CargoShipMovement immediately converts it to planet-local coordinates,
            // allowing the parked ship to follow subsequent planet movement.
            _cargoShip.MoveToPlanet(
                _targetPlanet,
                _targetHit.point + _targetHit.normal * _parkingClearance);
        }

        // Clear the target so a stale hit cannot be reused on the next preview.
        _targetPlanet = null;
        _targetHit = default(RaycastHit);
    }

    private void Awake()
    {
        // Both preview input and GameManager access go through the shared game manager
        // instance. Null checks prevent a missing preview configuration from raycasting.
        _gameManager = FindAnyObjectByType<GameManager>();
        
        // These references are needed before Update can display a line or issue a movement command.
        if (_cargoShip == null)
        {
            Debug.LogError("Assign the cargo ship movement component to the planet preview.", this);
            enabled = false;
            return;
        }

        // Keep the generated line under this object for hierarchy organization, but render its points in world space.
        GameObject lineObject = new GameObject("Cargo Ship Planet Preview Line");
        lineObject.transform.SetParent(transform, false);

        // LineRenderer preview colors are vertex/tint colors, not surface-lit colors.
        // Creating the runtime material from Sprites/Default avoids the green Lit
        // material tint and avoids an opaque/lighting/shadow response making the
        // line appear gray. Keep _lineMaterial as an optional serialized fallback.
        Shader lineShader = Shader.Find("Sprites/Default");
        if (lineShader == null)
            lineShader = Shader.Find("UI/Default");
        if (lineShader == null)
            lineShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (lineShader == null)
            lineShader = Shader.Find("Unlit/Color");

        if (lineShader != null)
            _runtimeLineMaterial = new Material(lineShader);
        else if (_lineMaterial != null)
            _runtimeLineMaterial = new Material(_lineMaterial);
        else
        {
            Debug.LogError("No suitable shader or fallback material is available for the cargo ship preview.", this);
            enabled = false;
            return;
        }

        if (_runtimeLineMaterial.HasProperty("_BaseColor"))
            _runtimeLineMaterial.SetColor("_BaseColor", Color.white);
        if (_runtimeLineMaterial.HasProperty("_Color"))
            _runtimeLineMaterial.SetColor("_Color", Color.white);

        _line = lineObject.AddComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.positionCount = 2;
        _line.startWidth = _line.endWidth = _width;
        _line.sharedMaterial = _runtimeLineMaterial;
        _line.startColor = PreviewColor;
        _line.endColor = PreviewColor;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _line.enabled = false;
    }

    private void OnDestroy()
    {
        // Input System callbacks hold references to this component, so remove them
        // before Unity destroys the preview object to prevent stale callbacks.
        if (_gameManager != null && _gameManager.PlayerInputActions != null)
        {
            _gameManager.PlayerInputActions.Player.SendCargoShip.started -= StartPreview;
            _gameManager.PlayerInputActions.Player.SendCargoShip.canceled -= SendCargoShip;
        }

        // Materials created at runtime are not automatically destroyed with their source asset.
        if (_runtimeLineMaterial != null)
            Destroy(_runtimeLineMaterial);
    }

    private void Update()
    {
        // Preview state is evaluated only during Update, while route state and movement
        // are intentionally owned by CargoShipMovement.FixedUpdate. The raycast here
        // uses current transform.forward and therefore tracks the final aim each frame.
        if (!_isPreviewing)
            return;

        UpdatePreviewLine();
    }

    /// <summary>
    /// Casts forward from this object's position, updates the line endpoint, and records
    /// a target only when the hit belongs to a supported planet component.
    /// </summary>
    private void UpdatePreviewLine()
    {
        // Move the ray start slightly forward so it does not begin inside this object's own collider.
        Vector3 origin = transform.position + transform.forward;
        Vector3 direction = transform.forward;
        // If nothing is hit, show the full preview range.
        Vector3 end = origin + direction * _length;

        // Clear the previous selection first so aiming away from a planet cannot reuse a stale target.
        _targetPlanet = null;
        if (Physics.Raycast(origin, direction, out RaycastHit hit, _length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            // The visual line ends at any collider hit, but only recognized planet objects are valid launch targets.
            end = hit.point;
            // Colliders may be on child objects, so search their parent hierarchy for either supported planet type.
            SphereGen generatedPlanet = hit.collider.GetComponentInParent<SphereGen>();
            GravField scenePlanet = hit.collider.GetComponentInParent<GravField>();
            _targetPlanet = generatedPlanet != null
                ? generatedPlanet.transform
                : scenePlanet != null ? scenePlanet.transform : null;
            if (_targetPlanet != null)
            {
                // Preserve the hit point and normal only for a valid target; these define its parking offset.
                _targetHit = hit;
            }
        }

        // Color both ends consistently to communicate whether releasing G will issue a route.
        Color lineColor = _targetPlanet != null ? TargetColor : PreviewColor;
        _line.startColor = lineColor;
        _line.endColor = lineColor;
        _line.SetPosition(0, origin);
        _line.SetPosition(1, end);
    }
}
