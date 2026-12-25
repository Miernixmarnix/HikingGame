using UnityEngine;
using UnityEngine.UI;

// One square of the inventory or the hotbar.
public class ItemSlotUI : MonoBehaviour
{
    public Image background;
    public Image icon;
    [Tooltip("How many there are, shown from two up.")]
    public Text count;

    public Color normalColor;
    public Color selectedColor;

    private bool isSelected, hovered;
    private Color CurrentColor => hovered ? HixzStyle.SlotHover : isSelected ? selectedColor : normalColor;

    public RectTransform Rect => (RectTransform)transform;

    public void Show(ThrowableItem item, int amount, bool selected)
    {
        isSelected = selected;
        background.color = CurrentColor;
        icon.enabled = item != null;
        icon.sprite = item != null ? item.icon : null;
        count.text = item != null && amount > 1 ? amount.ToString() : "";
    }

    // Lighter wood under the mouse.
    public void ShowHover(bool hover)
    {
        hovered = hover;
        background.color = CurrentColor;
    }
}
