using UnityEngine;

public class MiniMapTarget : MonoBehaviour
{
    public enum TargetType
    {
        Enemy,
        Planet, 
        Debris, 
        Asteroid,
    }

    public TargetType targetType;
}
