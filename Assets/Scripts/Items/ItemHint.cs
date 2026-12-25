using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// One small line of grey text above the hotbar when the player takes another item in hand: what it does and
// how to drop it. It fades in, stays for a moment and fades out. Using the item takes it away at once, so
// a swinging knife never passes through the words. Trailhead > Setup HUD makes it.
public class ItemHint : MonoBehaviour
{
    public ItemHolder holder;
    public Text label;

    [Tooltip("Seconds to fade in, to stay and to fade out.")]
    public float fadeIn = 0.3f, stay = 1.5f, fadeOut = 0.5f;

    [Tooltip("Seconds that an item has to be in hand first, so nothing shows while scrolling past it.")]
    public float wait = 0.25f;

    [Tooltip("Seconds before the hint of the same item can show again.")]
    public float pause = 45f;

    private readonly Dictionary<string, float> shownAt = new Dictionary<string, float>();
    private ThrowableItem item;
    private float heldFor, time = float.PositiveInfinity;

    private void Awake() => Show(0f);

    private void LateUpdate()
    {
        if (holder.Held != item)
        {
            item = holder.Held;
            heldFor = 0f;
            // What still shows belongs to the previous item.
            if (time < fadeIn + stay) time = fadeIn + stay;
        }
        else if (item != null && heldFor < wait && !InventoryUI.IsOpen)
        {
            heldFor += Time.deltaTime;
            if (heldFor >= wait) StartHint();
        }

        time += Time.deltaTime;
        if (Mouse.current != null && Mouse.current.leftButton.isPressed) time = float.PositiveInfinity;
        bool hidden = PauseMenu.IsPaused || InventoryUI.IsOpen;
        float strength = Mathf.Min(time / fadeIn, (fadeIn + stay + fadeOut - time) / fadeOut);
        Show(hidden ? 0f : Mathf.SmoothStep(0f, 1f, strength));
    }

    private void StartHint()
    {
        if (shownAt.TryGetValue(item.itemName, out float last) && Time.time - last < pause) return;
        shownAt[item.itemName] = Time.time;
        string use = item.canBeThrown ? "Hold click to throw" : item.useHelp;
        label.text = use == "" ? "E to drop" : $"{use}  ·  E to drop";
        time = 0f;
    }

    private void Show(float alpha) => label.canvasRenderer.SetAlpha(alpha);
}
