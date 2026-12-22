using UnityEngine;
using UnityEngine.UI;

// Shows how many items the player has collected. Lives on the counter's Text object under the
// Canvas; Trailhead > Setup Pickup Counter creates and wires it.
public class PickupCounterUI : MonoBehaviour
{
    public Inventory inventory;
    public Text label;

    [Tooltip("{0} is replaced with the number of items collected.")]
    public string format = "Items: {0}";

    private void OnEnable()
    {
        if (inventory == null || label == null)
        {
            Debug.LogError("PickupCounterUI: assign both Inventory and Label in the Inspector, or run Trailhead > Setup Pickup Counter.", this);
            return;
        }

        inventory.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (inventory != null) inventory.Changed -= Refresh;
    }

    private void Refresh()
    {
        label.text = string.Format(format, inventory.TotalCount);
    }
}
