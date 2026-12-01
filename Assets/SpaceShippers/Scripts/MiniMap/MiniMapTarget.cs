using UnityEngine;

public class MiniMapTarget : MonoBehaviour
{
    public enum TargetType
    {
        Enemy,
        Planet
    }

    public TargetType targetType;
}
