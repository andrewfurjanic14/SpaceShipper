using SpaceShippers.Scripts;
using UnityEngine;


[RequireComponent(typeof(BarUI))]
public class CargoShipHealthBar : MonoBehaviour
{
    [SerializeField] private Health _health;

    private BarUI _barUI;

    private void Awake() => _barUI = GetComponent<BarUI>();

    private void Start()
    {
        if (_health == null)
            _health = FindCargoShipHealth();

        if (_health == null)
        {
            Debug.LogWarning("CargoShipHealthBar couldn't find the cargo ship's Health.", this);
            return;
        }

        _health.Changed += _barUI.Set;
        _barUI.Set(_health.Current, _health.Max);
    }

    private void OnDestroy()
    {
        if (_health != null)
            _health.Changed -= _barUI.Set;
    }

    private static Health FindCargoShipHealth()
    {
        var gameManager = FindAnyObjectByType<GameManager>();
        if (gameManager != null && gameManager.CargoShip != null)
        {
            var health = gameManager.CargoShip.GetComponent<Health>();
            if (health != null) return health;
        }

        var go = GameObject.Find("cargoship");
        return go != null ? go.GetComponent<Health>() : null;
    }
}