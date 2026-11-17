using System;
using UnityEngine;

[CreateAssetMenu(fileName = "Craftable", menuName = "Scriptable Objects/Craftable")]
public class Craftable : ScriptableObject
{
    public Item Item;
    public Cost[] Recipe;
    public string Description;
}

[Serializable]
public struct Cost
{
    public Item Item;
    public int Amount;
}
