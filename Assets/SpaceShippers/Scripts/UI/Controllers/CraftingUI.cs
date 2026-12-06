using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
    [SerializeField] private Button _equipButton;

    private int _selectedTab;
    private CraftableSlotUI _selectedCraftableSlot;

    private Inventory _srcInventory;
    private CraftingInventory _dstInventory;

    public List<CraftableSlotUI> CraftableSlots { get; private set; } = new(); // From every category
    public List<RequirementSlotUI> RequirementSlots { get; private set; } = new(); // Only current craftable
    public bool IsOpen { get; private set; }

    public event Action<Craftable, int> Crafted;
    public event Action <Weapon> WeaponEquiped; 
    
    private int _selectedTabIndex = 0;
    private int _selectedCraftableSlotIndex = 0;

    public void Initialize(Inventory inventory)
    {
        _srcInventory = inventory;
        DisplayDetails(0);
    } 

    private void Awake()
    {
        _dstInventory = GetComponent<CraftingInventory>();
        _acceptButton.onClick.AddListener(OnAcceptPressed);
        // _equipButton.onClick.AddListener(OnEquipPressed);

        for (int i = 0; i < _categories.Length; i++)
        {
            // Register Tab Toggle events
            int index = i;
            _categories[i].Tab.onValueChanged.AddListener(on =>
            {
                if (on)
                    SetTab(index);
            });

            if (i != 0) // Starts with first Tab open
                _categories[i].Page.SetActive(false);

            // Set up craftables
            foreach (var craftable in _categories[i].Craftables)
            {
                _dstInventory.Add(craftable);

                var slot = Instantiate(_craftableSlotPrefab, _categories[i].Page.transform);
                int slotIndex = CraftableSlots.Count;
                CraftableSlots.Add(slot);
                
                slot.Set(craftable);
                slot.Selected += (CraftableSlotUI s) => DisplayDetails(slotIndex);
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

    public void PressAccept()
    {
        EventSystem.current.SetSelectedGameObject(_acceptButton.gameObject); // Visual click effect
        _acceptButton.onClick.Invoke(); 
    } 
    public void PressEquip()
    {
        EventSystem.current.SetSelectedGameObject(_equipButton.gameObject); // Visual click effect
        _equipButton.onClick.Invoke(); 
    } 
    public void NextSlot()
    {
        int start = GetTabStartIndex(_selectedTabIndex);
        int count = _categories[_selectedTabIndex].Craftables.Length;

        if (count == 0) return;

        int localIndex = _selectedCraftableSlotIndex - start;
        DisplayDetails(start + (localIndex + 1) % count);
    }
    public void PreviousSlot()
    {
        int start = GetTabStartIndex(_selectedTabIndex);
        int count = _categories[_selectedTabIndex].Craftables.Length;

        if (count == 0) return;

        int localIndex = _selectedCraftableSlotIndex - start;
        DisplayDetails(start + (localIndex - 1 + count) % count);
    }
    public void NextTab() => SelectTabToggle((_selectedTabIndex + 1) % _categories.Length);
    public void PreviousTab() => SelectTabToggle((_selectedTabIndex - 1 + _categories.Length) % _categories.Length);

    // Turns the toggle on triggering onValueChanged, which calls SetTab
    private void SelectTabToggle(int index) => _categories[index].Tab.isOn = true;

    private void SetTab(int tab)
    {
        // Swap visibility
        if (tab == _selectedTabIndex) return;

        _categories[_selectedTab].Page.SetActive(false);
        _categories[tab].Page.SetActive(true);
        _selectedTabIndex = tab;

        // Select the first slot of the new tab
        int firstSlotIndex = GetTabStartIndex(tab);
        if (_categories[tab].Craftables.Length > 0)
            DisplayDetails(firstSlotIndex);
    }

    private void DisplayDetails(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= CraftableSlots.Count) return;
        _selectedCraftableSlot = CraftableSlots[slotIndex];
        
        CraftableSlotUI newCraftableSlot = CraftableSlots[slotIndex];

        // Visual toggle indicator (color shift)
        if (_selectedCraftableSlot != null)
            _selectedCraftableSlot.TogglePressedColor(false);
        newCraftableSlot.TogglePressedColor(true);

        // Swap details text
        // Special case: Weapon details change per level
        if (newCraftableSlot.Craftable is WeaponCraftable w)
        {
            int level = _dstInventory.Levels[w];

            if (level >= 1 && level < w.MaxLevel)
            {
                var upgrade = w.WeaponUpgrades[level - 1];

                _title.text = upgrade.Name;
                _description.text = upgrade.Description;
            }
            else
            {
                _title.text = w.Item.Name;
                _description.text = w.Description;
            }
        }
        else
        {
            _title.text = newCraftableSlot.Craftable.Item.Name;
            _description.text = newCraftableSlot.Craftable.Description;
        }

        // Replace requirements
        RequirementSlots.Clear();
        foreach (Transform child in _requirementsContainer)
        {
            Destroy(child.gameObject);
        }
        foreach (Cost cost in newCraftableSlot.Craftable.Recipe)
        {
            var value = cost.Amount +
                (int)(cost.additionalCostPerLevel * (_dstInventory.GetLevel(newCraftableSlot.Craftable)));
            if (value <= 0) continue;
            var req = Instantiate(_requirementSlotPrefab, _requirementsContainer);
            req.Set(cost.Item, value);
            RequirementSlots.Add(req);
        }

        _selectedCraftableSlotIndex = slotIndex;
        Refresh();
    }

    private void OnAcceptPressed()
    {
        var craftableSlot = CraftableSlots[_selectedCraftableSlotIndex];

        if (!craftableSlot.IsAffordable) return; // Blocks unaffordable

        var craftable = craftableSlot.Craftable;
        if (_dstInventory.TryCraft(craftable, _srcInventory)) // Blocks at max level cap
        {
            int level = _dstInventory.Levels[craftable];
            _selectedCraftableSlot.SetLevel(level);
            Crafted?.Invoke(_selectedCraftableSlot.Craftable, level);
        }

        DisplayDetails(_selectedCraftableSlotIndex); // Some 
    }

    private void OnEquipPressed()
    {
        var craftable = CraftableSlots[_selectedCraftableSlotIndex].Craftable;

        // Blocks uncrafted blueprints & non-equippables
        if (_dstInventory.Levels[craftable] == 0 
            || craftable is not WeaponCraftable wc) return; 
        
        WeaponEquiped?.Invoke(wc.Weapon);
    }

    private int GetTabStartIndex(int tab)
    {
        int start = 0;

        for (int i = 0; i < tab; i++)
            start += _categories[i].Craftables.Length;

        return start;
    }
}


