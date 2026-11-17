using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class CraftableSlotUI : AffordabilityDisplay
{
    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _name;
   
    public Craftable Craftable { get; private set; }
    public event Action<Craftable> Selected;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => Selected?.Invoke(Craftable));
    }

    public void Set(Craftable craftable)
    {
        Craftable = craftable;

        var item = craftable.Item;
        _icon.sprite = item.Icon;
        _name.text = item.Name;
    }
}
