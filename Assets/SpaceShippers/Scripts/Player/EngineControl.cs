using System;
using UnityEngine;

namespace SpaceShippers.Scripts.Player
{
    public class EngineControl : MonoBehaviour
    {
        [SerializeField] private ParticleSystem engineParticlesPrefab;
        
        private ParticleSystem _engineParticles;
        private PlayerMovement _playerMovement;
        private GameManager _gameManager;
        private ParticleSystem.EmissionModule _engineEmission;

        private void Awake()
        {
            _gameManager = FindAnyObjectByType<GameManager>();
            _gameManager.PauseGameEvent += Pause;
            _gameManager.ResumeGameEvent += Resume;
        }

        private void Start()
        {
            _playerMovement = _gameManager.PlayerMovement;
            _engineParticles = Instantiate(engineParticlesPrefab, transform.position, Quaternion.LookRotation(-transform.up, transform.forward), transform);
            _engineEmission = _engineParticles.emission;
        }
        
        private void Update()
        {
            if (_gameManager.GamePaused)
            {
                return; 
            }
            
            if (_playerMovement == null || _engineParticles == null) return;

            // Update engine audio pitch and volume based on current speed
            float speedRatio = _playerMovement._currentSpeed / _playerMovement.MaxSpeed;

            // Update particle emission rate based on current speed
            _engineEmission.rateOverTime = Mathf.Lerp(10f, 100f, speedRatio);
        }

        private void Pause()
        {
            _engineEmission.enabled = false;
        }

        private void Resume()
        {
            _engineEmission.enabled = true;
        }
    }
}