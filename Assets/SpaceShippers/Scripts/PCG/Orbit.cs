using System;
using UnityEditor;
using UnityEngine;
using SpaceShippers.Scripts;

namespace SpaceShippers.Scripts.PCG
{
    public class Orbit : MonoBehaviour
    {
        [Header("Orbital Mechanics")]
        public float moveSpeed = 8f;
        public Vector3 orbitAxis = Vector3.up;
        public LayerMask orbitalMask;

        [Header("Look Update Settings")]
        [SerializeField] private float turnSpeed = 5f;

        [Header("Moon Self-Rotation")]
        [Tooltip("If true, the same side of the moon will always face the planet (like Earth's Moon).")]
        public bool tidallyLocked = true;
        
        [Tooltip("Only works if Tidally Locked is false. Lets the moon spin on its own axis.")]
        [SerializeField] private bool customMoonSpin = false;
        [SerializeField] private Vector3 moonSpinAxis = Vector3.up;
        [SerializeField] private float moonSpinSpeed = 30f;

        private const uint refreshInterval = 100;
        private uint refreshCount = 0;

        private float planetRadius = 5f;
        
        private GameManager _gameManager;
        private GPauseState _pauseState;
        
        [SerializeField]
        private GameObject _currentlyOrbiting;

        public GameObject CurrentlyOrbiting
        {
            get => _currentlyOrbiting;
            set
            {
                _currentlyOrbiting = value; 
                if (value != null)
                {
                    InitOrbit();
                    InitializeAngle();
                }
            }
        }

        private Rigidbody rb;

        private float currentAngle = 0f;
        private float targetDistance = 10f;
        private Quaternion targetRotation;
        private float moonSelfSpinAngle = 0f;
        [SerializeField] private float mass = 1.0f; 

        private void Awake()
        {
            InitializeRigidbody();
            _gameManager = FindAnyObjectByType<GameManager>();
            if (_gameManager != null)
            {
                _gameManager.PauseGameEvent += OnPause;
                _gameManager.ResumeGameEvent += OnResume;
            }
        }

        private void OnPause()
        {
            _pauseState._speed = rb != null ? rb.linearVelocity : Vector3.zero;
            _pauseState._angularVelocity = rb != null ? rb.angularVelocity : Vector3.zero;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
        
        private void OnResume()
        {
            if (rb != null)
            {
                rb.linearVelocity = _pauseState._speed;
                rb.angularVelocity = _pauseState._angularVelocity;
            }
        }

        private void InitializeRigidbody()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
                if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
                rb.useGravity = false;
            }
        }

        private void OnValidate()
        {
            CurrentlyOrbiting = _currentlyOrbiting;
        }

        private void Start()
        {
            InitializeRigidbody();
            if (CurrentlyOrbiting == null) FindNearestOrbitableObject();
            else 
            {
                InitOrbit();
                InitializeAngle();
            }
        }

        private void FixedUpdate()
        {
            if (_gameManager.GamePaused) return;
            
            InitializeRigidbody();

            if (refreshCount == 0)
            {
                refreshCount = refreshInterval;
                if (CurrentlyOrbiting == null)
                {
                    FindNearestOrbitableObject();
                    if (CurrentlyOrbiting == null) return;
                }
            }
            else
            {
                refreshCount--;
            }

            if (CurrentlyOrbiting == null) return;

            // Advance the orbit loop path angle
            float angularVelocity = (targetDistance > 0.001f) ? (moveSpeed / targetDistance) : 0f;
            currentAngle += angularVelocity * Time.fixedDeltaTime;

            // Compute path position coordinates using a consistent orthonormal basis
            Vector3 planetCenter = CurrentlyOrbiting.transform.position;
            Vector3 normAxis = orbitAxis.normalized;
            
            Vector3 planeRight = Vector3.Cross(normAxis, Vector3.up);
            if (planeRight.sqrMagnitude < 0.001f) planeRight = Vector3.Cross(normAxis, Vector3.forward);
            planeRight.Normalize();
            
            // Fixed: Correct cross-product order matching SignedAngle's right-hand rule (Axis x Right)
            Vector3 planeForward = Vector3.Cross(normAxis, planeRight).normalized;

            Vector3 orbitalOffset = (planeRight * Mathf.Cos(currentAngle) + planeForward * Mathf.Sin(currentAngle)) * targetDistance;
            Vector3 desiredPosition = planetCenter + orbitalOffset;

            if (rb != null)
            {
                rb.MovePosition(desiredPosition);

                // Keep velocity vectors matched up
                Vector3 tangentDirection = (-planeRight * Mathf.Sin(currentAngle) + planeForward * Mathf.Cos(currentAngle)).normalized;
                rb.linearVelocity = tangentDirection * moveSpeed;

                // Calculate core directional face targets
                Vector3 surfaceNormal = (desiredPosition - planetCenter).normalized;

                if (tidallyLocked)
                {
                    targetRotation = Quaternion.LookRotation(tangentDirection, surfaceNormal);
                }
                else if (customMoonSpin)
                {
                    moonSelfSpinAngle += moonSpinSpeed * Time.fixedDeltaTime;
                    
                    Quaternion baseTrackLook = Quaternion.LookRotation(tangentDirection, surfaceNormal);
                    Quaternion internalSpin = Quaternion.AngleAxis(moonSelfSpinAngle, moonSpinAxis.normalized);
                    
                    targetRotation = baseTrackLook * internalSpin;
                }
                else
                {
                    targetRotation = Quaternion.LookRotation(tangentDirection, Vector3.up);
                }
            }
        }

        private void Update()
        {
            if (_gameManager.GamePaused || CurrentlyOrbiting == null || rb == null) return;

            rb.MoveRotation(Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime));
        }

        private void InitOrbit()
        {
            if (CurrentlyOrbiting != null)
            {
                InitializeRigidbody();

                // Capture current distance seamlessly as our target orbit radius from the new parent
                targetDistance = Vector3.Distance(transform.position, CurrentlyOrbiting.transform.position);

                if (rb != null)
                {
                    float currentSpeed = rb.linearVelocity.magnitude;
                    if (currentSpeed > 0.1f)
                    {
                        moveSpeed = Mathf.Lerp(moveSpeed, currentSpeed, 0.5f);
                    }
                }

                var sph = CurrentlyOrbiting.GetComponent<SphereGen>();
                if (sph != null)
                {
                    planetRadius = sph.radius;
                }
                else
                {
                    if (Physics.Raycast(transform.position, (CurrentlyOrbiting.transform.position - transform.position).normalized, out RaycastHit hit, 1000f))
                    {
                        planetRadius = Mathf.Max(0.1f, (transform.position - CurrentlyOrbiting.transform.position).magnitude - hit.distance);
                    }
                }
                
                var health = CurrentlyOrbiting.GetComponent<Health>();
                if (health != null)
                {
                    health.Died += HandleTargetDeath;
                }
            }
        }

        /// <summary>
        /// Handles the event when the currently orbiting target dies.
        /// It unsubscribes from the Died event and sets CurrentlyOrbiting
        /// to null to stop orbiting the destroyed object.
        /// </summary>
        private void HandleTargetDeath()
        {
            if (CurrentlyOrbiting != null)
            {
                var health = CurrentlyOrbiting.GetComponent<Health>();
                if (health != null)
                {
                    health.Died -= HandleTargetDeath;
                }
            }
            CurrentlyOrbiting = null;
        }

        /// <summary>
        /// Finds the nearest object that can be orbited within a certain range and
        /// sets it as the CurrentlyOrbiting target.
        /// </summary>
        private void FindNearestOrbitableObject()
        {
            var results = new Collider[100];
            var size = Physics.OverlapSphereNonAlloc(transform.position, 10000f, results, orbitalMask);
            if (size == 0) return;

            GameObject nearest = null;
            var minDistance = float.MaxValue;

            foreach (var c in results)
            {
                if (c == null) continue;
                if (c.gameObject == gameObject) continue; 
                var orbitComponent = c.GetComponent<Orbit>();
                if (orbitComponent != null && orbitComponent.mass <= 2f * mass) continue; 
                
                var distance = Vector3.Distance(transform.position, c.transform.position);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearest = c.gameObject;
                }
            }

            CurrentlyOrbiting = nearest;
        }

        /// <summary>
        /// Calculates the initial angle of the orbit based on the current position relative to the orbiting object.
        /// This ensures that the orbit starts at the correct position and orientation.
        /// The angle is calculated in radians and stored in the currentAngle variable. (this is a little buggy, though it
        /// works for most cases and doesn't warrant too much further complexity for now. It can be improved later if needed.)
        /// </summary>
        private void InitializeAngle()
        {
            if (CurrentlyOrbiting == null) return;

            Vector3 radialVector = transform.position - CurrentlyOrbiting.transform.position;
            Vector3 perpendicularPlaneVector = Vector3.ProjectOnPlane(radialVector, orbitAxis.normalized).normalized;
            
            Vector3 referenceDir = Vector3.Cross(orbitAxis.normalized, Vector3.up);
            if (referenceDir.sqrMagnitude < 0.001f) referenceDir = Vector3.Cross(orbitAxis.normalized, Vector3.forward);
            referenceDir.Normalize();

            currentAngle = Vector3.SignedAngle(referenceDir, perpendicularPlaneVector, orbitAxis.normalized) * Mathf.Deg2Rad;
        }
    }
}