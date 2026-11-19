using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private CanvasGroup _status;
    [SerializeField] private Transform _slotContainer;
    [SerializeField] private InventorySlotUI _slotPrefab;

    private readonly List<InventorySlotUI> _slots = new();
    private Inventory _inventory;

    public bool IsOpen { get; private set; }

    public void InitializeInventoryUI(Inventory inventory) => _inventory = inventory;

    public void SetOpen(bool open)
    {
        IsOpen = open;
        _status.alpha = open ? 1f : 0f;
        _status.interactable = open;
        _status.blocksRaycasts = open;
    }

    public void Refresh()
    {
        int i = 0;

        foreach (var (item, amount) in _inventory.Items)
        {
            if (i >= _slots.Count)
                _slots.Add(Instantiate(_slotPrefab, _slotContainer));

            _slots[i].gameObject.SetActive(true);
            _slots[i].Set(item, amount);
            i++;
        }
    }
}