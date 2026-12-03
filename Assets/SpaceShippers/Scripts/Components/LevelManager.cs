using System;
using System.Collections.Generic;
using SpaceShippers.Scripts.Enemy;
using UnityEngine;

namespace SpaceShippers.Scripts.Components
{
    /// <summary>
    /// Manages the level's difficulty, enemy spawning, and activation based on player proximity.
    /// It uses a SphereCollider as a trigger to detect when the player enters the level's
    /// activation range. When activated, it invokes the OnLevelActivated event, allowing
    /// other components to respond to the level being activated.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class LevelManager : MonoBehaviour
    {
        public float LevelDifficulty = 1.0f;
        public Vector2Int MinMaxEnemyCount = new Vector2Int(5, 10);
        public float ActivationRange = 500f;
        public float WaveTime = 15f;
        public int NumberOfWaves = 3;
        public LevelEnemies LevelEnemyData;
        [SerializeField] private LayerMask activationLayers;
        [SerializeField] private SphereCollider levelTrigger;
        private bool hasActivated = false;

        public event Action<GameObject, LevelManager> OnLevelActivated;

        private void OnEnable()
        {
            if (levelTrigger == null)
                levelTrigger = GetComponent<SphereCollider>();
            levelTrigger.enabled = true;
            levelTrigger.radius = ActivationRange;
        }

        private void Awake()
        {
            if (levelTrigger == null)
                levelTrigger = GetComponent<SphereCollider>();
            levelTrigger.isTrigger = true;
            levelTrigger.radius = ActivationRange;
        }

        private void Start()
        {
            // Check for nearby players or triggers within the activation range
            var triggers = Physics.OverlapSphere(transform.position, ActivationRange, activationLayers);
            Debug.Log($"Found {triggers.Length} triggers in the level.");
            if (triggers.Length > 0) OnLevelActivated?.Invoke(triggers[0].gameObject, this);
        }

        /// <summary>
        /// This method is called when another collider enters the trigger collider attached to this GameObject.
        /// It checks if the other collider's layer is in the activationLayers mask and if the level has not
        /// already been activated. If both conditions are met, it sets hasActivated to true and invokes the
        /// OnLevelActivated event, passing the other GameObject and this LevelManager instance as parameters.
        /// </summary>
        /// <param name="other">The collider that triggered the event.</param>
        private void OnTriggerEnter(Collider other)
        {
            if ((activationLayers.value & (1 << other.gameObject.layer)) != 0) return;
            if (hasActivated) return;
            hasActivated = true;
            OnLevelActivated?.Invoke(other.gameObject, this);
        }
        
        /// <summary>
        /// Draws a wireframe sphere in the Scene view when the GameObject is selected,
        /// representing the activation range of the level.
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.chartreuse;
            Gizmos.DrawWireSphere(transform.position, ActivationRange);
        }
    }
}