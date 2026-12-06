using System;
using Unity.VisualScripting;
using UnityEngine;

public class Craftable : ScriptableObject
{
    public Item Item;
    public Cost[] Recipe;
    public int StartLevel = 0;
    public int MaxLevel = 1;
    public string Description;

    public string LevelString(int level)
    {
        if (level == 0) 
            return "BP";
        else if (level == MaxLevel) 
            return "MAX";
        else
            return $"level\n{level}";
    } 
}

[Serializable]
public struct Cost
{
    public Item Item;
    public int Amount;
    public uint additionalCostPerLevel;
}
