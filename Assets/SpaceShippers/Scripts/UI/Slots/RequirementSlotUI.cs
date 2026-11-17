using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RequirementSlotUI : AffordabilityDisplay
{
    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _count;
    
    public Item Item { get; private set; }
    public int Amount { get; private set; }

    public void Set(Item item, int amount)
    {
        Item = item;
        Amount = amount;
        _icon.sprite = item.Icon;
        _count.text = $"x{amount}";
    }
}
