using UnityEngine;
using UnityEngine.UI;

public abstract class AffordabilityDisplay : MonoBehaviour
{
    [SerializeField] private Image _background;
    [SerializeField] private Color _affordableColor = new(0.73f, 1f, 0.38f, 0.5f);
    [SerializeField] private Color _unaffordableColor = new(1f, 0.21f, 0.21f, 0.5f);

    public void SetAffordable(bool affordable)
    {
        _background.color = affordable ? _affordableColor : _unaffordableColor;
    }
}
