using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts
{
    public class SaveBehaviour : MonoBehaviour
    {
        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }
        
        private Dictionary<uint, SaveBehaviour> _saveHandles = new Dictionary<uint, SaveBehaviour>();

        private void Start()
        {
            
        }
    }
}