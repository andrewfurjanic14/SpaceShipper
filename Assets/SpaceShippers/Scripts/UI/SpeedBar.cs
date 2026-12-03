using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceShippers.Scripts.UI
{
    public class SpeedBar : MonoBehaviour
    {
        [SerializeField] private PlayerMovement _movement;
        private GameManager _gameManager;
        [SerializeField] private Slider _slider;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Image _fillImage;

        private void Awake()
        {
            _gameManager = FindAnyObjectByType<GameManager>();
        }

        private void Start()
        {
            _movement = _gameManager.player.GetComponent<PlayerMovement>();
            
        }
        
        private void Update()
        {
            if (_movement == null || _gameManager.GamePaused) return;
            SetSpeed();
        }

        private void SetSpeed()
        {
            var maxSpeed = _movement._maxMoveSpeed;
            var currentSpeed = _movement._currentSpeed;
            var isDashing = _movement.IsDashing;
            
            if (_slider == null || _label == null || _fillImage == null) return;

            if (isDashing)
            {
                _slider.value = _slider.maxValue;
                _fillImage.color = Color.cyan;
                _label.text = $"DASHING!";
                return; 
            }

            _fillImage.color = Color.orange;
            _slider.maxValue = 2 * maxSpeed;
            _slider.value = currentSpeed + maxSpeed;
            _slider.minValue = 0;
            var percent = (currentSpeed / maxSpeed) * 100;
            _label.text = $"{percent:0}%";
        }
    }
}