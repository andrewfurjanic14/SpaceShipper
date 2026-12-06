using SpaceShippers.Scripts;
using UnityEngine;
using UnityEngine.UI;

public class Speedometer : MonoBehaviour
{
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private Rigidbody _ship;
    [SerializeField] private Transform _needle;

    [SerializeField] private Image _leftShader;
    [SerializeField] private Image _rightShader;

    [SerializeField, Range(0f, 1f)] float _maxShade = 0.5f; 
    [SerializeField] float _maxAngle = 180f; 
    [SerializeField] float _smoothing = 20f;
    
    private float _maxSpeed;

    private GameManager _gameManager;

    private float _currentAngle;
    private float _currentShade;

    private void Start()
    {
        _maxSpeed = _playerMovement.MaxSpeed;
        _gameManager = FindAnyObjectByType<GameManager>();
    }

    private void Update()
    {
        if (_gameManager.GamePaused) return;

        // Signed speed for forward and reverse
        float speed = Vector3.Dot(_ship.linearVelocity, _ship.transform.forward);

        float targetAngle;
        float targetShade;

        if (_playerMovement.IsDashing)
        {
            targetAngle = -_maxAngle;
            targetShade = 0f;
        }
        else if (speed >= 0f)
        {
            targetAngle = -Mathf.Clamp01(speed / _maxSpeed) * _maxAngle;
            targetShade = _maxShade - Mathf.Clamp01(speed / _maxSpeed) * _maxShade;
        }
        else
        {
            targetAngle = Mathf.Clamp01(-speed / _maxSpeed) * _maxAngle;
            targetShade = _maxShade - Mathf.Clamp01(-speed / _maxSpeed) * _maxShade;
        }

        _currentAngle = Mathf.Lerp(_currentAngle, targetAngle, Time.deltaTime * _smoothing);
        _currentShade = Mathf.Lerp(_currentShade, targetShade, Time.deltaTime * _smoothing);
        

        _needle.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);
 
        if (targetAngle >= 0)
        {
            Color newColor = _leftShader.color;
            newColor.a = _currentShade;
            _leftShader.color = newColor;
        }
        else
        {
            Color newColor = _rightShader.color;
            newColor.a = _currentShade;
            _rightShader.color = newColor;
        }
    }
}
