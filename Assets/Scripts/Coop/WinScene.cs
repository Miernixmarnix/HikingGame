using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The end of the climb is reached. The screen goes black, and then the hiker, or both next to each other, stand on a ledge with
// the view behind them, YOU WON above them, and after two seconds they dance. Everybody can stay as long as he likes: only the
// picture is here, the hike itself goes on where it was. Text, song and place are in Assets/Resources/Hiking Together.
[DefaultExecutionOrder(90)] // after the camera and the bodies
public class WinScene : MonoBehaviour
{
    public static WinScene Current { get; private set; }
    public static bool IsOn => Current != null;

    // The picture is there, and not on its way out.
    public static bool IsShown => Current != null && Current.shown && !Current.leaving;

    // A line is chosen with the keys, so Enter is for that.
    public static bool IsChoosing => IsShown && UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null;

    private const float LinesFade = 0.6f, SongFade = 1.4f;

    private CoopSettings settings;
    private PlayerMovement player;
    private CameraController view;
    private PlayerBody body;
    private ArubaDay day;
    private WinStage stage;
    private readonly List<WinHiker> hikers = new List<WinHiker>();
    private readonly List<CanvasGroup> hud = new List<CanvasGroup>();
    private AudioSource song;
    private Image black;
    private CanvasGroup words, lines;
    private Button keep;
    private PauseMenu menu;
    private PlayerSettings.FigureColor friendColor;     // also when he leaves before the picture is there
    private bool together, isHost, shown, leaving, taken;
    private float loud, sinceShown, plays;
    private Transform border;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Current = null;

    public static void Begin(Transform border, PlayerMovement player, bool together, float after)
    {
        if (Current != null) return;
        Current = new GameObject("You Won").AddComponent<WinScene>();
        Current.border = border;
        Current.player = player;
        Current.together = together;
        Current.isHost = !CoopGame.IsGuest;
        if (together) Current.friendColor = CoopGame.FriendFigure;
        Current.StartCoroutine(Current.Play(after));
    }

    private IEnumerator Play(float after)
    {
        settings = CoopSettings.Current;
        view = player.GetComponentInChildren<CameraController>();
        body = player.GetComponentInChildren<PlayerBody>(true);
        day = FindAnyObjectByType<ArubaDay>();
        menu = FindAnyObjectByType<PauseMenu>();
        menu.Resume();
        player.ControlFactor = 0f; // closes the bag and the chat, and puts away what he holds
        MakeScreen();
        if (after > 0f) yield return new WaitForSecondsRealtime(Mathf.Min(after, 0.5f));

        yield return Darken(0f, 1f, settings.fadeOut);
        TakeOver();
        for (float t = 0f; t < 4f && settings.song != null && settings.song.loadState == AudioDataLoadState.Loading; t += Time.unscaledDeltaTime) yield return null;
        yield return null; // the first frame of another place is slow
        yield return null;
        yield return new WaitForSecondsRealtime(0.25f);
        if (settings.song != null) song.Play();
        loud = 1f;
        shown = true;
        yield return Darken(1f, 0f, settings.fadeIn);

        while (sinceShown < settings.choicesAfter) yield return null;
        lines.gameObject.SetActive(true);
        view.SetCursorLocked(false);
    }

    // ---- The picture ----

    private void TakeOver()
    {
        taken = true;
        Vector3 forward = border.forward;
        forward.y = 0f;
        Quaternion way = Quaternion.LookRotation(forward);
        stage = Instantiate(settings.stage, border.position + way * settings.place, way * Quaternion.Euler(0f, settings.turn, 0f), transform);
        PlayerSettings.FigureColor me = PlayerSettings.Chosen;
        if (together)
        {
            hikers.Add(WinHiker.Make(stage.host, isHost ? me : friendColor, false));
            hikers.Add(WinHiker.Make(stage.friend, isHost ? friendColor : me, true));
        }
        else hikers.Add(WinHiker.Make(stage.alone, me, false));

        // His own body hangs on the camera, which is somewhere else now.
        body.gameObject.SetActive(false);
        view.enabled = false;
        if (day != null) day.ShownHour = settings.hour;
        Look();
    }

    private void GiveBack()
    {
        if (!taken) return;
        taken = false;
        if (stage != null) Destroy(stage.gameObject);
        hikers.Clear();
        if (day != null) day.ShownHour = -1f;
        view.enabled = true;
        view.EffectOffset = Vector3.zero;
        body.gameObject.SetActive(true);
        foreach (CanvasGroup part in hud)
        {
            part.alpha = 1f;
            part.blocksRaycasts = true;
        }
        words.gameObject.SetActive(false);
        lines.gameObject.SetActive(false);
    }

    private void Look()
    {
        view.transform.SetPositionAndRotation(stage.view.position, stage.view.rotation);
        view.GetComponent<Camera>().fieldOfView = stage.fieldOfView;
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (song != null)
        {
            song.volume = Mathf.MoveTowards(song.volume, settings.songVolume * loud, settings.songVolume * dt / (loud > 0f ? 0.3f : SongFade));
            if (loud > 0f) GameSound.LowerForSong(settings.natureUnderSong);
        }
        foreach (CanvasGroup part in hud)
        {
            // The rest of the screen goes with the picture.
            if (leaving && !taken) break;
            part.alpha = 0f;
            part.blocksRaycasts = false;
        }
        if (!taken) return;
        Look();
        if (shown) sinceShown += dt;
        words.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.3f, sinceShown));
        lines.alpha = Mathf.MoveTowards(lines.alpha, lines.gameObject.activeSelf && !leaving ? 1f : 0f, dt / LinesFade);
        lines.blocksRaycasts = !leaving && lines.alpha > 0.5f;
        if (lines.gameObject.activeSelf && !leaving && !CoopChat.IsTyping)
        {
            MenuLine.ChooseWithKeys(keep);
            // Escape is the way back to the hike.
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) keep.onClick.Invoke();
        }
        foreach (WinHiker one in hikers) one.Dance(SongTime(), sinceShown, settings);
    }

    // Smoother than what the sound card says, which goes in steps.
    private float SongTime()
    {
        if (song == null || !song.isPlaying) return plays = plays + Time.unscaledDeltaTime;
        plays += Time.unscaledDeltaTime;
        float heard = song.time;
        if (Mathf.Abs(heard - plays) > 0.12f) plays = heard;
        else plays = Mathf.Lerp(plays, heard, 0.06f);
        return plays;
    }

    // ---- The screen ----

    private void MakeScreen()
    {
        // The stamina bar, the hotbar, the hints and the list of things to do.
        foreach (Component part in new Component[] { FindAnyObjectByType<StaminaUI>(), FindAnyObjectByType<InventoryUI>() })
        {
            Canvas canvas = part != null ? part.GetComponentInParent<Canvas>() : null;
            if (canvas == null) continue;
            if (!canvas.TryGetComponent(out CanvasGroup group)) group = canvas.gameObject.AddComponent<CanvasGroup>();
            hud.Add(group);
        }

        song = gameObject.AddComponent<AudioSource>();
        song.clip = settings.song;
        song.playOnAwake = false;
        song.loop = true; // it ends, they stand still for a moment, and it begins again
        song.spatialBlend = 0f;
        song.priority = 0;
        song.volume = 0f;
        song.SetKind(SoundKind.Music);

        words = MakeCanvas("Words", 20);
        Text like = menu.settingsPage.transform.Find("Title").GetComponent<Text>();
        Text title = Instantiate(like, words.transform);
        title.name = "Title";
        title.text = settings.text;
        title.fontSize = 150;
        title.alignment = TextAnchor.MiddleCenter;
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        title.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rect = title.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -52f);
        rect.sizeDelta = new Vector2(1400f, 170f);

        lines = MakeCanvas("Lines", 21);
        lines.gameObject.AddComponent<GraphicRaycaster>();
        keep = MakeLine("KEEP HIKING", -230f, () => StartCoroutine(KeepHiking()));
        MakeLine("MAIN MENU", 230f, () => StartCoroutine(GoToMenu()));
        lines.gameObject.SetActive(false);

        CanvasGroup dark = MakeCanvas("Black", 90);
        dark.alpha = 1f;
        black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        black.transform.SetParent(dark.transform, false);
        black.color = Color.clear;
        black.raycastTarget = false;
        black.rectTransform.anchorMin = Vector2.zero;
        black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = black.rectTransform.offsetMax = Vector2.zero;
    }

    private CanvasGroup MakeCanvas(string name, int order)
    {
        CanvasGroup group = PlayerThoughts.MakeCanvas(transform);
        group.name = name;
        group.GetComponent<Canvas>().sortingOrder = order;
        group.interactable = true;
        return group;
    }

    private Button MakeLine(string content, float aside, System.Action chosen)
    {
        Button line = CoopPage.CloneLine(menu.settingsButton, lines.transform, content, content, 42);
        RectTransform rect = (RectTransform)line.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(aside, 44f);
        line.navigation = new Navigation { mode = Navigation.Mode.Horizontal };
        line.onClick.AddListener(() =>
        {
            if (leaving || !shown || CoopChat.IsTyping) return;
            leaving = true;
            MenuSounds.Play(MenuSound.Press);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            chosen();
        });
        return line;
    }

    private IEnumerator Darken(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(seconds, 0.01f))
        {
            black.color = HixzStyle.Fade(Color.black, Mathf.SmoothStep(from, to, t));
            yield return null;
        }
        black.color = HixzStyle.Fade(Color.black, to);
    }

    // ---- Going on ----

    private IEnumerator KeepHiking()
    {
        loud = 0f;
        yield return Darken(0f, 1f, settings.fadeOut);
        GiveBack();
        view.SetCursorLocked(true);
        yield return null;
        yield return null;
        yield return Darken(1f, 0f, settings.fadeIn);
        while (song.volume > 0f) yield return null;
        player.ControlFactor = 1f;
        Destroy(gameObject);
    }

    // The menu saves the hike first, and then the friend hears that it stopped.
    private IEnumerator GoToMenu()
    {
        loud = 0f;
        yield return Darken(0f, 1f, settings.fadeOut);
        GiveBack();
        menu.LeaveForStartMenu();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        if (settings != null && settings.song != null) settings.song.UnloadAudioData();
    }
}
