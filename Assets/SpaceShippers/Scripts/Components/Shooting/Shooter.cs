using SpaceShippers.Scripts.Player;
using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour, IAimSource
{
    [SerializeField] public Weapon _defaultWeapon;
    [SerializeField] private float _spreadDegrees = 0f;
    public float FireRateMultiplier = 1f;

    [Header("Ship Configs")]
    [SerializeField] private Transform[] _muzzles; 
    [SerializeField] private Transform _ship;
    [SerializeField] private bool _useShipForward = true;

    [Header("Optional: Trajectory Visualization")]
    [SerializeField] private TrajectoryPreview _trajectoryPreview;
    [SerializeField] private TrajectoryStyle _trajectoryStyle;
    [SerializeField] private Energy _energy;

    // Runtime
    public bool IsFiring { get; private set; }
    private WeaponInstance _currWeapon;
    private float _nextFireTime;

    // Set once
    private int _projectileLayer;
    private bool _usesEnergy = true;
    // Audio
    [Header("Audio")]
    [SerializeField] private SoundPlayer soundPlayer;

    // IAimSource Accessors
    public Transform Ship => _ship;
    public Transform[] Muzzles => _muzzles;
    public Quaternion GetAimRotation(Transform muzzle) => 
        _useShipForward ? _ship.rotation : muzzle.rotation;

    private void Awake()
    {
        if (_ship == null)
            _ship = transform.parent != null ? transform.parent : transform;

        if (_muzzles == null || _muzzles.Length == 0)
            _muzzles = new[] { transform };
        
        if (_trajectoryPreview == null)
            _trajectoryPreview = GetComponent<TrajectoryPreview>();

        if (_energy == null)
            _usesEnergy = TryGetComponent(out _energy);

        if (_trajectoryPreview != null)
            _trajectoryPreview.Register(this, _trajectoryStyle);

        if (_currWeapon == null)
            EquipWeapon(new WeaponInstance(_defaultWeapon));
        _projectileLayer = GetProjectileLayer();
    }

    private void OnDestroy()
    {
        if (_trajectoryPreview)
            _trajectoryPreview.Unregister(this);
    }

    public void StartFiring()
    {
        IsFiring = true;
        if (_trajectoryPreview)
            _trajectoryPreview.SetVisible(this, true);
    }

    public void StopFiring()
    {
        IsFiring = false;
        if (_trajectoryPreview)
            _trajectoryPreview.SetVisible(this, false);
    }

    private void Update()
    {
        if (IsFiring) TryFire();
    }

    // Random tilt for one bullet: a random point in a circle, used as yaw (x) and pitch (y)
    private Quaternion GetAimOffset()
    {
        Vector2 r = Random.insideUnitCircle * (_spreadDegrees + _currWeapon.SpreadDegrees);
        return Quaternion.Euler(r.y, r.x, 0f);
    }

    public void TryFire()
    {
        if (Time.time < _nextFireTime || (_usesEnergy && !_energy.TrySpend(_currWeapon.EnergyCost))) return;
            
        _nextFireTime = Time.time + 1f / (_currWeapon.FireRate * FireRateMultiplier);

        foreach (var muzzle in _muzzles)
        {
            if (muzzle == null) continue;

            Quaternion rotation = GetAimRotation(muzzle) * GetAimOffset();

            Projectile p = Instantiate(_currWeapon.ProjectilePrefab, muzzle.position, rotation);
            p.Initialize(_projectileLayer, _currWeapon.Damage, _currWeapon.ProjectileSpeed, _currWeapon.ProjectileLifetime);
        }

        // Audio
        if (soundPlayer != null)
        {
            soundPlayer.PlaySound();
        }
    }

    public void EquipWeapon(WeaponInstance weapon)
    {
        _currWeapon = weapon;
    }

    private int GetProjectileLayer()
    {
        bool isPlayer = _ship.gameObject.layer == LayerMask.NameToLayer("Player");
        string layerName = isPlayer ? "PlayerProjectile" : "EnemyProjectile";
        
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0) // NameToLayer returns -1 on failure
            Debug.LogError($"Layer '{layerName}' doesn't exist.", this);

        return layer;
    }
}