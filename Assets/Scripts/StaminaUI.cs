using UnityEngine;
using UnityEngine.UI;

// The stamina bar in trail green (#5EA66E, the HIXZ brand color) at the bottom left. What was just used up stays visible for a moment as a
// darker piece that then shrinks away, and the bar pulses softly when it is nearly empty.
// Trailhead > Setup HUD makes it.
public class StaminaUI : MonoBehaviour
{
    [Header("References")]
    public PlayerMovement player;

    [Tooltip("Both lie in the same slot and are as wide as the stamina that is left.")]
    public Image fill, trail;

    [Header("Look")]
    public Color color = new Color32(0x5E, 0xA6, 0x6E, 255);
    public Color lowColor = new Color32(0xD2, 0xFF, 0xDC, 255);

    [Tooltip("Below this part of the full bar it starts to pulse.")]
    [Range(0f, 1f)] public float lowAt = 0.25f;

    [Tooltip("Seconds after using stamina before the dark piece starts to shrink.")]
    public float trailDelay = 0.35f;

    private const float FillSpeed = 14f;    // how quickly the bar follows the real value
    private const float TrailSpeed = 0.55f; // full bars per second
    private const float LongestTrail = 0.14f; // part of the bar, so it is always clear how much is left
    private const float PulseSpeed = 7f;

    private float shown, trailing, trailWait, pulse;
    private float fullWidth, height;

    private void Start()
    {
        Rect slot = ((RectTransform)fill.transform.parent).rect;
        height = fill.rectTransform.rect.height;
        fullWidth = slot.width - 2f * fill.rectTransform.anchoredPosition.x;
        shown = trailing = Value;
    }

    private float Value => player.CurrentStamina / player.maxStamina;

    private void Update()
    {
        float value = Value, before = shown;
        shown = Mathf.Lerp(shown, value, 1f - Mathf.Exp(-FillSpeed * Time.deltaTime));

        // It only starts to shrink once nothing more is being used.
        bool draining = shown < before - 0.0001f;
        trailWait = draining ? trailDelay : trailWait - Time.deltaTime;
        if (!draining && trailWait <= 0f) trailing = Mathf.MoveTowards(trailing, shown, TrailSpeed * Time.deltaTime);
        trailing = Mathf.Clamp(trailing, shown, shown + LongestTrail);

        // Fades in and out of the pulse, so it never jumps.
        float low = Mathf.InverseLerp(lowAt + 0.05f, lowAt - 0.05f, value);
        pulse += Time.deltaTime * PulseSpeed;
        fill.color = Color.Lerp(color, lowColor, low * (0.5f - 0.5f * Mathf.Cos(pulse)) * 0.8f);
        if (low <= 0f) pulse = 0f;

        Show(fill, shown);
        Show(trail, trailing);
    }

    // The ends stay round until the bar is as short as it is high; then it fades out.
    private void Show(Image bar, float value)
    {
        float width = fullWidth * value;
        bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(width, height), height);
        bar.canvasRenderer.SetAlpha(Mathf.Clamp01(width / height));
    }
}
