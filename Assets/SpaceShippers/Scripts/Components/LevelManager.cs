using System;
using System.Collections.Generic;
using SpaceShippers.Scripts.Enemy;
using UnityEngine;

namespace SpaceShippers.Scripts.Components
{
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
            var triggers = Physics.OverlapSphere(transform.position, ActivationRange, activationLayers);
            Debug.Log($"Found {triggers.Length} triggers in the level.");
            if (triggers.Length > 0) OnLevelActivated?.Invoke(triggers[0].gameObject, this);
        }

        private void OnTriggerEnter(Collider other)
        {
            if ((activationLayers.value & (1 << other.gameObject.layer)) != 0) return;
            if (hasActivated) return;
            hasActivated = true;
            OnLevelActivated?.Invoke(other.gameObject, this);
        }
        
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.chartreuse;
            Gizmos.DrawWireSphere(transform.position, ActivationRange);
        }
    }
}