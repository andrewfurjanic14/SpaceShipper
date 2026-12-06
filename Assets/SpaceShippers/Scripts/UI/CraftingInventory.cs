using System.Collections;
using System.Collections.Generic;
using SpaceShippers.Scripts;
using UnityEngine;
using UnityEngine.Rendering;

public class CraftingInventory : MonoBehaviour
{
    public Dictionary<Craftable, int> Levels { get; } = new();

    private GameManager _gameManager;

    private void Awake()
    {
        _gameManager = FindAnyObjectByType<GameManager>();
        _gameManager.CraftingInventory = this; 
    }

    public int GetLevel(Craftable craftable) {
        return Levels.TryGetValue(craftable, out var lvl) ? lvl : craftable.StartLevel;
    }

    public string LevelString(Craftable craftable)
    {
        var lvl = GetLevel(craftable);
        return craftable.LevelString(lvl);
    } 

    /// <summary>
    /// Assumes <paramref name="src"/> can afford the recipe.
    /// Removes the recipe's items from <paramref name="src"/>, then increments level.
    /// Returns false if level is already max.
    /// </summary>
    public bool TryCraft(Craftable craftable, Inventory src)
    {
        var lvl = GetLevel(craftable);
        if (lvl == craftable.MaxLevel) return false;

        foreach (Cost cost in craftable.Recipe)
        {
            src.TryRemove(cost.Item, cost.Amount + (int)(lvl * cost.additionalCostPerLevel));
        }

        Levels[craftable] = GetLevel(craftable) + 1;

        return true;
    }

    public void Add(Craftable craftable)
    {
        if (craftable == null)
        {
            Debug.LogError("Tried to add a null Craftable.", this);
            return;
        }
        Levels[craftable] = craftable.StartLevel;
    }
}
