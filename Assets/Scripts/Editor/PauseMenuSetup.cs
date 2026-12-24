using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Builds the Escape menu and adds saving to the scene. Safe to re-run: the menu is made
// anew every time. The look comes from UIBuilder and HixzStyle.
public static class PauseMenuSetup
{
    private const float PanelWidth = 600f, ContentWidth = 480f;
    private const int PanelRadius = 24;
    private const float BackdropAlpha = 0.74f, PanelAlpha = 0.93f;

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

        PauseMenu old = Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        PauseMenu menu = BuildMenu();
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
        Image backdrop = UIBuilder.MakeImage("Menu", canvasObject.transform, HixzStyle.Fade(HixzStyle.Forest, BackdropAlpha));
        backdrop.raycastTarget = true;
        UIBuilder.Stretch(backdrop.rectTransform);
        menu.menuRoot = backdrop.gameObject;

        menu.mainPanel = MakePanel("MainPanel", backdrop.transform, "Paused", 494f);
        menu.resumeButton = MakeButton("ResumeButton", menu.mainPanel.transform, "Resume", 162f, true);
        menu.settingsButton = MakeButton("SettingsButton", menu.mainPanel.transform, "Settings", 258f, false);
        menu.quitButton = MakeButton("QuitButton", menu.mainPanel.transform, "Quit", 354f, false);

        menu.settingsPanel = MakePanel("SettingsPanel", backdrop.transform, "Settings", 786f);
        SettingsPanel settings = menu.settingsPanel.AddComponent<SettingsPanel>();
        Transform page = menu.settingsPanel.transform;
        settings.volumeSlider = MakeSliderRow(page, "Volume", 156f, out settings.volumeValue);
        settings.sensitivitySlider = MakeSliderRow(page, "Mouse sensitivity", 250f, out settings.sensitivityValue);
        settings.fieldOfViewSlider = MakeSliderRow(page, "Field of view", 344f, out settings.fieldOfViewValue);
        MakeKeyRow(page, "Zoom (hold)", 440f, GameKeys.Action.Zoom);
        settings.fullscreenToggle = UIBuilder.MakeSwitch(MakeRow(page, "Fullscreen", 536f, 48f));
        menu.settingsBackButton = MakeButton("BackButton", page, "Back", 644f, true);

        menu.settingsPanel.SetActive(false);
        menu.menuRoot.SetActive(false);
        return menu;
    }

    private static GameObject MakePanel(string name, Transform parent, string title, float height)
    {
        Image panel = UIBuilder.MakeCard(name, parent, PanelAlpha, PanelRadius);
        panel.rectTransform.sizeDelta = new Vector2(PanelWidth, height);
        UIBuilder.PlaceFromTop(UIBuilder.MakeTitle("Title", panel.transform, title, 50).rectTransform, 48f, ContentWidth, 70f);
        return panel.gameObject;
    }

    private static Button MakeButton(string name, Transform parent, string label, float top, bool primary)
    {
        Button button = UIBuilder.MakeButton(name, parent, label, primary, ContentWidth, 76, 28);
        UIBuilder.PlaceFromTop((RectTransform)button.transform, top, ContentWidth, 76f);
        return button;
    }

    private static Slider MakeSliderRow(Transform parent, string label, float top, out Text value)
    {
        RectTransform row = MakeRow(parent, label, top, 80f);
        ((RectTransform)row.GetChild(0)).offsetMin = new Vector2(0f, 44f);
        value = UIBuilder.MakeText("Value", row, "", 24, FontStyle.Bold, TextAnchor.MiddleRight);
        value.color = HixzStyle.LightGreen;
        UIBuilder.Stretch(value.rectTransform);
        value.rectTransform.offsetMin = new Vector2(0f, 44f);

        Slider slider = UIBuilder.MakeSlider("Slider", row, ContentWidth, 40f);
        UIBuilder.PlaceFromTop((RectTransform)slider.transform, 38f, ContentWidth, 40f);
        return slider;
    }

    // KeyRow makes the button as wide as the name of the key.
    private static void MakeKeyRow(Transform parent, string label, float top, GameKeys.Action action)
    {
        const int height = 48;
        RectTransform row = MakeRow(parent, label, top, height);
        KeyRow keys = row.gameObject.AddComponent<KeyRow>();
        keys.action = action;
        keys.button = UIBuilder.MakeButton("Key", row, "", false, 92f, height, 24);
        keys.resetButton = UIBuilder.MakeButton("Reset", row, "Reset", false, 88f, 36, 18);
        foreach (Button button in new[] { keys.button, keys.resetButton })
        {
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
        }
        keys.label = keys.button.GetComponentInChildren<Text>();
        keys.note = UIBuilder.MakeText("Note", row, "", 19, FontStyle.Normal, TextAnchor.MiddleLeft);
        UIBuilder.PlaceFromTop(keys.note.rectTransform, height + 6f, ContentWidth, 28f);
    }

    private static RectTransform MakeRow(Transform parent, string label, float top, float height)
    {
        RectTransform row = UIBuilder.MakeRect(label, parent);
        UIBuilder.PlaceFromTop(row, top, ContentWidth, height);
        UIBuilder.Stretch(UIBuilder.MakeText("Label", row, label, 26, FontStyle.Normal, TextAnchor.MiddleLeft).rectTransform);
        return row;
    }
}
