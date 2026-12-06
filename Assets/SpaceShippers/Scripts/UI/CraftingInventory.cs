using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class CraftingInventory : MonoBehaviour
{
    public Dictionary<Craftable, int> Levels { get; } = new();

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
        if (GetLevel(craftable) == craftable.MaxLevel) return false;

        foreach (Cost cost in craftable.Recipe)
        {
            src.TryRemove(cost.Item, cost.Amount);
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
