using UnityEngine;
using UnityEngine.UI;

// The voice of the player, with one mouth: a line goes before a yawn, a yawn before breathing, and breathing before the
// oomph of a jump. A line also shows its text, plain and white, low in the middle, that fades in and out.
// It is made when it is first needed. Anything can call PlayerThoughts.Of(player).Say(...).
public class PlayerThoughts : MonoBehaviour
{
    public enum Rank { Breath, Yawn, Line }

    private const float FadeIn = 0.45f, FadeOut = 0.8f, Height = 236f, Widest = 1120f, WidestBesideItem = 700f, RightOfMiddle = 40f; // units of the canvas
    private const float HushSeconds = 0.09f, AfterLine = 0.7f; // seconds

    private struct Sound { public AudioClip clip; public Rank rank; public float volume, pitch, seconds; }

    private CanvasGroup group;
    private Text text;
    private AudioSource source;
    private JumpSounds effort;
    private ItemHolder holder;
    private float textUntil = -1f, quietAt = -1f, began, loud;
    private Sound now, next;
    private bool sounding, waiting, hushed, effortHeard;

    public string Shown => group.alpha > 0f ? text.text : null;

    // Something is heard, or is about to be. The oomph of a jump waits for another time then.
    public bool IsBusy => sounding || waiting;

    // Also a moment after a line, so two never follow each other at once.
    public bool IsSpeaking => waiting && next.rank == Rank.Line || sounding && now.rank == Rank.Line || Time.time < quietAt || CoopGame.FriendSpeaks;
    public bool IsYawning => sounding && now.rank == Rank.Yawn && !hushed;
    public float Progress => sounding ? Mathf.Clamp01((Time.time - began) / now.seconds) : 0f;

    public static PlayerThoughts Of(PlayerMovement player)
    {
        PlayerThoughts thoughts = player.GetComponentInChildren<PlayerThoughts>();
        if (thoughts != null) return thoughts;
        thoughts = new GameObject("Thoughts").AddComponent<PlayerThoughts>();
        thoughts.transform.SetParent(player.transform, false);
        thoughts.Make();
        return thoughts;
    }

    // A line on the screen, with a recording or a hum. Returns false while another line is busy.
    public bool Say(string line, float seconds, AudioClip clip, float volume, float pitch = 1f)
    {
        if (IsSpeaking) return false;
        text.text = line;
        textUntil = Time.time + seconds;
        quietAt = textUntil + AfterLine;
        if (clip != null) Play(clip, Rank.Line, volume, pitch, 0f);
        CoopGame.Tell(line, seconds, clip);
        return true;
    }

    // Somebody else says something close by: smaller, above where the player's own lines are, and paler from further away.
    public void Hear(string line, float seconds, float strength)
    {
        if (heard == null)
        {
            heard = MakeCanvas(transform);
            heardText = MakeText(heard.transform, FindAnyObjectByType<InteractionUI>(FindObjectsInactive.Include), 0.8f);
        }
        heardText.text = line;
        heardUntil = Time.time + seconds;
        heardStrength = strength;
    }

    private CanvasGroup heard;
    private Text heardText;
    private float heardUntil = -1f, heardStrength;

    // Returns false when something more important is heard. Seconds: shorter than the recording makes it fade out earlier.
    public bool Play(AudioClip clip, Rank rank, float volume, float pitch, float seconds)
    {
        if (clip == null || sounding && !hushed && now.rank > rank || waiting && next.rank > rank || rank < Rank.Line && (IsSpeaking || SignLook.IsLooking)) return false;
        float whole = clip.length / pitch;
        next = new Sound { clip = clip, rank = rank, volume = volume, pitch = pitch, seconds = seconds > 0f ? Mathf.Min(seconds, whole) : whole };
        waiting = true;
        return true;
    }

    // Stops softly, unless it is a line.
    public void Hush()
    {
        if (waiting && next.rank < Rank.Line) waiting = false;
        if (sounding && now.rank < Rank.Line) hushed = true;
    }

    private void Make()
    {
        holder = FindAnyObjectByType<ItemHolder>();
        effort = FindAnyObjectByType<JumpSounds>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        group = MakeCanvas(transform);
        text = MakeText(group.transform, FindAnyObjectByType<InteractionUI>(FindObjectsInactive.Include), 1f);
    }

    // Below the menus, the backpack and the black of a new scene.
    public static CanvasGroup MakeCanvas(Transform parent)
    {
        Canvas canvas = new GameObject("Thoughts Canvas", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.transform.SetParent(parent, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5;
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        CanvasGroup group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = group.interactable = false;
        return group;
    }

    public static Text MakeText(Transform parent, InteractionUI like, float size)
    {
        Text text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = like != null ? like.prompt.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = Mathf.RoundToInt((like != null ? like.prompt.fontSize : 30) * size);
        text.color = Color.white;
        text.raycastTarget = false;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1.1f;
        Outline edge = text.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0f, 0f, 0f, 0.5f);
        edge.effectDistance = Vector2.one;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        return text;
    }

    private void LateUpdate()
    {
        // The Escape menu stops the time, and the voice with it.
        if (Time.timeScale == 0f) source.Pause();
        else
        {
            source.UnPause();
            MakeSound();
        }
        ShowText();
    }

    private void MakeSound()
    {
        if (sounding)
        {
            float left = began + now.seconds - Time.time;
            bool cut = hushed || waiting;
            loud = cut ? Mathf.MoveTowards(loud, 0f, Time.deltaTime / HushSeconds) : 1f;
            // A recording that is cut short ends softly.
            float end = now.seconds < now.clip.length / now.pitch - 0.02f ? Mathf.Clamp01(left / (now.seconds * 0.3f)) : 1f;
            source.volume = now.volume * PlayerVoice.Current.volume * loud * end;
            if (now.rank == Rank.Line) GameSound.LowerForVoice();
            if (left > 0f && loud > 0f) return;
            source.Stop();
            sounding = hushed = false;
        }
        // Two frames of silence, because clicking on another window makes every sound look finished for one.
        bool heard = effort != null && effort.voiceSource != null && effort.voiceSource.isPlaying, justNow = effortHeard;
        effortHeard = heard;
        if (!waiting || heard || justNow) return;
        now = next;
        waiting = false;
        sounding = true;
        loud = 1f;
        began = Time.time;
        source.SetKind(now.rank == Rank.Line ? SoundKind.Voice : SoundKind.Effort);
        source.clip = now.clip;
        source.pitch = now.pitch;
        source.volume = now.volume * PlayerVoice.Current.volume;
        source.Play();
    }

    private void ShowText()
    {
        ShowText(group, text, textUntil, 1f, Height);
        if (heard != null) ShowText(heard, heardText, heardUntil, heardStrength, Height + HeardAbove);
    }

    private const float HeardAbove = 78f;

    private void ShowText(CanvasGroup group, Text text, float until, float strength, float height)
    {
        // The backpack and the Escape menu come first.
        bool covered = PauseMenu.IsPaused || InventoryUI.IsOpen, show = Time.time < until - FadeOut && !covered;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? strength : 0f, Time.unscaledDeltaTime / (show ? FadeIn : covered ? 0.15f : FadeOut));
        if (group.alpha <= 0f) return;

        // Something in the hand is on the right, so then the text ends just past the middle.
        bool holds = holder != null && holder.Held != null;
        float screen = ((RectTransform)group.transform).rect.width, wide = Mathf.Min(holds ? WidestBesideItem : Widest, screen * (holds ? 0.5f : 0.9f));
        text.alignment = holds ? TextAnchor.LowerRight : TextAnchor.LowerCenter;
        text.rectTransform.sizeDelta = new Vector2(wide, 100f);
        text.rectTransform.anchoredPosition = new Vector2(holds ? RightOfMiddle - wide * 0.5f : 0f, height);
    }
}
