using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Builds the Escape menu and adds saving to the scene. Safe to re-run: a menu that already exists
// keeps its look and only gets its references refreshed. To rebuild it from scratch, delete the
// PauseMenu object first.
public static class PauseMenuSetup
{
    internal static readonly Color Backdrop = new Color32(12, 20, 18, 170);
    internal static readonly Color PanelColor = new Color32(38, 56, 46, 255);
    internal static readonly Color PanelEdge = new Color32(24, 36, 30, 255);
    internal static readonly Color Cream = new Color32(255, 243, 214, 255);
    internal static readonly Color Orange = new Color32(236, 146, 62, 255);
    internal static readonly Color OrangeEdge = new Color32(168, 92, 32, 255);
    internal static readonly Color Moss = new Color32(74, 107, 82, 255);
    internal static readonly Color MossEdge = new Color32(48, 72, 55, 255);
    internal static readonly Color DarkText = new Color32(48, 28, 12, 255);

    private const float PanelWidth = 640f;
    private const float ContentWidth = 520f;

    [MenuItem("Trailhead/Setup Pause Menu")]
    public static void SetupPauseMenu()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;
        CameraController camera = player != null ? player.GetComponentInChildren<CameraController>() : null;
        if (inventory == null || camera == null)
        {
            Debug.LogError("[Pause Menu] Needs a player with an Inventory and a CameraController. Run Trailhead > Setup Pickup Counter first.");
            return;
        }

        SaveSystem saveSystem = Object.FindAnyObjectByType<SaveSystem>();
        if (saveSystem == null)
        {
            GameObject go = new GameObject("SaveSystem");
            Undo.RegisterCreatedObjectUndo(go, "Create SaveSystem");
            saveSystem = go.AddComponent<SaveSystem>();
        }
        Undo.RecordObject(saveSystem, "Wire SaveSystem");
        saveSystem.player = player;
        saveSystem.inventory = inventory;
        saveSystem.cameraController = camera;

        PauseMenu menu = Object.FindAnyObjectByType<PauseMenu>();
        if (menu == null) menu = BuildMenu();
        Undo.RecordObject(menu, "Wire PauseMenu");
        menu.cameraController = camera;
        menu.saveSystem = saveSystem;

        PickupSaveIds.AssignIds(player.gameObject.scene);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[Pause Menu] Pause menu and saving are ready. Save the scene to keep them.");
    }

    // Settings are left alone, because they belong to the player and not to one playthrough.
    [MenuItem("Trailhead/Delete Save")]
    public static void DeleteSave()
    {
        bool existed = File.Exists(SaveSystem.FilePath);
        File.Delete(SaveSystem.FilePath);
        Debug.Log(existed ? "[Save] Save deleted. The next Play starts from the beginning." : "[Save] There is no save to delete.");
    }

    // The running game would write the save again as soon as Play mode ends.
    [MenuItem("Trailhead/Delete Save", true)]
    private static bool CanDeleteSave()
    {
        return !Application.isPlaying;
    }

    private static PauseMenu BuildMenu()
    {
        GameObject canvasObject = new GameObject("PauseMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create PauseMenu");

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // above the crosshair, stamina bar and item counter

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        PauseMenu menu = canvasObject.AddComponent<PauseMenu>();

        // The backdrop also stops clicks from reaching anything behind the menu.
        Image backdrop = MakeImage("Menu", canvasObject.transform, Backdrop);
        backdrop.raycastTarget = true;
        Stretch(backdrop.rectTransform);
        menu.menuRoot = backdrop.gameObject;

        menu.mainPanel = MakePanel("MainPanel", backdrop.transform, "PAUSED", 560f);
        menu.resumeButton = MakeButton("ResumeButton", menu.mainPanel.transform, "Resume", 170f, Orange, OrangeEdge, DarkText);
        menu.settingsButton = MakeButton("SettingsButton", menu.mainPanel.transform, "Settings", 290f, Moss, MossEdge, Cream);
        menu.quitButton = MakeButton("QuitButton", menu.mainPanel.transform, "Quit", 410f, Moss, MossEdge, Cream);

        menu.settingsPanel = MakePanel("SettingsPanel", backdrop.transform, "SETTINGS", 760f);
        SettingsPanel settings = menu.settingsPanel.AddComponent<SettingsPanel>();
        Transform page = menu.settingsPanel.transform;
        settings.volumeSlider = MakeSliderRow(page, "Volume", 165f, out settings.volumeValue);
        settings.sensitivitySlider = MakeSliderRow(page, "Mouse sensitivity", 275f, out settings.sensitivityValue);
        settings.fieldOfViewSlider = MakeSliderRow(page, "Field of view", 385f, out settings.fieldOfViewValue);
        settings.fullscreenToggle = MakeToggleRow(page, "Fullscreen", 500f);
        menu.settingsBackButton = MakeButton("BackButton", page, "Back", 610f, Orange, OrangeEdge, DarkText);

        menu.settingsPanel.SetActive(false);
        menu.menuRoot.SetActive(false);
        return menu;
    }

    private static GameObject MakePanel(string name, Transform parent, string title, float height)
    {
        Image panel = MakeImage(name, parent, PanelColor);
        panel.rectTransform.sizeDelta = new Vector2(PanelWidth, height);
        AddEdge(panel, PanelEdge, 10f);

        Text heading = MakeText("Title", panel.transform, title, 64, FontStyle.Bold, TextAnchor.MiddleCenter);
        PlaceFromTop(heading.rectTransform, 45f, ContentWidth, 80f);
        return panel.gameObject;
    }

    private static Button MakeButton(string name, Transform parent, string label, float top, Color color, Color edge, Color textColor)
    {
        Image image = MakeImage(name, parent, color);
        image.raycastTarget = true;
        PlaceFromTop(image.rectTransform, top, ContentWidth, 90f);
        AddEdge(image, edge, 8f);

        Text text = MakeText("Label", image.transform, label, 40, FontStyle.Bold, TextAnchor.MiddleCenter);
        text.color = textColor;
        Stretch(text.rectTransform);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        SetTint(button);
        return button;
    }

    private static Slider MakeSliderRow(Transform parent, string label, float top, out Text value)
    {
        RectTransform row = MakeRow(parent, label, top, 90f);

        value = MakeText("Value", row, "", 32, FontStyle.Bold, TextAnchor.UpperRight);
        Stretch(value.rectTransform);

        // The whole strip can be clicked, not just the thin track.
        Image hitArea = MakeImage("Slider", row, Color.clear);
        hitArea.raycastTarget = true;
        PlaceFromTop(hitArea.rectTransform, 46f, ContentWidth, 40f);

        Image track = MakeImage("Track", hitArea.transform, PanelEdge);
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 14f);

        Image fill = MakeImage("Fill", track.transform, Orange);
        Stretch(fill.rectTransform);

        // Inset by half the handle, so the handle stays inside the track at both ends.
        RectTransform handleArea = MakeRect("HandleArea", hitArea.transform);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        Image handle = MakeImage("Handle", handleArea, Cream);
        handle.rectTransform.sizeDelta = new Vector2(24f, 0f);

        Slider slider = hitArea.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        SetTint(slider);
        return slider;
    }

    private static Toggle MakeToggleRow(Transform parent, string label, float top)
    {
        RectTransform row = MakeRow(parent, label, top, 48f);

        Image hitArea = row.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;

        Image box = MakeImage("Box", row, PanelEdge);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = box.rectTransform.pivot = new Vector2(1f, 0.5f);
        box.rectTransform.sizeDelta = new Vector2(48f, 48f);

        Image check = MakeImage("Check", box.transform, Orange);
        Stretch(check.rectTransform);
        check.rectTransform.offsetMin = new Vector2(9f, 9f);
        check.rectTransform.offsetMax = new Vector2(-9f, -9f);

        Toggle toggle = row.gameObject.AddComponent<Toggle>();
        toggle.graphic = check;
        toggle.targetGraphic = box;
        SetTint(toggle);
        return toggle;
    }

    private static RectTransform MakeRow(Transform parent, string label, float top, float height)
    {
        RectTransform row = MakeRect(label, parent);
        PlaceFromTop(row, top, ContentWidth, height);

        Text text = MakeText("Label", row, label, 32, FontStyle.Normal, TextAnchor.UpperLeft);
        Stretch(text.rectTransform);
        return row;
    }

    // Dims slightly by default so that hovering can brighten to the real color. Navigation is off
    // because a selected button would stay highlighted after the mouse leaves it.
    private static void SetTint(Selectable selectable)
    {
        ColorBlock colors = selectable.colors;
        colors.normalColor = new Color(0.9f, 0.9f, 0.9f);
        colors.selectedColor = colors.normalColor;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        selectable.colors = colors;
        selectable.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    // A darker strip along the bottom, which makes flat shapes look like chunky blocks.
    internal static void AddEdge(Image image, Color color, float height)
    {
        Image edge = MakeImage("Edge", image.transform, color);
        edge.rectTransform.anchorMin = Vector2.zero;
        edge.rectTransform.anchorMax = new Vector2(1f, 0f);
        edge.rectTransform.pivot = new Vector2(0.5f, 0f);
        edge.rectTransform.sizeDelta = new Vector2(0f, height);
    }

    internal static Text MakeText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor alignment)
    {
        Text text = MakeRect(name, parent).gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = Cream;
        text.text = content;
        text.raycastTarget = false;
        return text;
    }

    internal static Image MakeImage(string name, Transform parent, Color color)
    {
        Image image = MakeRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static void PlaceFromTop(RectTransform rect, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(width, height);
    }
}
