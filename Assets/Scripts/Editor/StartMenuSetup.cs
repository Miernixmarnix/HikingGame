using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Makes the start menu in the day scene: the title and the lines of text on a darker left side, with the
// hiker on his hill behind them (see MenuStageBuilder), Settings and HIXZ Story as text in the sky, and the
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

        GameObject confirm = MakePanel("Confirm", root, "New hike", 330, out Transform page);
        menu.confirm = confirm.AddComponent<CanvasGroup>();
        Text question = UIBuilder.MakeText("Text", page, "This starts over at the beginning.\nYour current hike will be lost.", 26, FontStyle.Bold, TextAnchor.MiddleCenter);
        UIBuilder.AddShadow(question, 0.45f, 1.5f);
        UIBuilder.PlaceFromTop(question.rectTransform, 14f, 500f, 84f);
        menu.startOverButton = MakeButton("StartOverButton", page, "Start over", 127f, 1);
        menu.keepButton = MakeButton("KeepButton", page, "Keep my hike", 238f, 2);
        UseKeyboard(menu.startOverButton, menu.keepButton);
        confirm.SetActive(false);

        RectTransform settings = TextMenu.MakeSettings(root, out menu.settingsBackButton, out menu.firstSetting);
        menu.settingsPage = settings.GetComponent<CanvasGroup>();
        BuildStory(menu, root);

        menu.black = UIBuilder.MakeImage("Black", root, Color.clear);
        UIBuilder.Stretch(menu.black.rectTransform);
    }

    // White text without a board. StartMenu puts it where the hiker points.
    private static void BuildStory(StartMenu menu, Transform root)
    {
        RectTransform page = TextMenu.MakePage("StoryPage", root, "HIXZ STORY", out menu.storyBackButton);
        menu.storyPage = page.GetComponent<CanvasGroup>();
        Text text = menu.storyText = TextMenu.MakeSkyText("Text", page, menu.story, 30, false, TextAnchor.UpperLeft);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.lineSpacing = 1.15f;
        text.resizeTextForBestFit = true; // a long story gets smaller letters
        text.resizeTextMinSize = 18;
        text.resizeTextMaxSize = 30;
        TextMenu.Place(text.rectTransform, 0f, TextMenu.FirstRow - 8f, TextMenu.PageWidth, TextMenu.BackTop - TextMenu.FirstRow - 12f);
    }

    // ---- The question before a new hike is still made of wood ----

    private const int PanelWidth = 640, ContentWidth = 480, ButtonHeight = 76;
    private const int SignHeight = 96, SignGap = 34; // the title hangs above the board

    // A board of planks with its title on a sign that hangs above it on two ropes. 'page' is the board.
    private static GameObject MakePanel(string name, Transform parent, string title, int height, out Transform page)
    {
        RectTransform panel = UIBuilder.MakeRect(name, parent);
        panel.sizeDelta = new Vector2(PanelWidth, SignHeight + SignGap + height);
        foreach (int side in new[] { -1, 1 }) UIBuilder.MakeRope(panel, side * 170f, SignHeight - 12f, SignGap + 30f);
        RectTransform board = UIBuilder.MakeBoard("Board", panel, PanelWidth, height);
        UIBuilder.PlaceFromTop(board, SignHeight + SignGap, PanelWidth, height);
        UIBuilder.PlaceFromTop(UIBuilder.MakeSign("Sign", panel, title, 500, SignHeight, 50), 0f, 500f, SignHeight);
        page = board;
        return panel.gameObject;
    }

    private static Button MakeButton(string name, Transform parent, string label, float top, int number)
    {
        Button button = UIBuilder.MakeButton(name, parent, label, ContentWidth, ButtonHeight, 28, number);
        UIBuilder.PlaceFromTop((RectTransform)button.transform, top, ContentWidth, ButtonHeight);
        return button;
    }

    private static void UseKeyboard(params Button[] buttons)
    {
        foreach (Button button in buttons) button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
    }
}
