using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Makes the start menu in the day scene: the title and the lines of text on a darker left side, with the
// hiker on his hill behind them (see MenuStageBuilder), the pages as text in the sky, and the
// music. Safe to run again: everything is made anew, and the
// settings on StartMenu, its Stage and its Music are kept.
public static class StartMenuSetup
{
    private const float TitleTop = 84f, FirstLine = TextMenu.FirstLine, LineStep = 100f, SmallStep = TextMenu.SmallStep;
    private const int TitleSize = 158;
    private const string SongPath = "Assets/Audio/Music/leberch-soundscape-ambient-254540.mp3";
    private const string SwitchPath = "Trailhead/Show Start Menu In Editor";

    [MenuItem("Trailhead/Setup Start Menu")]
    public static void Setup()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        DayNightCycle dayNight = Object.FindAnyObjectByType<DayNightCycle>();
        if (EditorApplication.isPlaying || player == null || dayNight == null || dayNight.sun == null || dayNight.scenery == null)
        {
            Debug.LogError("[Start Menu] Stop Play mode first, and open the day scene.");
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
        BuildScreen(menu);
        menu.music = AddMusic(menu);
        menu.stage = MenuStageBuilder.Build(menu);

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Debug.Log("[Start Menu] The start menu is ready. Save the scene to keep it.", menu);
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
        Canvas canvas = UIBuilder.MakeCanvas("StartMenuCanvas", 90);
        canvas.transform.SetParent(menu.transform, false);
        menu.canvas = canvas;
        Transform root = canvas.transform;

        // Fills the screen without stretching. Only used when the menu has a picture.
        menu.pictureImage = UIBuilder.MakeImage("Picture", root, Color.white);
        AspectRatioFitter fitter = menu.pictureImage.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        menu.pictureImage.gameObject.SetActive(false);

        Image shade = menu.shade = TextMenu.MakeShade(root);
        UIBuilder.Stretch(shade.rectTransform);
        shade.rectTransform.anchorMax = new Vector2(0.56f, 1f); // it fades out before the hiker

        RectTransform lines = UIBuilder.MakeRect("Lines", root);
        UIBuilder.Stretch(lines);
        menu.lines = lines.gameObject.AddComponent<CanvasGroup>();

        // One word in two colors.
        Text trail = TextMenu.MakeText("Trail", lines, "TRAIL", TitleSize, HixzStyle.TrailGreen, 0f);
        Text head = TextMenu.MakeText("Head", lines, "HEAD", TitleSize, Color.white, 0f);
        TextMenu.Place(trail.rectTransform, TextMenu.Left - 6f, TitleTop, trail.preferredWidth, TitleSize * 1.2f);
        TextMenu.Place(head.rectTransform, TextMenu.Left - 6f + trail.preferredWidth, TitleTop, head.preferredWidth, TitleSize * 1.2f);

        menu.buttonStep = LineStep;
        menu.newButton = TextMenu.MakeLine("StartButton", lines, "START", FirstLine, TextMenu.LineSize);
        menu.continueButton = TextMenu.MakeLine("ContinueButton", lines, "CONTINUE", FirstLine + LineStep, TextMenu.LineSize);
        menu.otherButtons = UIBuilder.MakeRect("OtherLines", lines);
        TextMenu.Place(menu.otherButtons, 0f, FirstLine + LineStep * 2f + 14f, 600f, SmallStep * 2f);
        menu.settingsButton = TextMenu.MakeLine("SettingsButton", menu.otherButtons, "SETTINGS", 0f, TextMenu.SmallSize);
        menu.storyButton = TextMenu.MakeLine("StoryButton", menu.otherButtons, "HIXZ STORY", SmallStep, TextMenu.SmallSize);
        menu.quitButton = TextMenu.MakeLine("QuitButton", lines, "QUIT", 0f, 26);
        RectTransform quit = (RectTransform)menu.quitButton.transform;
        quit.anchorMin = quit.anchorMax = quit.pivot = Vector2.zero;
        quit.anchoredPosition = new Vector2(TextMenu.Left - TextMenu.Pad, 52f);

        // Room for a logo: put a picture in this Image and switch the object on.
        Image logo = UIBuilder.MakeImage("LogoSpot", root, Color.white);
        logo.preserveAspect = true;
        logo.rectTransform.anchorMin = logo.rectTransform.anchorMax = logo.rectTransform.pivot = new Vector2(1f, 0f);
        logo.rectTransform.anchoredPosition = new Vector2(-48f, 48f);
        logo.rectTransform.sizeDelta = new Vector2(150f, 150f);
        logo.gameObject.SetActive(false);

        BuildQuestion(menu, root);
        RectTransform settings = TextMenu.MakeSettings(root, out menu.settingsBackButton, out menu.firstSetting);
        menu.settingsPage = settings.GetComponent<CanvasGroup>();
        BuildStory(menu, root);

        menu.black = UIBuilder.MakeImage("Black", root, Color.clear);
        UIBuilder.Stretch(menu.black.rectTransform);
    }

    private const float StoryWidth = 800f, StoryTop = 98f, StoryRoom = 660f, CreditTop = 776f, LinksTop = 808f, StoryBack = 866f;

    // White text without a board: the story, under it a quiet credit and a row of links. StartMenu puts the page where the
    // hiker points, and fills it from the HIXZ Story settings when the game starts.
    private static void BuildStory(StartMenu menu, Transform root)
    {
        if (menu.story == "The HIXZ story is coming soon.")
        {
            StartMenu fresh = new GameObject().AddComponent<StartMenu>();
            menu.story = fresh.story;
            Object.DestroyImmediate(fresh.gameObject);
        }

        RectTransform page = TextMenu.MakePage("StoryPage", root, "HIXZ STORY", out menu.storyBackButton);
        TextMenu.Place(page, TextMenu.Left, 66f, StoryWidth, StoryBack + 60f);
        page.Find("Dusk").GetComponent<Image>().color = new Color(0.11f, 0.04f, 0.08f, 0.55f); // more text, so a bit darker
        ((RectTransform)menu.storyBackButton.transform).anchoredPosition = new Vector2(-TextMenu.Pad, -StoryBack);
        menu.storyPage = page.GetComponent<CanvasGroup>();

        // Only scrolls when the text doesn't fit.
        Image area = UIBuilder.MakeImage("Story", page, Color.clear);
        area.raycastTarget = true;
        TextMenu.Place(area.rectTransform, 0f, StoryTop, StoryWidth, StoryRoom);
        area.gameObject.AddComponent<RectMask2D>();
        Text text = menu.storyText = TextMenu.MakeSkyText("Text", area.transform, menu.story, 26, false, TextAnchor.UpperLeft);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1.1f;
        TextMenu.Place(text.rectTransform, 0f, 0f, StoryWidth, StoryRoom);
        ScrollRect scroll = menu.storyScroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.content = text.rectTransform;
        scroll.viewport = area.rectTransform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 12f;

        Color quiet = new Color(1f, 1f, 1f, 0.78f);
        menu.creditText = TextMenu.MakeSkyText("Credit", page, menu.credit, 22, false, TextAnchor.MiddleLeft);
        menu.creditText.color = quiet;
        TextMenu.Place(menu.creditText.rectTransform, 0f, CreditTop, StoryWidth, 30f);

        menu.linkTemplate = TextMenu.MakeSkyButton("Link", page, "Link", 23, false, TextAnchor.MiddleLeft);
        TextMenu.Place((RectTransform)menu.linkTemplate.transform, 0f, LinksTop, 80f, 40f);
        MenuLine look = menu.linkTemplate.GetComponent<MenuLine>();
        look.restColor = quiet;
        look.label.horizontalOverflow = HorizontalWrapMode.Overflow;
        menu.linkTemplate.gameObject.SetActive(false);
    }

    // Before a new hike, when there is one to lose.
    private static void BuildQuestion(StartMenu menu, Transform root)
    {
        RectTransform page = TextMenu.MakePage("NewHikePage", root, "NEW HIKE");
        menu.confirm = page.GetComponent<CanvasGroup>();
        Text question = TextMenu.MakeSkyText("Text", page, "This starts over at the beginning.\nYour current hike will be lost.", 30, false, TextAnchor.UpperLeft);
        question.lineSpacing = 1.15f;
        TextMenu.Place(question.rectTransform, 0f, TextMenu.FirstRow - 8f, TextMenu.PageWidth, 100f);
        menu.startOverButton = TextMenu.MakePageLine("StartOverButton", page, "START OVER", 262f, 48);
        menu.keepButton = TextMenu.MakePageLine("KeepButton", page, "KEEP MY HIKE", 338f, 48);
    }
}
