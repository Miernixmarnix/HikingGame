using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The start menu: the title and a few lines of text, with the hiker on the hill of MenuStage behind it, filmed
// by the player's own camera. Settings, HIXZ Story and the question before a new hike are text in the sky, where
// the hiker points. Until the player chooses something, the hike itself stands still: no clock, rain, saving
// or player sounds. Lives in the day scene only, so it never shows between the summit and the night.
// Trailhead > Setup Start Menu makes it, and in the Editor Play always begins here (see PlayFromMenu).
[DefaultExecutionOrder(-100)] // before everything that asks whether it is open
public class StartMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    // Set when the player goes back from the Escape menu; then it always shows.
    public static bool WasAskedFor { get; set; }

    public const string SkipKey = "Trailhead.SkipStartMenu", StartKey = "Trailhead.NewHikesStartIn", Here = "here";

    [Header("A new hike")]
    [Tooltip("The scene where a new hike begins. Empty = this scene.")]
    public string newHikeScene = "ArubaStartScene";

    [Header("Look")]
    [Tooltip("The hill with the hiker. The camera, the pan and the hiker's color are set there.")]
    public MenuStage stage;
    [Tooltip("Put a picture here to show that instead of the hill.")]
    public Sprite picture;

    [Tooltip("The middle of the row with the player colors: 0, 0 = the top left corner of the screen and 1, 1 = the bottom right one.")]
    public Vector2 colorRow = new Vector2(0.69f, 0.88f);

    [Header("HIXZ Story page")]
    [Tooltip("An empty line starts a new paragraph.")]
    [TextArea(3, 24)] public string story =
        "Hello, my name is Marnix, and I've loved outdoorsy adventure for as long as I can remember. My family is very active, and we used to hike for hours around Europe and Aruba. That's what sparked it all.\n\n" +
        "When I was 14, I started HIXZ to share that feeling with others. Now I guide tourists and locals on hikes all over Aruba, and I film the trails so everyone can see how beautiful this island is.\n\n" +
        "I love nature, so I respect it. We pick up trash along the trails and the coast, and we try to leave every place nicer than we found it.\n\n" +
        "This game is made from true experiences and feelings I've had out there, plus some things I've always thought would be awesome to put into a game.\n\n" +
        "My goal is to grow the hiking community on Aruba and share it with people all over the world.\n\n" +
        "Now go hop into nature and enjoy your hiking adventure!";
    [Tooltip("A quiet line under the story. Empty = no line.")]
    public string creditLine = "Designed and narrated by Marnix, hiking guide on Aruba";
    [Tooltip("The row under it. A click opens the address in the player's own browser.")]
    public Link[] links =
    {
        new Link { name = "hixzofficial.com", address = "https://hixzofficial.com" },
        new Link { name = "TikTok", address = "https://www.tiktok.com/@hixzofficial" },
        new Link { name = "Instagram", address = "https://www.instagram.com/hixzofficial/" },
        new Link { name = "YouTube", address = "https://www.youtube.com/@hixzofficial" },
        new Link { name = "Facebook", address = "https://www.facebook.com/profile.php?id=61560405287193" },
    };

    [System.Serializable]
    public class Link
    {
        public string name, address;
    }

    [Header("Opening a page")]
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
    public Text storyText, creditText;
    public ScrollRect storyScroll;
    [Tooltip("Copied for every link.")]
    public Button linkTemplate;
    public Image black;
    public Button continueButton, newButton, settingsButton, storyButton, quitButton, startOverButton, keepButton, settingsBackButton, storyBackButton;
    [Tooltip("What moves up when there is no hike to continue.")]
    public RectTransform otherButtons;
    public float buttonStep = 96f;

    private Transform view;
    private Camera cam;
    private Rigidbody body;
    private Vector3 startPosition, eyePosition;
    private Quaternion startRotation;
    private bool busy;
    private CanvasGroup page;
    private CanvasGroup[] pages, skyPages;
    private CoopPage coop;
    private float zoomSpeed, shadeAlpha;

    // Where the player waits: a sheltered spot in the forest, for the sound of birds and leaves.
    private static readonly Vector3 WaitingPlace = new Vector3(-46f, 4.46f, 24f);

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = WasAskedFor = false;
        OpenAddress = Application.OpenURL;
    }

    // Tests put something else here, to see the address without a browser opening.
    public static System.Action<string> OpenAddress { get; set; } = Application.OpenURL;

    private void Awake()
    {
        bool skip = false;
#if UNITY_EDITOR
        skip = !WasAskedFor && UnityEditor.EditorPrefs.GetBool(SkipKey);
#endif
        WasAskedFor = false;
        CoopGame.HikeIsOver();
        IsOpen = !skip;
        canvas.gameObject.SetActive(IsOpen);
        stage.gameObject.SetActive(false);
        enabled = IsOpen;
        if (!IsOpen) return;

        view = cameraController.transform;
        cam = view.GetComponent<Camera>();
        eyePosition = view.localPosition;
        body = player.GetComponent<Rigidbody>();
        startPosition = player.transform.position;
        startRotation = player.transform.rotation;

        player.ControlFactor = 0f;
        player.enabled = false;
        body.isKinematic = true;
        Place(WaitingPlace, startRotation);
        SetPlayerSounds(false);
        cameraController.enabled = false;
        foreach (Canvas part in hud) part.enabled = false;
        rain.enabled = false;
        dayNight.StandsStill = true;

        bool hasSave = SaveSystem.SavedScene != null;
        continueButton.gameObject.SetActive(hasSave);
        if (!hasSave) otherButtons.anchoredPosition += Vector2.up * buttonStep;
        continueButton.onClick.AddListener(() => Choose(Continue()));
        newButton.onClick.AddListener(() => { if (hasSave) Open(confirm, MenuSound.Start); else Choose(NewHike()); });
        // Only once the question is fully there, so a double click on START never costs a hike.
        startOverButton.onClick.AddListener(() => { if (confirm.alpha >= 1f) Choose(NewHike()); });
        keepButton.onClick.AddListener(() => Open(lines, MenuSound.Back));
        FillStory();
        storyButton.onClick.AddListener(() => { if (page != storyPage) storyScroll.verticalNormalizedPosition = 1f; Open(storyPage, MenuSound.Press); });
        settingsButton.onClick.AddListener(() => Open(settingsPage, MenuSound.Press));
        foreach (Button back in new[] { settingsBackButton, storyBackButton }) back.onClick.AddListener(() => Open(lines, MenuSound.Back));
        quitButton.onClick.AddListener(() => { if (!busy) StartCoroutine(PauseMenu.Quit(() => busy = true)); });

        // HIKE TOGETHER, above SETTINGS.
        RectTransform settingsLine = (RectTransform)settingsButton.transform, storyLine = (RectTransform)storyButton.transform;
        Vector2 step = storyLine.anchoredPosition - settingsLine.anchoredPosition;
        Button together = CoopPage.CloneLine(settingsButton, otherButtons, "TogetherButton", "HIKE TOGETHER", settingsButton.GetComponent<MenuLine>().label.fontSize);
        ((RectTransform)together.transform).anchoredPosition = settingsLine.anchoredPosition;
        together.transform.SetAsFirstSibling();
        settingsLine.anchoredPosition += step;
        storyLine.anchoredPosition += step;
        coop = CoopPage.Make(settingsPage, settingsBackButton, "HIKE TOGETHER", true);
        coop.Back = () => Open(lines, MenuSound.Back);
        coop.Begin = fromTheBeginning => Choose(HikeTogether(fromTheBeginning));
        together.onClick.AddListener(() => { Open(coop.Group, MenuSound.Press); coop.Open(); });

        shadeAlpha = shade.color.a;
        ColorRow.MakeAt(lines, continueButton.GetComponent<MenuLine>().label, colorRow);
        pages = new[] { lines, confirm, settingsPage, storyPage, coop.Group };
        skyPages = new[] { confirm, settingsPage, storyPage, coop.Group };
        foreach (CanvasGroup one in pages) one.alpha = one == lines ? 1f : 0f;
        Open(CoopGame.Notice != null ? coop.Group : lines); // when the friend stopped, it says so there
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
        if (busy) return;
        Keyboard keys = Keyboard.current;
        if (keys != null && keys.escapeKey.wasPressedThisFrame && !KeyRow.IsListening && page != lines)
        {
            if (page == coop.Group) coop.StepBack();
            else Open(lines, MenuSound.Back);
        }
        MenuLine.ChooseWithKeys(page == confirm ? keepButton : page == storyPage ? storyBackButton : page == settingsPage ? firstSetting : page == coop.Group ? coop.First : newButton);
    }

    // The hiker stays to the right of the widest line, on every screen.
    private void MeasureText()
    {
        RectTransform widest = (RectTransform)continueButton.transform;
        stage.TextEdge = widest.TransformPoint(widest.rect.max).x / Screen.width;

        float canvasWidth = ((RectTransform)canvas.transform).rect.width;
        foreach (CanvasGroup one in skyPages)
        {
            RectTransform rect = (RectTransform)one.transform;
            rect.anchoredPosition = new Vector2(stage.PageLeft(rect.rect.width, canvasWidth), rect.anchoredPosition.y);
        }
        if (page == storyPage) FitStory();
        if (InTheSky || stage.PageWidth <= 0f) stage.PageWidth = ((RectTransform)(InTheSky ? page : settingsPage).transform).rect.width;
    }

    // ---- The HIXZ Story page ----

    private const int StorySize = 26, SmallestLetters = 15;     // units of the canvas, and pixels on the screen
    private const float LinkGap = 30f, StoryFade = 36f;

    private void FillStory()
    {
        // The empty lines between the paragraphs are half as high as a line of text.
        storyText.text = story.Trim().Replace("\r", "").Replace("\n\n", $"\n<size={StorySize / 2}>\n</size>");
        creditText.text = creditLine;

        Button before = null;
        float left = 0f;
        foreach (Link link in links)
        {
            string address = link.address.Trim();
            if (!address.StartsWith("https://") && !address.StartsWith("http://"))
            {
                Debug.LogWarning($"StartMenu: the link '{link.name}' needs an address that starts with https://, so it isn't shown.", this);
                continue;
            }
            Button button = Instantiate(linkTemplate, linkTemplate.transform.parent);
            button.name = link.name;
            Text label = button.GetComponent<MenuLine>().label;
            label.text = link.name;
            RectTransform rect = (RectTransform)button.transform;
            rect.anchoredPosition += Vector2.right * left;
            rect.sizeDelta = new Vector2(label.preferredWidth + LinkGap, rect.sizeDelta.y);
            left += rect.sizeDelta.x;
            button.onClick.AddListener(() => { if (storyPage.alpha < 1f) return; MenuSounds.Play(MenuSound.Press); OpenAddress(address); });

            // Left and right along the row, and down to BACK.
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = before, selectOnDown = storyBackButton };
            if (before == null) storyBackButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = button };
            else
            {
                Navigation navigation = before.navigation;
                navigation.selectOnRight = button;
                before.navigation = navigation;
            }
            before = button;
            button.gameObject.SetActive(true);
        }
    }

    // In a very small window the letters stay big enough to read, and then the text can be scrolled.
    private void FitStory()
    {
        storyText.fontSize = Mathf.Clamp(Mathf.CeilToInt(SmallestLetters * 1080f / Screen.height), StorySize, StorySize * 2);
        RectTransform text = storyText.rectTransform;
        float height = storyText.preferredHeight, room = storyScroll.viewport.rect.height;
        if (!Mathf.Approximately(text.sizeDelta.y, height)) text.sizeDelta = new Vector2(text.sizeDelta.x, height);
        bool scrolls = height > room + 1f;
        storyScroll.vertical = scrolls;

        // Fades out where there is more text, and is whole at the beginning and the end.
        RectMask2D edge = storyScroll.viewport.GetComponent<RectMask2D>();
        float above = Mathf.Max(text.anchoredPosition.y, 0f), below = Mathf.Max(height - room - above, 0f);
        edge.softness = new Vector2Int(0, scrolls ? (int)StoryFade : 0);
        edge.padding = new Vector4(-10f, -Mathf.Max(StoryFade - below, 0f), -10f, -Mathf.Max(StoryFade - above, 0f));
    }

    private bool InTheSky => page != lines;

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
        foreach (CanvasGroup one in pages)
        {
            bool show = one == page && (InTheSky ? stage.Zoom > 0.6f : stage.Zoom < 0.4f);
            one.alpha = Mathf.MoveTowards(one.alpha, show ? 1f : 0f, step);
            one.blocksRaycasts = one == page && one.alpha > 0.3f;
            one.gameObject.SetActive(one == page || one.alpha > 0f);
        }
    }

    private void Open(CanvasGroup next, MenuSound sound)
    {
        if (!busy && page != next) MenuSounds.Play(sound);
        Open(next);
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
        MenuSounds.Play(MenuSound.Start);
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
        HikeStart.IsNew = true;
        string scene = FirstScene;
        if (scene != null) SceneManager.LoadScene(scene);
        else yield return Begin();
    }

    // For the test bot, instead of clicking.
    public void OpenTogether() => Open(coop.Group);
    public void BeginTogether() => coop.Begin(true);

    // The hike alone and its save stay as they are.
    private IEnumerator HikeTogether(bool fromTheBeginning)
    {
        music.FadeAway();
        if (CoopGame.IsHost) CoopGame.BeginHike();
        yield return Fade(black.color.a, 1f, fadeOut);
        if (CoopGame.Now == CoopGame.Phase.Off)
        {
            // It ended in this very moment.
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            yield break;
        }
        CoopGame.JoinHike();
        HikeStart.IsNew = fromTheBeginning;
        SceneManager.LoadScene(CoopGame.Lot);
    }

    // In the Editor, Trailhead > New Hikes Start In chooses.
    // Null = right here.
    private string FirstScene
    {
        get
        {
            string scene = newHikeScene;
#if UNITY_EDITOR
            string chosen = UnityEditor.EditorPrefs.GetString(StartKey);
            if (chosen == Here) return null;
            if (chosen != "") scene = chosen.Split(' ')[0]; // what is behind it is for TestStart
#endif
            return !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene) ? scene : null;
        }
    }

    // Everything back as the scene has it, then the save on top of that, all while the screen is black.
    private IEnumerator Begin()
    {
        Place(startPosition, startRotation);
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        player.enabled = true;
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
