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
    private const float Left = 96f, TitleTop = 84f, FirstLine = 352f, LineStep = 100f, SmallStep = 66f;
    private const int TitleSize = 158, LineSize = 72, SmallSize = 42;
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
        menu.shade = shade;

        RectTransform lines = UIBuilder.MakeRect("Lines", root);
        UIBuilder.Stretch(lines);
        menu.lines = lines.gameObject.AddComponent<CanvasGroup>();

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

        GameObject confirm = PauseMenuSetup.MakePanel("Confirm", root, "New hike", 330, out Transform page);
        menu.confirm = confirm.AddComponent<CanvasGroup>();
        Text question = UIBuilder.MakeText("Text", page, "This starts over at the beginning.\nYour current hike will be lost.", 26, FontStyle.Bold, TextAnchor.MiddleCenter);
        UIBuilder.AddShadow(question, 0.45f, 1.5f);
        UIBuilder.PlaceFromTop(question.rectTransform, 14f, 500f, 84f);
        menu.startOverButton = PauseMenuSetup.MakeButton("StartOverButton", page, "Start over", 127f, 1);
        menu.keepButton = PauseMenuSetup.MakeButton("KeepButton", page, "Keep my hike", 238f, 2);
        UseKeyboard(menu.startOverButton, menu.keepButton);
        confirm.SetActive(false);

        BuildSettings(menu, root);
        BuildStory(menu, root);

        menu.black = UIBuilder.MakeImage("Black", root, Color.clear);
        UIBuilder.Stretch(menu.black.rectTransform);
    }

    // ---- Pages in the sky: white text without a board. StartMenu puts them where the hiker points. ----

    private const float PageTop = 118f, PageWidth = 660f, PageHeight = 640f, FirstRow = 122f, RowStep = 82f, BackTop = 556f;

    private static RectTransform MakePage(string name, Transform root, string title, out CanvasGroup group, out Button back)
    {
        RectTransform page = UIBuilder.MakeRect(name, root);
        Place(page, 400f, PageTop, PageWidth, PageHeight);
        group = page.gameObject.AddComponent<CanvasGroup>();

        System.Random random = new System.Random(2);
        // The sky is a little darker behind the text, without an edge that can be seen.
        Image dusk = UIBuilder.MakeImage("Dusk", page, new Color(0.13f, 0.05f, 0.09f, 0.42f));
        dusk.sprite = HudSetup.DrawSprite("SoftShade", 128, 0f, p =>
        {
            float inside = Mathf.Clamp01(1f - p.magnitude / 62f);
            return new Vector2(1f, (inside * inside * (3f - 2f * inside) - 0.5f + (float)(random.NextDouble() - 0.5) / 128f * inside) / HudSetup.Sharpness);
        }, 0f);
        UIBuilder.Stretch(dusk.rectTransform);
        dusk.rectTransform.offsetMin = new Vector2(-480f, -330f);
        dusk.rectTransform.offsetMax = new Vector2(480f, 330f);

        Text heading = MakeText("Title", page, title, 66, Color.white, 0f);
        UIBuilder.AddShadow(heading, 0.3f, 2f);
        Place(heading.rectTransform, 0f, 0f, PageWidth, 80f);

        back = MakeLine("BackButton", page, "BACK", BackTop, 36, 0f);
        ((RectTransform)back.transform).anchoredPosition = new Vector2(-Pad, -BackTop);
        page.gameObject.SetActive(false);
        return page;
    }

    private static void BuildStory(StartMenu menu, Transform root)
    {
        RectTransform page = MakePage("StoryPage", root, "HIXZ STORY", out menu.storyPage, out menu.storyBackButton);
        Text text = menu.storyText = MakeSkyText("Text", page, menu.story, 30, false, TextAnchor.UpperLeft);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.lineSpacing = 1.15f;
        text.resizeTextForBestFit = true; // a long story gets smaller letters
        text.resizeTextMinSize = 18;
        text.resizeTextMaxSize = 30;
        Place(text.rectTransform, 0f, FirstRow - 8f, PageWidth, BackTop - FirstRow - 12f);
    }

    private static void BuildSettings(StartMenu menu, Transform root)
    {
        RectTransform page = MakePage("SettingsPage", root, "SETTINGS", out menu.settingsPage, out menu.settingsBackButton);
        SettingsPanel settings = page.gameObject.AddComponent<SettingsPanel>();
        settings.volumeSlider = MakeSlider(page, "Volume", 0, out settings.volumeValue);
        settings.sensitivitySlider = MakeSlider(page, "Mouse sensitivity", 1, out settings.sensitivityValue);
        settings.fieldOfViewSlider = MakeSlider(page, "Field of view", 2, out settings.fieldOfViewValue);

        RectTransform row = MakeRow(page, "Zoom (hold)", 3, out _);
        KeyRow keys = row.gameObject.AddComponent<KeyRow>();
        keys.action = GameKeys.Action.Zoom;
        keys.button = MakeSkyButton("Key", row, "", 28, true, TextAnchor.MiddleRight);
        keys.resetButton = MakeSkyButton("Reset", row, "Reset", 22, false, TextAnchor.MiddleRight);
        keys.label = keys.button.GetComponentInChildren<Text>();
        keys.note = MakeSkyText("Note", row, "", 20, false, TextAnchor.MiddleLeft);
        keys.noteColor = keys.warningColor = Color.white;
        Place(keys.note.rectTransform, 0f, 44f, PageWidth, 28f);

        row = MakeRow(page, "Fullscreen", 4, out Text label);
        Toggle toggle = settings.fullscreenToggle = row.gameObject.AddComponent<Toggle>();
        MakeTouchable(row.gameObject);
        toggle.transition = Selectable.Transition.None;
        ToggleSwitch look = row.gameObject.AddComponent<ToggleSwitch>();
        look.track = UIBuilder.MakeImage("Line", row, Color.white);
        look.track.rectTransform.anchorMin = look.track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        look.track.rectTransform.anchoredPosition = new Vector2(-37f, 0f);
        look.track.rectTransform.sizeDelta = new Vector2(54f, LineHeight);
        look.offColor = LineColor;
        look.onColor = HixzStyle.TrailGreen;
        look.knob = MakeDot(look.track.transform);
        AddChoice(row.gameObject, label);

        // From top to bottom with the arrow keys; left and right change a slider.
        Selectable[] order = { settings.volumeSlider, settings.sensitivitySlider, settings.fieldOfViewSlider, keys.button, toggle, menu.settingsBackButton };
        for (int i = 0; i < order.Length; i++)
        {
            order[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = i > 0 ? order[i - 1] : null, selectOnDown = i + 1 < order.Length ? order[i + 1] : null,
                selectOnLeft = order[i] == keys.button ? keys.resetButton : null,
            };
        }
        keys.resetButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = order[2], selectOnDown = toggle, selectOnRight = keys.button };
        menu.firstSetting = settings.volumeSlider;
    }

    private const float LineHeight = 3f, DotSize = 22f;
    private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.6f);

    private static RectTransform MakeRow(Transform page, string content, int number, out Text label)
    {
        RectTransform row = UIBuilder.MakeRect(content, page);
        Place(row, 0f, FirstRow + number * RowStep, PageWidth, 44f);
        label = MakeSkyText("Label", row, content, 28, true, TextAnchor.MiddleLeft);
        UIBuilder.Stretch(label.rectTransform);
        return row;
    }

    // The name and the value, and under them a thin line that is green up to a round handle.
    private static Slider MakeSlider(Transform page, string content, int number, out Text value)
    {
        RectTransform row = MakeRow(page, content, number, out Text label);
        value = MakeSkyText("Value", row, "", 28, false, TextAnchor.MiddleRight);
        UIBuilder.Stretch(value.rectTransform);

        RectTransform area = UIBuilder.MakeRect("Slider", row);
        Place(area, 0f, 38f, PageWidth, 34f);
        MakeTouchable(area.gameObject);
        Slider slider = area.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;

        MakeStrip("Line", area, 0f, LineHeight).gameObject.AddComponent<Image>().color = LineColor;
        Image fill = UIBuilder.MakeImage("Fill", MakeStrip("FillArea", area, DotSize * 0.5f, LineHeight + 2f), HixzStyle.TrailGreen);
        UIBuilder.Stretch(fill.rectTransform);
        fill.rectTransform.offsetMin = new Vector2(-DotSize * 0.5f, 0f);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = MakeDot(MakeStrip("HandleArea", area, DotSize * 0.5f, DotSize)); // so it stays within the line
        slider.handleRect.sizeDelta = new Vector2(DotSize, 0f);
        AddChoice(area.gameObject, label);
        return slider;
    }

    // As wide as its parent, except for 'inset' on both sides, and in the middle of its height.
    private static RectTransform MakeStrip(string name, Transform parent, float inset, float height)
    {
        RectTransform strip = UIBuilder.MakeRect(name, parent);
        strip.anchorMin = new Vector2(0f, 0.5f);
        strip.anchorMax = new Vector2(1f, 0.5f);
        strip.sizeDelta = new Vector2(-inset * 2f, height);
        return strip;
    }

    private static RectTransform MakeDot(Transform parent)
    {
        Image dot = UIBuilder.MakeImage("Handle", parent, Color.white);
        dot.sprite = HudSetup.DrawSprite("SkyDot", (int)DotSize + 2, 0f, p => new Vector2(1f, DotSize * 0.5f - p.magnitude), 0f);
        dot.rectTransform.sizeDelta = new Vector2(DotSize, DotSize);
        return dot.rectTransform;
    }

    // Text that is a button. KeyRow sets how wide it is.
    private static Button MakeSkyButton(string name, Transform row, string content, int size, bool bold, TextAnchor side)
    {
        Image area = UIBuilder.MakeImage(name, row, Color.clear);
        area.raycastTarget = true;
        area.rectTransform.anchorMin = area.rectTransform.anchorMax = area.rectTransform.pivot = new Vector2(1f, 0.5f);
        area.rectTransform.sizeDelta = new Vector2(80f, 44f);
        Text text = MakeSkyText("Label", area.transform, content, size, bold, side);
        UIBuilder.Stretch(text.rectTransform);
        Button button = area.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        AddChoice(area.gameObject, text);
        return button;
    }

    private static Text MakeSkyText(string name, Transform parent, string content, int size, bool bold, TextAnchor anchor)
    {
        Text text = UIBuilder.MakeText(name, parent, content, size, bold ? FontStyle.Bold : FontStyle.Normal, anchor);
        text.color = Color.white;
        UIBuilder.AddShadow(text, 0.3f, 1.5f);
        return text;
    }

    private static void MakeTouchable(GameObject area)
    {
        Image image = area.AddComponent<Image>();
        image.color = Color.clear;
    }

    private static void AddChoice(GameObject control, Text label)
    {
        MenuLine line = control.AddComponent<MenuLine>();
        line.label = label;
        line.shift = 0f;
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

    private static Button MakeLine(string name, Transform parent, string content, float top, int size, float line = -1f)
    {
        Image area = UIBuilder.MakeImage(name, parent, Color.clear);
        area.raycastTarget = true;
        Text label = MakeText("Label", area.transform, content, size, Color.white, line < 0f ? Mathf.Clamp(size * 0.045f, 1.5f, 3.2f) : line);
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
