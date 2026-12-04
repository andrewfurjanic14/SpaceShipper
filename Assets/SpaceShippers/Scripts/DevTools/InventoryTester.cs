using UnityEngine;

public class InventoryDebugger : MonoBehaviour
{
    [SerializeField] private Inventory _inventory;
    [SerializeField] private Item _item;
    [SerializeField] private int _amount = 1;
    [SerializeField] private Item[] _filler;

    [ContextMenu("Add Item")]
    private void AddItem()
    {
        _inventory.Add(_item, _amount);
    }

    [ContextMenu("Remove Item")]
    private void RemoveItem()
    {
        _inventory.TryRemove(_item, _amount);
    }

    [ContextMenu("Fill 100")]
    private void Fill100()
    {
        foreach (Item item in _filler)
        {
            _inventory.Add(item, 100);
        }
    }
}