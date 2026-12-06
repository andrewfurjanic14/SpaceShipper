using System;
using UnityEngine;

namespace SpaceShippers.Scripts.Enemy
{
    [RequireComponent(typeof(EnemyMovement))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Shooter))]
    [RequireComponent(typeof(MiniMapTarget))]
    public class StateMachine : MonoBehaviour
    {
        [SerializeField] private LayerMask targetMask;
        [SerializeField] private ItemTable _debrisTable;
        [SerializeField] private float _debrisHealth = 50f;
        [SerializeField] private EnemyState _behavior;
        [SerializeField] private float _acceptedAgressionLevel = 0.5f; // The minimum aggression level required to fire the weapon
        [SerializeField] private float _acceptedFireAngle = 10f; // The maximum angle difference between the enemy's forward direction and the target position to fire the weapon
        
        private MiniMapTarget _miniMapTarget;
        private EnemyMovement controller = null;
        
        private Health health = null; 
        private bool isDebris = false;
        private Shooter shooter = null;
        
        private GameManager _gameManager;
        
        private void Awake()
        {
            controller = GetComponent<EnemyMovement>();
            health = GetComponent<Health>();
            shooter = GetComponent<Shooter>();
            health.Died += KillMe;
            _miniMapTarget = GetComponent<MiniMapTarget>();
            _miniMapTarget.targetType = MiniMapTarget.TargetType.Enemy;
            _gameManager = FindAnyObjectByType<GameManager>();
        }

        private void Start()
        {
            
        }

        private void Update()
        {
            if (health == null || health.IsDead || _gameManager == null || _gameManager.GamePaused)
            {
                return;
            }

            if (isDebris) return; 
            
            var deltaTime = Time.deltaTime;

            var package = _behavior.TickState(transform);
            
            if (package.transitionToNextState)
            {
                _behavior = package.nextState ? package.nextState : _behavior;
            }

            if (!package.targetFound)
            {
                if (_behavior.allowMovement)
                {
                    controller.Patrol(deltaTime);
                }
                else
                {
                    controller.Idle(deltaTime);
                }
            }
            else
            {
                controller.MoveTowards(package.targetPosition, deltaTime);
                TryFireWeapon(_behavior.stateWeapon, package.targetPosition, package.responseLevel); 
            }
        }
        
        private void KillMe()
        {
            if (health != null)
            {
                health.Died -= KillMe;
                health.ScoreGivenOnDeath = 10f; // Set the score given on debris death to 10
            }

            isDebris = true;
            
            gameObject.layer = LayerMask.NameToLayer("Debris");
            if (_debrisTable != null && health != null)
            {
                var r = gameObject.AddComponent<ResourceNode>();
                r._itemTable = _debrisTable;
                health.Revive(_debrisHealth);
                _miniMapTarget.targetType = MiniMapTarget.TargetType.Debris;
            }

            enabled = false; 
        }

        private void TryFireWeapon(Weapon weapon, Vector3 targetPosition, float responseLevel)
        {
            if (weapon == null) return; 
            
            shooter._defaultWeapon = weapon;

            if (Vector3.Angle(transform.forward, targetPosition - transform.position) < _acceptedFireAngle &&
                responseLevel >= _acceptedAgressionLevel) shooter.TryFire();
        }
    }
}