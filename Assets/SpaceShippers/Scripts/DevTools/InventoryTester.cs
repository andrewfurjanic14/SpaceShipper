using UnityEngine;

public class InventoryDebugger : MonoBehaviour
{
    [SerializeField] private Inventory _inventory;
    [SerializeField] private Item _item;
    [SerializeField] private int _amount = 1;

    [ContextMenu("Add Item")]
    private void AddItem()
    {
        _inventory.Add(_item, _amount);
    }

    [ContextMenu("Remove Item")]
    private void RemoveItem()
    {
        _inventory.Remove(_item, _amount);
    }
}