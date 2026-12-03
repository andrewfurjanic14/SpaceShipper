using UnityEngine;

namespace SpaceShippers.Scripts.PCG
{
    public class PlanetMiningProfile : MonoBehaviour
    {
        [Header("Mining Loot")]
        [Tooltip("High-value resources found in asteroids orbiting this planet.")]
        public ItemTable highValueItemTable;

        [Header("Optional Field Overrides")]
        public bool overrideBeltSettings = false;
        public float minOrbitOffsetFromSurface = 12f;
        public float beltThickness = 25f;
        public int asteroidCount = 120;
    }
}