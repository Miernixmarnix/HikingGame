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

    public RectTransform Rect => (RectTransform)transform;

    public void Show(ThrowableItem item, int amount, bool selected)
    {
        background.color = selected ? selectedColor : normalColor;
        icon.enabled = item != null;
        icon.sprite = item != null ? item.icon : null;
        count.text = item != null && amount > 1 ? amount.ToString() : "";
    }
}
