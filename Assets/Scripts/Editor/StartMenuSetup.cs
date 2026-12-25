using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Makes the start menu in the day scene: the title and the lines of text on a darker left side, with the
// hiker on his hill behind them (see MenuStageBuilder). Safe to run again: everything is made anew, and the
// settings on StartMenu and MenuStage are kept.
public static class StartMenuSetup
{
    private const float Left = 96f, TitleTop = 84f, FirstLine = 352f, LineStep = 100f, SmallStep = 66f;
    private const int TitleSize = 158, LineSize = 72, SmallSize = 42;
    private const string SongPath = "Assets/Audio/Music/leberch-soundscape-ambient-254540.mp3";
    private const string SwitchPath = "Trailhead/Show Start Menu In Editor";

    [MenuItem("Trailhead/Setup Start Menu")]
    public static void Setup()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        PauseMenu pause = Object.FindAnyObjectByType<PauseMenu>();
        DayNightCycle dayNight = Object.FindAnyObjectByType<DayNightCycle>();
        if (EditorApplication.isPlaying || player == null || pause == null || dayNight == null || dayNight.sun == null || dayNight.scenery == null)
        {
            Debug.LogError("[Start Menu] Stop Play mode, open the day scene, and run Trailhead > Setup Pause Menu first.");
            return;
        }

        StartMenu menu = Object.FindAnyObjectByType<StartMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            menu = new GameObject("StartMenu").AddComponent<StartMenu>();
            Undo.RegisterCreatedObjectUndo(menu.gameObject, "Setup Start Menu");
        }
        Undo.RecordObject(menu, "Setup Start Menu");
        foreach (Transform old in menu.transform.Cast<Transform>().Where(t => t.GetComponent<MenuStage>() == null && t.GetComponent<MenuMusic>() == null).ToArray()) Undo.DestroyObjectImmediate(old.gameObject);

        menu.player = player;
        menu.cameraController = player.GetComponentInChildren<CameraController>();
        menu.saveSystem = Object.FindAnyObjectByType<SaveSystem>();
        menu.dayNight = dayNight;
        menu.rain = Object.FindAnyObjectByType<Rain>();
        menu.hud = new Component[] { Object.FindAnyObjectByType<StaminaUI>(), Object.FindAnyObjectByType<InventoryUI>() }.Where(c => c != null).Select(c => c.GetComponentInParent<Canvas>()).ToArray();
        Connect(pause);
        BuildScreen(menu);
        menu.music = AddMusic(menu);
        menu.stage = MenuStageBuilder.Build(menu);

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Debug.Log("[Start Menu] The start menu is ready. Save the scene to keep it.", menu);
    }

    // The Escape menu is made anew by its own tool, and then this one has to know about it.
    internal static void Connect(PauseMenu pause)
    {
        StartMenu menu = Object.FindAnyObjectByType<StartMenu>(FindObjectsInactive.Include);
        if (menu == null) return;
        Undo.RecordObject(menu, "Connect Pause Menu");
        menu.pauseMenu = pause;
        EditorUtility.SetDirty(menu);
    }

    private static MenuMusic AddMusic(StartMenu menu)
    {
        MenuMusic music = menu.GetComponentInChildren<MenuMusic>(true);
        if (music == null)
        {
            music = new GameObject("Music").AddComponent<MenuMusic>();
            Undo.RegisterCreatedObjectUndo(music.gameObject, "Setup Start Menu");
            music.transform.SetParent(menu.transform, false);
        }
        if (music.song != null) return music;

        // Kept packed in memory, a few MB instead of almost 100, and loaded while the menu is already there.
        AudioImporter importer = AssetImporter.GetAtPath(SongPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[Start Menu] {SongPath} is missing, so the menu has no music. Put a song in the Music object.");
            return music;
        }
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        settings.preloadAudioData = false;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = true;
        importer.SaveAndReimport();
        Undo.RecordObject(music, "Setup Start Menu");
        music.song = AssetDatabase.LoadAssetAtPath<AudioClip>(SongPath);
        EditorUtility.SetDirty(music);
        return music;
    }

    // Only for pressing Play in the Editor, and only on this computer. A real game always shows it.
    [MenuItem(SwitchPath)]
    private static void Switch() => EditorPrefs.SetBool(StartMenu.SkipKey, !EditorPrefs.GetBool(StartMenu.SkipKey));

    [MenuItem(SwitchPath, true)]
    private static bool ShowSwitch()
    {
        Menu.SetChecked(SwitchPath, !EditorPrefs.GetBool(StartMenu.SkipKey));
        return true;
    }

    private static void BuildScreen(StartMenu menu)
    {
        Canvas canvas = UIBuilder.MakeCanvas("StartMenuCanvas", 90); // below the Settings page
        canvas.transform.SetParent(menu.transform, false);
        menu.canvas = canvas;
        Transform root = canvas.transform;

        // Fills the screen without stretching. Only used when the menu has a picture.
        menu.pictureImage = UIBuilder.MakeImage("Picture", root, Color.white);
        AspectRatioFitter fitter = menu.pictureImage.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        menu.pictureImage.gameObject.SetActive(false);

        System.Random random = new System.Random(1);
        // The left side is darker, and that fades out before the hiker.
        Image shade = UIBuilder.MakeImage("Shade", root, new Color(0.02f, 0.035f, 0.03f, 0.9f));
        shade.sprite = HudSetup.DrawSprite("SideShade", 128, 0f, p =>
        {
            float across = Mathf.Clamp01(p.x / 126f + 0.5f), left = 1f - across * across * (3f - 2f * across);
            // A little noise, or the dark would show stripes in the evening sky.
            return new Vector2(1f, (left - 0.5f + (float)(random.NextDouble() - 0.5) / 128f * left) / HudSetup.Sharpness);
        }, 0f);
        UIBuilder.Stretch(shade.rectTransform);
        shade.rectTransform.anchorMax = new Vector2(0.56f, 1f);

        RectTransform lines = UIBuilder.MakeRect("Lines", root);
        UIBuilder.Stretch(lines);
        menu.lines = lines.gameObject;

        // One word in two colors.
        Text trail = MakeText("Trail", lines, "TRAIL", TitleSize, HixzStyle.TrailGreen, 0f);
        Text head = MakeText("Head", lines, "HEAD", TitleSize, Color.white, 0f);
        Place(trail.rectTransform, Left - 6f, TitleTop, trail.preferredWidth, TitleSize * 1.2f);
        Place(head.rectTransform, Left - 6f + trail.preferredWidth, TitleTop, head.preferredWidth, TitleSize * 1.2f);

        menu.buttonStep = LineStep;
        menu.newButton = MakeLine("StartButton", lines, "START", FirstLine, LineSize);
        menu.continueButton = MakeLine("ContinueButton", lines, "CONTINUE", FirstLine + LineStep, LineSize);
        menu.otherButtons = UIBuilder.MakeRect("OtherLines", lines);
        Place(menu.otherButtons, 0f, FirstLine + LineStep * 2f + 14f, 600f, SmallStep * 2f);
        menu.settingsButton = MakeLine("SettingsButton", menu.otherButtons, "SETTINGS", 0f, SmallSize);
        menu.storyButton = MakeLine("StoryButton", menu.otherButtons, "HIXZ STORY", SmallStep, SmallSize);
        menu.quitButton = MakeLine("QuitButton", lines, "QUIT", 0f, 26);
        RectTransform quit = (RectTransform)menu.quitButton.transform;
        quit.anchorMin = quit.anchorMax = quit.pivot = Vector2.zero;
        quit.anchoredPosition = new Vector2(Left - Pad, 52f);

        // Room for a logo: put a picture in this Image and switch the object on.
        Image logo = UIBuilder.MakeImage("LogoSpot", root, Color.white);
        logo.preserveAspect = true;
        logo.rectTransform.anchorMin = logo.rectTransform.anchorMax = logo.rectTransform.pivot = new Vector2(1f, 0f);
        logo.rectTransform.anchoredPosition = new Vector2(-48f, 48f);
        logo.rectTransform.sizeDelta = new Vector2(150f, 150f);
        logo.gameObject.SetActive(false);

        menu.confirm = PauseMenuSetup.MakePanel("Confirm", root, "New hike", 330, out Transform page);
        MakePageText(page, "This starts over at the beginning.\nYour current hike will be lost.", 14f, 84f);
        menu.startOverButton = PauseMenuSetup.MakeButton("StartOverButton", page, "Start over", 127f, 1);
        menu.keepButton = PauseMenuSetup.MakeButton("KeepButton", page, "Keep my hike", 238f, 2);
        UseKeyboard(menu.startOverButton, menu.keepButton);
        menu.confirm.SetActive(false);

        menu.storyPage = PauseMenuSetup.MakePanel("StoryPage", root, "HIXZ story", 420, out page, 590);
        menu.storyText = MakePageText(page, menu.story, 20f, 280f);
        menu.storyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        menu.storyBackButton = PauseMenuSetup.MakeButton("BackButton", page, "Back", 332f, 0);
        UseKeyboard(menu.storyBackButton);
        menu.storyPage.SetActive(false);

        menu.black = UIBuilder.MakeImage("Black", root, Color.clear);
        UIBuilder.Stretch(menu.black.rectTransform);
    }

    private static Text MakePageText(Transform page, string content, float top, float height)
    {
        Text text = UIBuilder.MakeText("Text", page, content, 26, FontStyle.Bold, TextAnchor.MiddleCenter);
        UIBuilder.AddShadow(text, 0.45f, 1.5f);
        UIBuilder.PlaceFromTop(text.rectTransform, top, 500f, height);
        return text;
    }

    private const float Pad = 24f; // around a line, so it's easy to hit

    // Big plain letters, with a thin black line around them if 'line' is more than 0.
    private static Text MakeText(string name, Transform parent, string content, int size, Color color, float line)
    {
        Text text = UIBuilder.MakeText(name, parent, content, size, FontStyle.Normal, TextAnchor.MiddleLeft);
        text.font = UIBuilder.TitleFont;
        text.color = color;
        if (line <= 0f) return text;
        Outline outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        outline.effectDistance = new Vector2(line, line) * 0.7f;
        outline.useGraphicAlpha = true;
        return text;
    }

    private static Button MakeLine(string name, Transform parent, string content, float top, int size)
    {
        Image area = UIBuilder.MakeImage(name, parent, Color.clear);
        area.raycastTarget = true;
        Text label = MakeText("Label", area.transform, content, size, Color.white, Mathf.Clamp(size * 0.045f, 1.5f, 3.2f));
        Place(area.rectTransform, Left - Pad, top, label.preferredWidth + Pad * 2f, size * 1.36f);
        UIBuilder.Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(Pad, 0f);

        Button button = area.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        area.gameObject.AddComponent<MenuLine>().label = label;
        return button;
    }

    private static void UseKeyboard(params Button[] buttons)
    {
        foreach (Button button in buttons) button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
    }

    // From the top left corner.
    private static void Place(RectTransform rect, float left, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(left, -top);
        rect.sizeDelta = new Vector2(width, height);
    }
}
