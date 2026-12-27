using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public enum MenuSound
{
    Press,  // most buttons
    Start,  // the ones that begin a hike
    Back,   // back, resume and closing
    Dot,    // a player color
    Switch, // fullscreen
}

// The sounds of the buttons in the start menu and the Escape menu. The clips, and how loud each kind is, are in
// Assets/Resources/Sound Settings. This is part of the Game Sound object, so a sound goes on while a scene loads, and it is
// also heard while the game is paused. It follows the Sound effects slider without the mixer, see GameSound.
public class MenuSounds : MonoBehaviour
{
    private const float HoverGap = 0.12f, HoverFade = 0.06f, TickGap = 1f / 12f; // seconds
    private const float AfterFocus = 0.25f;

    private static MenuSounds current;

    private readonly AudioSource[] presses = new AudioSource[4], hovers = new AudioSource[2];
    private AudioSource tick;
    private int press, hover;
    private float hoveredAt = -1f, tickedAt = -1f, focusedAt = -1f, crowd;
    private GameObject waiting;
    private Vector2 pointer;

    private void Awake()
    {
        current = this;
        for (int i = 0; i < presses.Length; i++) presses[i] = MakeSource();
        for (int i = 0; i < hovers.Length; i++) hovers[i] = MakeSource();
        tick = MakeSource();
    }

    private AudioSource MakeSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.priority = 10;
        // The menus fade all other sound when they close, and a press has to be heard to its end.
        source.ignoreListenerVolume = source.ignoreListenerPause = true;
        return source;
    }

    // Call it only when the press really does something.
    public static void Play(MenuSound sound)
    {
        current.press = (current.press + 1) % current.presses.Length;
        MenuSoundSet all = SoundSettings.Current.menu;
        MenuClips clips = sound switch
        {
            MenuSound.Start => all.start,
            MenuSound.Back => all.back,
            MenuSound.Dot => all.dot,
            MenuSound.Switch => all.toggle,
            _ => all.press,
        };
        Play(current.presses[current.press], clips, 1f);
        current.waiting = null;
    }

    // The mouse came onto a button. A button that appears under a mouse that lies still makes no sound, and neither does the
    // mouse coming back from another window.
    public static void PointerEnter(GameObject button, PointerEventData data)
    {
        if (data.reentered || Mouse.current == null || Time.unscaledTime < current.focusedAt + AfterFocus) return;
        if ((Mouse.current.position.ReadValue() - current.pointer).sqrMagnitude > 0.01f) Hover(button);
    }

    // The arrow keys came to a button.
    public static void Hover(GameObject button) => current.waiting = button;

    // A slider moves over one of its notches.
    public static void Tick()
    {
        if (Time.unscaledTime < current.tickedAt + TickGap) return;
        current.tickedAt = Time.unscaledTime;
        Play(current.tick, SoundSettings.Current.menu.tick, 1f);
    }

    private static void Play(AudioSource source, MenuClips sound, float loudness)
    {
        if (sound.clips == null || sound.clips.Length == 0) return;
        source.clip = sound.last = RandomAudioUtility.PickRandomExcluding(sound.clips, sound.last);
        source.pitch = Random.Range(1f - sound.pitch, 1f + sound.pitch);
        float sliders = GameSettings.MasterVolume * GameSettings.EffectsVolume;
        source.volume = sound.volume * SoundSettings.Current.menu.together * loudness * sliders * sliders;
        source.Play();
    }

    private void LateUpdate()
    {
        if (Mouse.current != null) pointer = Mouse.current.position.ReadValue();
        float seconds = Time.unscaledDeltaTime;
        crowd = Mathf.MoveTowards(crowd, 0f, seconds * 2f);

        // Many in a row become quieter and rarer. Then only the last button counts, if it is still chosen by then.
        if (waiting != null && Time.unscaledTime >= hoveredAt + HoverGap * (1f + 0.4f * crowd))
        {
            bool still = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == waiting;
            waiting = null;
            if (still)
            {
                hoveredAt = Time.unscaledTime;
                hover = 1 - hover;
                Play(hovers[hover], SoundSettings.Current.menu.hover, 1f / (1f + 0.4f * crowd));
                crowd = Mathf.Min(crowd + 1f, 4f);
            }
        }
        AudioSource before = hovers[1 - hover];
        if (!before.isPlaying) return;
        MenuSoundSet menu = SoundSettings.Current.menu;
        before.volume = Mathf.MoveTowards(before.volume, 0f, seconds * menu.hover.volume * menu.together / HoverFade);
        if (before.volume <= 0f) before.Stop();
    }

    // Another window silences the game, and without this the rest of a sound would be heard when the player is back.
    private void OnApplicationFocus(bool focused)
    {
        focusedAt = Time.unscaledTime;
        waiting = null;
        if (focused) return;
        foreach (AudioSource source in GetComponents<AudioSource>())
        {
            if (source.ignoreListenerPause) source.Stop();
        }
    }
}

// One kind of sound: put your own recordings in the list to replace them. A few that differ a little sound best, because the
// same one is never heard twice in a row.
[System.Serializable]
public class MenuClips
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume;
    [Tooltip("Every time a little higher or lower, at most this much. 0.05 = 5%.")]
    [Range(0f, 0.2f)] public float pitch;

    [System.NonSerialized] public AudioClip last;
}

[System.Serializable]
public class MenuSoundSet
{
    [Tooltip("All of these together.")]
    [Range(0f, 1f)] public float together = 0.56f;
    [Tooltip("Most buttons.")]
    public MenuClips press;
    [Tooltip("The buttons that begin a hike: START, CONTINUE and START OVER.")]
    public MenuClips start;
    [Tooltip("Back, resume and closing.")]
    public MenuClips back;
    [Tooltip("The mouse or the arrow keys come to a button.")]
    public MenuClips hover;
    [Tooltip("A player color.")]
    public MenuClips dot;
    [Tooltip("The Fullscreen switch.")]
    public MenuClips toggle;
    [Tooltip("A slider moves 5% further.")]
    public MenuClips tick;
}
