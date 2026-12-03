using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts.Enemy
{
    [CreateAssetMenu(fileName = "LevelEnemies", menuName = "Scriptable Objects/Level Enemies", order = 0)]
    public class LevelEnemies : ScriptableObject
    {
        [SerializeField] private string _levelName = "Default Level"; 
        public List<GameObject> enemyPrefabs = new List<GameObject>();
    }
}