using UnityEngine;
using UnityEngine.UI;

// What the player mumbles to themselves: a line of plain white text, low in the middle, that fades in and out, with a sound
// or a recording. It is made when the first thought comes. Anything can call PlayerThoughts.Of(player).Show(...).
public class PlayerThoughts : MonoBehaviour
{
    private const float FadeIn = 0.45f, FadeOut = 0.8f, Height = 236f, Widest = 1120f, WidestBesideItem = 700f, RightOfMiddle = 40f; // units of the canvas

    private CanvasGroup group;
    private Text text;
    private AudioSource source;
    private ItemHolder holder;
    private float until = -1f;

    public string Shown => group.alpha > 0f ? text.text : null;

    public static PlayerThoughts Of(PlayerMovement player)
    {
        PlayerThoughts thoughts = player.GetComponentInChildren<PlayerThoughts>();
        if (thoughts != null) return thoughts;
        thoughts = new GameObject("Thoughts").AddComponent<PlayerThoughts>();
        thoughts.transform.SetParent(player.transform, false);
        thoughts.Make();
        return thoughts;
    }

    public void Show(string line, float seconds, AudioClip sound, float volume, bool vary)
    {
        text.text = line;
        until = Time.time + seconds;
        if (sound == null) return;
        source.Stop();
        source.clip = sound;
        source.volume = volume;
        source.pitch = vary ? Random.Range(0.96f, 1.04f) : 1f;
        source.Play();
    }

    private void Make()
    {
        holder = FindAnyObjectByType<ItemHolder>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        // Below the menus, the backpack and the black of a new scene.
        Canvas canvas = new GameObject("Thoughts Canvas", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5;
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = group.interactable = false;

        text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
        text.transform.SetParent(canvas.transform, false);
        InteractionUI like = FindAnyObjectByType<InteractionUI>(FindObjectsInactive.Include);
        text.font = like != null ? like.prompt.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = like != null ? like.prompt.fontSize : 30;
        text.color = Color.white;
        text.alignment = TextAnchor.LowerCenter;
        text.raycastTarget = false;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1.1f;
        Outline edge = text.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0f, 0f, 0f, 0.5f);
        edge.effectDistance = Vector2.one;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
    }

    private void LateUpdate()
    {
        // The backpack and the Escape menu come first.
        bool show = Time.time < until - FadeOut && !PauseMenu.IsPaused && !BackpackIsOpen;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / (show ? FadeIn : PauseMenu.IsPaused || BackpackIsOpen ? 0.15f : FadeOut));
        if (group.alpha <= 0f) return;

        // Something in the hand is on the right, so then the text ends just past the middle.
        bool holds = holder != null && holder.Held != null;
        float screen = ((RectTransform)group.transform).rect.width, wide = Mathf.Min(holds ? WidestBesideItem : Widest, screen * (holds ? 0.5f : 0.9f));
        text.alignment = holds ? TextAnchor.LowerRight : TextAnchor.LowerCenter;
        text.rectTransform.sizeDelta = new Vector2(wide, 100f);
        text.rectTransform.anchoredPosition = new Vector2(holds ? RightOfMiddle - wide * 0.5f : 0f, Height);
    }

    private static bool BackpackIsOpen => InventoryUI.IsOpen;
}
