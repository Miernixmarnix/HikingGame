using UnityEngine;
using UnityEngine.UI;

// Tells the player what E does with the thing they look at, in plain white text, and shows how far a throw
// is charged with a thin bar under the dot. Both fade in and out. The text is above the dot and always ends at
// the same point, a little to the right of it: nothing in the hand ever comes there, not even a swinging
// knife or the walking stick, and it doesn't cover the thing the player looks at.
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

    private ThrowableItem held;

    private void Awake() => line.alpha = chargeBar.alpha = 0f;

    private void LateUpdate()
    {
        bool withKey = interaction.Prompt != null;
        string text = PauseMenu.IsPaused ? null : withKey ? interaction.Prompt : interaction.Hint;
        // While it fades out, the last text stays.
        if (text != null) Write(withKey, text);
        Fade(line, text != null);
        // What is picked up flies from the dot to the hand, so its text makes way at once.
        if (holder.Held != held && holder.Held != null) line.alpha = 0f;
        held = holder.Held;

        // The bar keeps how full it was while it fades out.
        bool charging = holder.Charge > 0f && !PauseMenu.IsPaused;
        if (charging) chargeFill.Amount = holder.Charge;
        Fade(chargeBar, charging);
    }

    private void Fade(CanvasGroup part, bool show)
    {
        part.alpha = Mathf.MoveTowards(part.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / (show ? fadeIn : fadeOut));
    }

    // The key and the text together end where the line is, whatever they say.
    private void Write(bool withKey, string text)
    {
        if (prompt.text == text && key.enabled == withKey) return;
        prompt.text = text;
        key.enabled = withKey;
        float room = withKey ? key.preferredWidth + KeyGap : 0f, left = -room - prompt.preferredWidth;
        key.rectTransform.anchoredPosition = new Vector2(left, 0f);
        prompt.rectTransform.anchoredPosition = new Vector2(left + room, 0f);
    }
}
