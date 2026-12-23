using UnityEngine;
using UnityEngine.UI;

// Tells the player what E does with the thing they look at, how to throw what they hold, and shows
// how far a throw is charged. Trailhead > Setup Backpack And Items creates and wires it.
public class InteractionUI : MonoBehaviour
{
    public PlayerInteraction interaction;
    public ItemHolder holder;
    public Text prompt;
    public GameObject chargeBar;
    public RectTransform chargeFill;

    private void LateUpdate()
    {
        string text = "";
        if (interaction.Prompt != null) text = $"[E]  {interaction.Prompt}";
        else if (holder.Held != null && holder.Charge <= 0f && !InventoryUI.IsOpen) text = "Hold left mouse to throw    [E]  Drop";
        if (prompt.text != text) prompt.text = text;

        chargeBar.SetActive(holder.Charge > 0f);
        chargeFill.anchorMax = new Vector2(holder.Charge, 1f);
    }
}
