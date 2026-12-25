using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The start menu: the title and a few lines of text, with the hiker on the hill of MenuStage behind it, filmed
// by the player's own camera. Settings and HIXZ Story are text in the sky, where the hiker points. Until the player chooses something, the hike itself stands still: no clock, rain, saving or
// player sounds. Lives in the day scene only, so it never shows between the summit and the night.
// Trailhead > Setup Start Menu makes it, and Trailhead > Show Start Menu In Editor turns it off for testing.
[DefaultExecutionOrder(-100)] // before everything that asks whether it is open
public class StartMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    // Set when the player goes back from the Escape menu; then it always shows.
    public static bool WasAskedFor { get; set; }

    public const string SkipKey = "Trailhead.SkipStartMenu";

    [Header("Look")]
    [Tooltip("The hill with the hiker. The camera, the pan and the hiker's color are set there.")]
    public MenuStage stage;
    [Tooltip("Put a picture here to show that instead of the hill.")]
    public Sprite picture;

    [Header("HIXZ Story page")]
    [TextArea(3, 14)] public string story = "The HIXZ story is coming soon.";

    [Header("Opening Settings and HIXZ Story")]
    [Tooltip("Seconds until the camera has arrived. How far it zooms is set on the Stage object.")]
    [Range(0.3f, 3f)] public float zoomSeconds = 0.9f;
    [Tooltip("Seconds for text to appear or disappear.")]
    [Range(0.05f, 1f)] public float textFade = 0.22f;

    [Header("Fading")]
    public float fadeIn = 1.6f;
    public float fadeOut = 0.8f, fadeIntoGame = 1.4f;

    [Header("References")]
    public PlayerMovement player;
    public CameraController cameraController;
    public SaveSystem saveSystem;
    public MenuMusic music;
    public DayNightCycle dayNight;
    public Rain rain;
    [Tooltip("Hidden while the menu is open.")]
    public Canvas[] hud;

    [Header("Parts")]
    public Canvas canvas;
    public Image pictureImage;
    [Tooltip("The dark left side.")]
    public Image shade;
    [Tooltip("The pages, of which one is shown at a time.")]
    public CanvasGroup lines;
    public CanvasGroup confirm, settingsPage, storyPage;
    public Selectable firstSetting;
    public Text storyText;
    public Image black;
    public Button continueButton, newButton, settingsButton, storyButton, quitButton, startOverButton, keepButton, settingsBackButton, storyBackButton;
    [Tooltip("What moves up when there is no hike to continue.")]
    public RectTransform otherButtons;
    public float buttonStep = 96f;

    private Transform view;
    private Camera cam;
    private Rigidbody body;
    private Renderer playerRenderer;
    private Vector3 startPosition, eyePosition;
    private Quaternion startRotation;
    private bool busy;
    private CanvasGroup page;
    private float zoomSpeed, shadeAlpha;

    // Where the player waits: a sheltered spot in the forest, for the sound of birds and leaves.
    private static readonly Vector3 WaitingPlace = new Vector3(-46f, 4.46f, 24f);

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsOpen = WasAskedFor = false;

    private void Awake()
    {
        bool skip = false;
#if UNITY_EDITOR
        skip = !WasAskedFor && UnityEditor.EditorPrefs.GetBool(SkipKey);
#endif
        WasAskedFor = false;
        IsOpen = !skip;
        canvas.gameObject.SetActive(IsOpen);
        stage.gameObject.SetActive(false);
        enabled = IsOpen;
        if (!IsOpen) return;

        view = cameraController.transform;
        cam = view.GetComponent<Camera>();
        eyePosition = view.localPosition;
        body = player.GetComponent<Rigidbody>();
        playerRenderer = player.GetComponent<Renderer>();
        startPosition = player.transform.position;
        startRotation = player.transform.rotation;

        player.ControlFactor = 0f;
        player.enabled = false;
        body.isKinematic = true;
        Place(WaitingPlace, startRotation);
        if (playerRenderer != null) playerRenderer.enabled = false;
        SetPlayerSounds(false);
        cameraController.enabled = false;
        foreach (Canvas part in hud) part.enabled = false;
        rain.enabled = false;
        dayNight.StandsStill = true;

        bool hasSave = SaveSystem.SavedScene != null;
        continueButton.gameObject.SetActive(hasSave);
        if (!hasSave) otherButtons.anchoredPosition += Vector2.up * buttonStep;
        continueButton.onClick.AddListener(() => Choose(Continue()));
        newButton.onClick.AddListener(() => { if (hasSave) Open(confirm); else Choose(NewHike()); });
        startOverButton.onClick.AddListener(() => Choose(NewHike()));
        keepButton.onClick.AddListener(() => Open(lines));
        storyText.text = story;
        storyButton.onClick.AddListener(() => Open(storyPage));
        settingsButton.onClick.AddListener(() => Open(settingsPage));
        foreach (Button back in new[] { settingsBackButton, storyBackButton }) back.onClick.AddListener(() => Open(lines));
        quitButton.onClick.AddListener(PauseMenu.QuitGame);

        shadeAlpha = shade.color.a;
        foreach (CanvasGroup one in Pages) one.alpha = one == lines ? 1f : 0f;
        Open(lines);
        ShowPages(0f);
        music.Begin();
        pictureImage.gameObject.SetActive(picture != null);
        if (picture != null)
        {
            pictureImage.sprite = picture;
            pictureImage.GetComponent<AspectRatioFitter>().aspectRatio = picture.rect.width / picture.rect.height;
        }
        SetBlack(1f);
    }

    private IEnumerator Start()
    {
        AudioListener.pause = false;
        cameraController.SetCursorLocked(false);
        dayNight.Hour = picture == null ? stage.hour : dayNight.StartHour;
        if (picture == null) stage.Begin(cam);
        MeasureText();
        yield return null; // the first frame of a scene is slow
        yield return null;
        if (!busy) yield return Fade(1f, 0f, fadeIn);
    }

    private void OnDestroy() => IsOpen = false;

    private void LateUpdate()
    {
        if (!IsOpen) return;
        MeasureText();
        MoveToPage();
        EventSystem.current.sendNavigationEvents = !KeyRow.IsListening; // or the new key would also choose another line
        Keyboard keys = Keyboard.current;
        if (keys == null || busy || KeyRow.IsListening) return;
        if (keys.escapeKey.wasPressedThisFrame && page != lines) Open(lines);

        // The first press of an arrow key chooses the first line; after that Unity moves the choice.
        GameObject chosen = EventSystem.current.currentSelectedGameObject;
        if (chosen != null && chosen.activeInHierarchy) return;
        if (!keys.downArrowKey.wasPressedThisFrame && !keys.upArrowKey.wasPressedThisFrame && !keys.sKey.wasPressedThisFrame && !keys.wKey.wasPressedThisFrame) return;
        Selectable first = page == confirm ? keepButton : page == storyPage ? storyBackButton : page == settingsPage ? firstSetting : newButton;
        EventSystem.current.SetSelectedGameObject(first.gameObject);
    }

    // The hiker stays to the right of the widest line, on every screen.
    private void MeasureText()
    {
        RectTransform widest = (RectTransform)continueButton.transform;
        stage.TextEdge = widest.TransformPoint(widest.rect.max).x / Screen.width;

        float canvasWidth = ((RectTransform)canvas.transform).rect.width;
        foreach (CanvasGroup one in new[] { settingsPage, storyPage })
        {
            RectTransform rect = (RectTransform)one.transform;
            stage.PageWidth = rect.rect.width;
            rect.anchoredPosition = new Vector2(stage.PageLeft(rect.rect.width, canvasWidth), rect.anchoredPosition.y);
        }
    }

    private CanvasGroup[] Pages => new[] { lines, confirm, settingsPage, storyPage };
    private bool InTheSky => page == settingsPage || page == storyPage;

    // The camera, the hiker and the text can all turn around at any moment, so clicking fast is fine.
    private void MoveToPage()
    {
        stage.Zoom = Mathf.SmoothDamp(stage.Zoom, InTheSky ? 1f : 0f, ref zoomSpeed, zoomSeconds * 0.28f);
        stage.hiker.Pointing = InTheSky;
        shade.color = HixzStyle.Fade(shade.color, shadeAlpha * (1f - 0.75f * Mathf.Clamp01(stage.Zoom)));
        ShowPages(Time.deltaTime / textFade);
    }

    // The old text goes first, and the new text comes when the camera is almost there.
    private void ShowPages(float step)
    {
        foreach (CanvasGroup one in Pages)
        {
            bool show = one == page && (InTheSky ? stage.Zoom > 0.6f : stage.Zoom < 0.4f);
            one.alpha = Mathf.MoveTowards(one.alpha, show ? 1f : 0f, step);
            one.blocksRaycasts = one == page && one.alpha > 0.3f;
            one.gameObject.SetActive(one == page || one.alpha > 0f);
        }
    }

    private void Open(CanvasGroup next)
    {
        if (busy) return;
        if (page == settingsPage) PlayerPrefs.Save();
        page = next;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Choose(IEnumerator what)
    {
        if (busy) return;
        busy = true;
        StopAllCoroutines();
        StartCoroutine(what);
    }

    private IEnumerator Continue()
    {
        music.FadeAway();
        yield return Fade(black.color.a, 1f, fadeOut);
        string scene = SaveSystem.SavedScene;
        if (scene != null && scene != SceneManager.GetActiveScene().name && Application.CanStreamedLevelBeLoaded(scene))
        {
            SceneManager.LoadScene(scene);
            yield break;
        }
        yield return Begin();
    }

    private IEnumerator NewHike()
    {
        music.FadeAway();
        yield return Fade(black.color.a, 1f, fadeOut);
        SaveSystem.StartOver();
        yield return Begin();
    }

    // Everything back as the scene has it, then the save on top of that, all while the screen is black.
    private IEnumerator Begin()
    {
        Place(startPosition, startRotation);
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        player.enabled = true;
        if (playerRenderer != null) playerRenderer.enabled = true;
        view.localPosition = eyePosition;
        cameraController.enabled = true;
        cameraController.Pitch = 0f;
        rain.enabled = true;
        dayNight.StandsStill = false;
        dayNight.Hour = dayNight.StartHour;
        stage.End();
        music.End();
        pictureImage.gameObject.SetActive(false);
        foreach (Transform part in canvas.transform) part.gameObject.SetActive(part == black.transform);
        IsOpen = false;
        saveSystem.Begin();
        yield return new WaitForFixedUpdate(); // so the player stands on the ground
        yield return null;

        SetPlayerSounds(true);
        cameraController.SetCursorLocked(true);
        foreach (Canvas part in hud) part.enabled = true;
        player.ControlFactor = 1f;
        yield return Fade(1f, 0f, fadeIntoGame);
        canvas.gameObject.SetActive(false);
    }

    private void Place(Vector3 position, Quaternion rotation)
    {
        player.transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
    }

    // Breathing fades in by itself afterwards.
    private void SetPlayerSounds(bool on)
    {
        BreathingSystem breathing = player.GetComponent<BreathingSystem>();
        breathing.enabled = on;
        breathing.calmSource.volume = breathing.heavySource.volume = 0f;
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds)
        {
            SetBlack(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }
        SetBlack(to);
    }

    // The sound fades along.
    private void SetBlack(float amount)
    {
        black.color = new Color(0f, 0f, 0f, amount);
        black.raycastTarget = busy;
        AudioListener.volume = GameSettings.MasterVolume * GameSettings.MasterVolume * (1f - amount);
    }
}
