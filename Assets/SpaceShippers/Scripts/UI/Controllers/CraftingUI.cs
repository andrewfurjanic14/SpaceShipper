using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
[RequireComponent(typeof(CraftingInventory))]
public class CraftingUI : MonoBehaviour
{
    [SerializeField] private CanvasGroup _status;
    [SerializeField] private CraftingCategory[] _categories;
    [SerializeField] private CraftableSlotUI _craftableSlotPrefab;

    [Header("Detail")]
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _description;
    [SerializeField] private Transform _requirementsContainer;
    [SerializeField] private RequirementSlotUI _requirementSlotPrefab;
    [SerializeField] private Button _acceptButton;

    private int _selectedTab;
    private CraftableSlotUI _selectedCraftableSlot;

    private Inventory _srcInventory;
    private CraftingInventory _dstInventory;

    public List<CraftableSlotUI> CraftableSlots { get; private set; } = new(); // From every category
    public List<RequirementSlotUI> RequirementSlots { get; private set; } = new(); // Only current craftable
    public bool IsOpen { get; private set; }

    public event Action<Craftable, int> Crafted;

    public void Initialize(Inventory inventory)
    {
        _srcInventory = inventory;
        ShowDetails(CraftableSlots[0]);
    } 

    private void Awake()
    {
        _dstInventory = GetComponent<CraftingInventory>();
        _acceptButton.onClick.AddListener(OnAcceptPressed);

        for (int i = 0; i < _categories.Length; i++)
        {
            // Register Tab Toggle events
            int index = i;
            _categories[i].Tab.onValueChanged.AddListener(on =>
            {
                if (on)
                    SetTab(index);
            });

            // Set up craftables
            foreach (var craftable in _categories[i].Craftables)
            {
                _dstInventory.Add(craftable);

                var slot = Instantiate(_craftableSlotPrefab, _categories[i].Page.transform);
                CraftableSlots.Add(slot);
                slot.Set(craftable);
                slot.Selected += ShowDetails;
            }
        }
    }

    public void SetOpen(bool open)
    {
        IsOpen = open;
        _status.alpha = open ? 1f : 0f;
        _status.interactable = open;
        _status.blocksRaycasts = open;
    }

    /// <summary>
    /// Refreshes the affordability of craftable and requirement slots based on the inventory parameter
    /// </summary>
    public void Refresh()
    {
        foreach (var craftSlot in CraftableSlots)
        {
            craftSlot.SetAffordable(_srcInventory.CanAfford(craftSlot.Craftable));
        }
        foreach (var reqSlot in RequirementSlots)
        {
            reqSlot.SetAffordable(_srcInventory.CanAfford(reqSlot.Item, reqSlot.Amount));
        }
    }

    public void NextTab() => SelectTabToggle((_selectedTab + 1) % _categories.Length);
    public void PreviousTab() => SelectTabToggle((_selectedTab - 1 + _categories.Length) % _categories.Length);

    // Turns the toggle on triggering onValueChanged, which calls SetTab
    private void SelectTabToggle(int index) => _categories[index].Tab.isOn = true;

    private void SetTab(int tab)
    {
        if (tab == _selectedTab) return;

        _categories[_selectedTab].Page.SetActive(false);
        _categories[tab].Page.SetActive(true);
        _selectedTab = tab;
    }

    private void ShowDetails(CraftableSlotUI craftableSlot)
    {
        // if (craftableSlot == _selectedCraftableSlot) return;

        // Visual toggle indicator (color shift)
        if (_selectedCraftableSlot != null)
            _selectedCraftableSlot.TogglePressedColor(false);
        craftableSlot.TogglePressedColor(true);

        // Swap details text
        _title.text = craftableSlot.Craftable.Item.Name;
        _description.text = craftableSlot.Craftable.Description;

        // Replace requirements
        RequirementSlots.Clear();
        foreach (Transform child in _requirementsContainer)
        {
            Destroy(child.gameObject);
        }
        foreach (Cost cost in craftableSlot.Craftable.Recipe)
        {
            var value = cost.Amount +
                (int)(cost.additionalCostPerLevel * (_dstInventory.GetLevel(craftableSlot.Craftable)));
            if (value <= 0) continue;
            var req = Instantiate(_requirementSlotPrefab, _requirementsContainer);
            req.Set(cost.Item, value);
            RequirementSlots.Add(req);
        }

        _selectedCraftableSlot = craftableSlot;
        Refresh();
    }

    private void OnAcceptPressed()
    {
        if (_selectedCraftableSlot == null || !_selectedCraftableSlot.IsAffordable) return;

        var craftable = _selectedCraftableSlot.Craftable;
        if (_dstInventory.TryCraft(_selectedCraftableSlot.Craftable, _srcInventory))
        {
            int level = _dstInventory.Levels[craftable];
            _selectedCraftableSlot.SetLevel(level);
            Crafted?.Invoke(_selectedCraftableSlot.Craftable, level);
        }
        
        ShowDetails(_selectedCraftableSlot);
    }
}


