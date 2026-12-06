using System;
using System.Collections.Generic;
using SpaceShippers.Scripts;
using UnityEngine;

public class Inventory : MonoBehaviour
{
    private readonly Dictionary<Item, int> _items = new();
    public Dictionary<Item, int> Items => _items;
    public event Action Changed;
    
    private GameManager _gameManager;
    
    private void Awake()
    {
        _items.Clear();
        _gameManager = FindAnyObjectByType<GameManager>();
    }

    public void Add(Item item, int amount)
    {
        if (item == null || amount <= 0) return;

        _items.TryGetValue(item, out int current);
        _items[item] = current + amount;
        Changed?.Invoke();

        Debug.Log($"+{amount} {item}");
        _gameManager.Log($"+{amount} {item}");
    }

    public bool TryRemove(Item item, int amount)
    {
        if (item == null || !_items.TryGetValue(item, out int current) || amount > current) 
            return false;

        _items[item] = current - amount;
        Changed?.Invoke();
        
        Debug.Log($"-{amount} {item}");
        _gameManager.Log($"-{amount} {item}");
        return true;
    }

    public bool CanAfford(Cost[] recipe)
    {
        foreach (Cost cost in recipe)
        {
            if (!_items.TryGetValue(cost.Item, out int amount) || amount < cost.Amount)
                return false;
        }
        return true;
    }

    public bool CanAfford(Item item, int cost) {

        return _items.TryGetValue(item, out var amount) && amount >= cost;
    }
}
