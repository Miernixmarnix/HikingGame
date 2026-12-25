using UnityEngine;
using UnityEngine.UI;

// Tells the player what E does with the thing they look at, on a small wooden plank, and shows how far a
// throw is charged. Trailhead > Setup Backpack And Items creates and wires it.
public class InteractionUI : MonoBehaviour
{
    public PlayerInteraction interaction;
    public ItemHolder holder;
    [Tooltip("The small plank, with the E key and what E does.")]
    public RectTransform card;
    public RectTransform key;
    public Text prompt;
    public GameObject chargeBar;
    public RectTransform chargeFill;

    private const float Padding = 20f, KeyLeft = 10f, KeyGap = 10f;

    private void LateUpdate()
    {
        if (PauseMenu.IsPaused) Show(false, "");
        else if (interaction.Prompt != null) Show(true, interaction.Prompt);
        else Show(false, interaction.Hint ?? "");

        chargeBar.SetActive(holder.Charge > 0f);
        chargeFill.anchorMax = new Vector2(holder.Charge, 1f);
    }

    private void Show(bool withKey, string text)
    {
        bool visible = text != "";
        if (card.gameObject.activeSelf != visible) card.gameObject.SetActive(visible);
        if (!visible || prompt.text == text && key.gameObject.activeSelf == withKey) return;
        prompt.text = text;
        key.gameObject.SetActive(withKey);

        float x = Padding;
        if (withKey) x = Place(key, KeyLeft, key.sizeDelta.x) + KeyGap;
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
