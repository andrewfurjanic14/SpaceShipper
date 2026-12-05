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

    private int _selectedTabIndex;
    private int _selectedCraftableSlotIndex = -1;

    private Inventory _srcInventory;
    private CraftingInventory _dstInventory;

    public List<CraftableSlotUI> CraftableSlots { get; private set; } = new(); // From every category
    public List<RequirementSlotUI> RequirementSlots { get; private set; } = new(); // Only current craftable
    public bool IsOpen { get; private set; }

    public event Action<Craftable, int> Crafted;

    public void Initialize(Inventory inventory)
    {
        Debug.Log("CraftingUI Initialized");
        _srcInventory = inventory;
        SelectSlot(0);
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
            for (int j = 0; j < _categories[i].Craftables.Length; j++)
            {
                var craftable = _categories[i].Craftables[j];
                int jsave = j;

                _dstInventory.Add(craftable);

                var slot = Instantiate(_craftableSlotPrefab, _categories[i].Page.transform);
                CraftableSlots.Add(slot);
                slot.Set(craftable);
                slot.Selected += () => SelectSlot(jsave);
                Debug.Log($"{jsave} subscribed");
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
            craftSlot.SetAffordable(_srcInventory.CanAfford(craftSlot.Craftable.Recipe));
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
    public void NextSlot() => SelectSlot((_selectedCraftableSlotIndex + 1) % _categories[_selectedTabIndex].Craftables.Length);
    public void PreviousSlot() => SelectSlot((_selectedCraftableSlotIndex - 1 + _categories[_selectedTabIndex].Craftables.Length) % _categories[_selectedTabIndex].Craftables.Length);
    public void NextTab() => SelectTabToggle((_selectedTabIndex + 1) % _categories.Length);
    public void PreviousTab() => SelectTabToggle((_selectedTabIndex - 1 + _categories.Length) % _categories.Length);

    // Turns the toggle on triggering onValueChanged, which calls SetTab
    private void SelectTabToggle(int index) => _categories[index].Tab.isOn = true;

    private void SetTab(int tab)
    {
        if (tab == _selectedTabIndex) return;

        _categories[_selectedTabIndex].Page.SetActive(false);
        _categories[tab].Page.SetActive(true);
        _selectedTabIndex = tab;
    }

    private void SelectSlot(int index)
    {
        Debug.Log($"Tried: Select {index}, with previous {_selectedCraftableSlotIndex}");
        if (_selectedCraftableSlotIndex == index) return;
        Debug.Log($"Succeed: Select {index}");

        CraftableSlotUI newCraftableSlot = CraftableSlots[index];

        // Visual toggle indicator (color shift)
        if (_selectedCraftableSlotIndex != -1) // Defaults -1 on Start
            CraftableSlots[_selectedCraftableSlotIndex].TogglePressedColor(false);
        newCraftableSlot.TogglePressedColor(true);

        // Swap details text
        _title.text = newCraftableSlot.Craftable.Item.Name;
        _description.text = newCraftableSlot.Craftable.Description;

        // Replace requirements
        RequirementSlots.Clear();
        foreach (Transform child in _requirementsContainer)
        {
            Destroy(child.gameObject);
        }
        foreach (Cost cost in newCraftableSlot.Craftable.Recipe)
        {
            var req = Instantiate(_requirementSlotPrefab, _requirementsContainer);
            req.Set(cost.Item, cost.Amount);
            RequirementSlots.Add(req);
        }

        _selectedCraftableSlotIndex = index;
        Refresh();
    }

    private void OnAcceptPressed()
    {
        var craftableSlot = CraftableSlots[_selectedCraftableSlotIndex];

        if (!craftableSlot.IsAffordable) return;

        var craftable = craftableSlot.Craftable;
        if (_dstInventory.TryCraft(craftable, _srcInventory))
        {
            int level = _dstInventory.Levels[craftable];
            craftableSlot.SetLevel(level);
            Crafted?.Invoke(craftable, level);
        }
    }
}


