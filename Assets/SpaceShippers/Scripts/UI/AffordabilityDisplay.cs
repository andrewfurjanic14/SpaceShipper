using UnityEngine;
using UnityEngine.UI;

public abstract class AffordabilityDisplay : MonoBehaviour
{
    [SerializeField] protected Image _background;
    [SerializeField] private Color _affordableColor = new(0.73f, 1f, 0.38f, 0.5f);
    [SerializeField] private Color _unaffordableColor = new(1f, 0.21f, 0.21f, 0.5f);
    
    public bool IsAffordable { get; private set; }

    public void SetAffordable(bool affordable)
    {
        float storedAlpha = _background.color.a;
        var newColor = affordable ? _affordableColor : _unaffordableColor;
        newColor.a = storedAlpha;

        _background.color = newColor;
        IsAffordable = affordable;
    }
}
