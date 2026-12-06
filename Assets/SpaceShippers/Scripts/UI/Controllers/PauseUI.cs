using UnityEngine;

namespace SpaceShippers.Scripts.UI.Controllers
{
    public class PauseUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup pauseGroup;
        private GameManager _gameManager;
        
        private void Awake()
        {
            _gameManager = FindAnyObjectByType<GameManager>();
            _gameManager.PauseUI = this; 
            pauseGroup.alpha = 0;
        }

        public void Toggle()
        {
            pauseGroup.alpha = _gameManager.GamePaused ? 0 : 1;
        }
    }
}