using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class CraftableSlotUI : AffordabilityDisplay
{
    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _level;

    public Craftable Craftable { get; private set; }
    public event Action<CraftableSlotUI> Selected;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => Selected?.Invoke(this));
    }

    public void Set(Craftable craftable)
    {
        Craftable = craftable;

        var item = craftable.Item;
        _icon.sprite = item.Icon;
        _name.text = item.Name;
        _level.text = craftable.LevelString(craftable.StartLevel);
    }

    public void TogglePressedColor(bool pressed)
    {
        var color = _background.color;
        color.a += pressed ? 0.25f : -0.25f;
        _background.color = color;
    }

    public void SetLevel(int level)
    {
        if (level < 0 || level > Craftable.MaxLevel) return;

        _level.text = Craftable.LevelString(level);
    }
}
