using UnityEngine;
using UnityEngine.UI;

// Tells the player what E does with the thing they look at, how to throw what they hold, and shows
// how far a throw is charged. Trailhead > Setup Backpack And Items creates and wires it.
public class InteractionUI : MonoBehaviour
{
    public PlayerInteraction interaction;
    public ItemHolder holder;
    [Tooltip("The dark card, with from left to right the help text, the E key and what E does.")]
    public RectTransform card;
    public Text help;
    public RectTransform key;
    public Text prompt;
    public GameObject chargeBar;
    public RectTransform chargeFill;

    // The keys for the item in hand are only shown for a moment, because it can stay there all day.
    private const float HelpTime = 6f;
    private const float Padding = 24f, KeyGap = 12f, HelpGap = 28f;

    private ThrowableItem lastHeld;
    private float helpUntil;

    private void LateUpdate()
    {
        if (holder.Held != lastHeld)
        {
            lastHeld = holder.Held;
            helpUntil = Time.time + HelpTime;
        }

        if (PauseMenu.IsPaused) Show("", false, "");
        else if (interaction.Prompt != null) Show("", true, interaction.Prompt);
        else if (interaction.Hint != null) Show("", false, interaction.Hint);
        else if (holder.Held != null && holder.Charge <= 0f && !InventoryUI.IsOpen && Time.time < helpUntil)
        {
            Show(holder.Held.canBeThrown ? "Hold left mouse to throw" : holder.Held.useHelp, true, "Drop");
        }
        else Show("", false, "");

        chargeBar.SetActive(holder.Charge > 0f);
        chargeFill.anchorMax = new Vector2(holder.Charge, 1f);
    }

    private void Show(string helpText, bool withKey, string text)
    {
        bool visible = text != "";
        if (card.gameObject.activeSelf != visible) card.gameObject.SetActive(visible);
        if (!visible || help.text == helpText && prompt.text == text && key.gameObject.activeSelf == withKey) return;
        help.text = helpText;
        prompt.text = text;
        key.gameObject.SetActive(withKey);

        float x = Padding;
        if (helpText != "") x = Place(help.rectTransform, x, help.preferredWidth) + HelpGap;
        else if (withKey) x = KeyGap; // the round key fits nicely in the round end
        if (withKey) x = Place(key, x, key.sizeDelta.x) + KeyGap;
        x = Place(prompt.rectTransform, x, prompt.preferredWidth) + Padding;
        card.sizeDelta = new Vector2(x, card.sizeDelta.y);
    }

    private static float Place(RectTransform part, float x, float width)
    {
        part.anchoredPosition = new Vector2(x, 0f);
        part.sizeDelta = new Vector2(width, part.sizeDelta.y);
        return x + width;
    }
}
