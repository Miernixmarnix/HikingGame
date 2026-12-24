using UnityEngine;
using UnityEngine.UI;

// One square of the inventory or the hotbar.
public class ItemSlotUI : MonoBehaviour
{
    public Image background;
    public Image icon;
    [Tooltip("How many there are, shown from two up.")]
    public Text count;

    [Tooltip("The thin line around a slot of the backpack. The wooden slots have none.")]
    public Image border;

    public Color normalColor;
    public Color selectedColor;

    public RectTransform Rect => (RectTransform)transform;

    public void Show(ThrowableItem item, int amount, bool selected)
    {
        background.color = selected ? selectedColor : normalColor;
        icon.enabled = item != null;
        icon.sprite = item != null ? item.icon : null;
        count.text = item != null && amount > 1 ? amount.ToString() : "";
    }

    public void ShowHover(bool hover)
    {
        if (border != null) border.color = hover ? HixzStyle.TrailGreen : HixzStyle.Border;
    }
}
