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

    // The keys for the item in hand are only shown for a moment, because it can stay there all day.
    private const float HelpTime = 6f;

    private ThrowableItem lastHeld;
    private float helpUntil;

    private void LateUpdate()
    {
        if (holder.Held != lastHeld)
        {
            lastHeld = holder.Held;
            helpUntil = Time.time + HelpTime;
        }

        string text = "";
        if (interaction.Prompt != null) text = $"[E]  {interaction.Prompt}";
        else if (interaction.Hint != null) text = interaction.Hint;
        else if (holder.Held != null && holder.Charge <= 0f && !InventoryUI.IsOpen && Time.time < helpUntil)
        {
            string help = holder.Held.canBeThrown ? "Hold left mouse to throw" : holder.Held.useHelp;
            text = help == "" ? "[E]  Drop" : $"{help}    [E]  Drop";
        }
        if (prompt.text != text) prompt.text = text;

        chargeBar.SetActive(holder.Charge > 0f);
        chargeFill.anchorMax = new Vector2(holder.Charge, 1f);
    }
}
