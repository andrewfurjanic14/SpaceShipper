using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceShippers.Scripts.Player
{
    public class MultiEnemyTargetingHUD : MonoBehaviour
    {
        private class TargetBox
        {
            public RectTransform rectTransform;
            public GameObject _gameObject;
            public UnityEngine.UI.Image image; 
        }
    
        [Header("References")]
        public Camera mainCamera;
        public GameObject targetingBoxPrefab; // A UI Panel/Image prefab for the bounding box
        public Transform uiCanvasTransform;   // The Canvas transform where boxes will be spawned
        public LayerMask enemyLayer;

        [Header("Settings")]
        [Range(0.05f, 0.5f)]
        public float centerZoneRatio = 0.15f; 
        public float maxCheckDistance = 100f;
        public Color FullHealthColor = Color.green;
        public Color NearDeathColor = Color.red;

        // Pool or active list of spawned UI boxes
        private List<TargetBox> activeBoxes = new List<TargetBox>();
        private Queue<TargetBox> boxPool = new Queue<TargetBox>();
        
        private GameManager _gameManager;

        private void Awake()
        {
            _gameManager = FindAnyObjectByType<GameManager>();
        }

        void Start()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;
        }

        void Update()
        {
            if (_gameManager != null && _gameManager.GamePaused)
            {
                ClearScreen();
                return;
            }
            UpdateTargetingBoxes();
        }
        
        private void ClearScreen()
        {
            foreach (var box in activeBoxes)
            {
                box.rectTransform.gameObject.SetActive(false);
                boxPool.Enqueue(box);
            }
            activeBoxes.Clear();
        }

        void UpdateTargetingBoxes()
        {
            // 1. Return all active boxes to the pool
            ClearScreen();

            // 2. Find all enemies in range
            Collider[] colliders = Physics.OverlapSphere(mainCamera.transform.position, maxCheckDistance, enemyLayer);

            foreach (Collider col in colliders)
            {
                Vector3 screenPoint = mainCamera.WorldToScreenPoint(col.transform.position);

                // Check if enemy is in front of the camera
                if (screenPoint.z > 0)
                {
                    float normX = (screenPoint.x / Screen.width) - 0.5f;
                    float normY = (screenPoint.y / Screen.height) - 0.5f;

                    // Check if the enemy is within the center 30% zone
                    if (Mathf.Abs(normX) <= centerZoneRatio && Mathf.Abs(normY) <= centerZoneRatio)
                    {
                        // Get a box from the pool or instantiate a new one if empty
                        var box = GetOrCreateBox();
                    
                        box._gameObject.SetActive(true);
                        box.rectTransform.position = screenPoint;

                        if (box.image != null)
                        {
                            var health = col.gameObject.GetComponent<Health>();
                            if (health != null)
                            {
                                box.image.color = Color.Lerp(FullHealthColor, NearDeathColor, 1f - health.Current / health.Max);
                            }
                        } else Debug.LogWarning("TargetBox image component is null.");

                        activeBoxes.Add(box);
                    }
                }
            }
        }

        TargetBox GetOrCreateBox()
        {
            if (boxPool.Count > 0)
            {
                return boxPool.Dequeue();
            }
            else
            {
                TargetBox newBox = new();
            
                // Instantiate a new UI box if the pool is empty
                newBox._gameObject = Instantiate(targetingBoxPrefab, uiCanvasTransform);
            
                newBox.rectTransform = newBox._gameObject.GetComponent<RectTransform>();
                newBox.image = newBox._gameObject.GetComponent<Image>();
            
                return newBox;
            }
        }
    }
}