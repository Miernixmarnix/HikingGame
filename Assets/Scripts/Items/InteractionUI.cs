using UnityEngine;
using UnityEngine.UI;

// Tells the player what E does with the thing they look at, in plain white text, and shows how far a throw
// is charged with a thin bar under the dot. Both fade in and out.
// Trailhead > Setup Backpack And Items creates and wires it.
public class InteractionUI : MonoBehaviour
{
    public PlayerInteraction interaction;
    public ItemHolder holder;
    [Tooltip("The line of text: the key, and what it does.")]
    public CanvasGroup line;
    public Text key, prompt;
    [Tooltip("The bar that fills while a throw is charged.")]
    public CanvasGroup chargeBar;
    public RoundBar chargeFill;

    [Tooltip("Seconds to fade in and out.")]
    public float fadeIn = 0.15f, fadeOut = 0.25f;

    private const float KeyGap = 14f;

    private void Awake() => line.alpha = chargeBar.alpha = 0f;

    private void LateUpdate()
    {
        bool withKey = interaction.Prompt != null;
        string text = PauseMenu.IsPaused ? null : withKey ? interaction.Prompt : interaction.Hint;
        // While it fades out, the last text stays.
        if (text != null) Write(withKey, text);
        Fade(line, text != null);

        // The bar keeps how full it was while it fades out.
        bool charging = holder.Charge > 0f && !PauseMenu.IsPaused;
        if (charging) chargeFill.Amount = holder.Charge;
        Fade(chargeBar, charging);
    }

    private void Fade(CanvasGroup part, bool show)
    {
        part.alpha = Mathf.MoveTowards(part.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / (show ? fadeIn : fadeOut));
    }

    // The key and the text together are in the middle of the screen.
    private void Write(bool withKey, string text)
    {
        if (prompt.text == text && key.enabled == withKey) return;
        prompt.text = text;
        key.enabled = withKey;
        float room = withKey ? key.preferredWidth + KeyGap : 0f, left = (room + prompt.preferredWidth) * -0.5f;
        key.rectTransform.anchoredPosition = new Vector2(left, 0f);
        prompt.rectTransform.anchoredPosition = new Vector2(left + room, 0f);
    }
}
