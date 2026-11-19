using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;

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

    private int _selectedTab;
    private Craftable _selectedCraftable;
    private Inventory _inventory;

    public List<CraftableSlotUI> CraftableSlots { get; private set; } = new(); // From every category
    public List<RequirementSlotUI> RequirementSlots { get; private set; } = new(); // Only current craftable
    public bool IsOpen { get; private set; }

    public void InitializeCraftingUI(Inventory inventory) => _inventory = inventory;
    private void Awake()
    {
        for (int i = 0; i < _categories.Length; i++)
        {
            // Register SetTab to Unity's Toggle event
            int index = i;
            _categories[i].Tab.onValueChanged.AddListener(isOn =>
            {
                if (isOn)
                    SetTab(index);
            });

            // Set up craftables
            foreach (var craftable in _categories[i].Craftables)
            {
                var slot = Instantiate(_craftableSlotPrefab, _categories[i].Page.transform);
                slot.Set(craftable);
                slot.Selected += ShowDetails;
                CraftableSlots.Add(slot);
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
            craftSlot.SetAffordable(_inventory.CanAfford(craftSlot.Craftable.Recipe));
        }
        foreach (var reqSlot in RequirementSlots)
        {
            reqSlot.SetAffordable(_inventory.CanAfford(reqSlot.Item, reqSlot.Amount));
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

    private void ShowDetails(Craftable craftable)
    {
        if (craftable == _selectedCraftable) return;

        _title.text = craftable.Item.Name;
        _description.text = craftable.Description;

        // Replace requirements
        RequirementSlots.Clear();
        foreach (Transform child in _requirementsContainer)
        {
            Destroy(child.gameObject);
        }
        foreach (Cost cost in craftable.Recipe)
        {
            var req = Instantiate(_requirementSlotPrefab, _requirementsContainer);
            req.Set(cost.Item, cost.Amount);
            RequirementSlots.Add(req);
        }

        _selectedCraftable = craftable;
        Refresh();
    }
}


