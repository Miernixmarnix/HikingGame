using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Builds the Escape menu and adds saving to the scene. Safe to re-run: the menu is made
// anew every time. The look comes from UIBuilder and HixzStyle.
public static class PauseMenuSetup
{
    private const int PanelWidth = 640, ContentWidth = 480, ButtonHeight = 76;
    private const int SignHeight = 96, SignGap = 34; // the title hangs above the board
    private const float BackdropAlpha = 0.6f;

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

        StartMenuSetup.Connect(menu);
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
        Canvas canvas = UIBuilder.MakeCanvas("PauseMenu", 100); // above the crosshair, stamina bar and item counter
        PauseMenu menu = canvas.gameObject.AddComponent<PauseMenu>();

        // The backdrop also stops clicks from reaching anything behind the menu.
        Image backdrop = UIBuilder.MakeImage("Menu", canvas.transform, HixzStyle.Fade(HixzStyle.Forest, BackdropAlpha));
        backdrop.raycastTarget = true;
        UIBuilder.Stretch(backdrop.rectTransform);
        menu.menuRoot = backdrop.gameObject;

        menu.mainPanel = MakePanel("MainPanel", backdrop.transform, "Paused", 420, out Transform page);
        menu.resumeButton = MakeButton("ResumeButton", page, "Resume", 14f, 0);
        menu.settingsButton = MakeButton("SettingsButton", page, "Settings", 120f, 1);
        menu.mainMenuButton = MakeButton("MainMenuButton", page, "Main menu", 226f, 2);
        menu.quitButton = MakeButton("QuitButton", page, "Quit", 332f, 0);

        menu.settingsPanel = MakePanel("SettingsPanel", backdrop.transform, "Settings", 624, out page);
        SettingsPanel settings = menu.settingsPanel.AddComponent<SettingsPanel>();
        settings.volumeSlider = MakeSliderRow(page, "Volume", 30f, out settings.volumeValue);
        settings.sensitivitySlider = MakeSliderRow(page, "Mouse sensitivity", 134f, out settings.sensitivityValue);
        settings.fieldOfViewSlider = MakeSliderRow(page, "Field of view", 238f, out settings.fieldOfViewValue);
        MakeKeyRow(page, "Zoom (hold)", 340f, GameKeys.Action.Zoom);
        settings.fullscreenToggle = UIBuilder.MakeSwitch(MakeRow(page, "Fullscreen", 444f, 48f));
        menu.settingsBackButton = MakeButton("BackButton", page, "Back", 535f, 1);

        menu.settingsPanel.SetActive(false);
        menu.menuRoot.SetActive(false);
        return menu;
    }

    // A board of planks with its title on a sign that hangs above it on two ropes. 'page' is the board.
    internal static GameObject MakePanel(string name, Transform parent, string title, int height, out Transform page, int signWidth = 500)
    {
        RectTransform panel = UIBuilder.MakeRect(name, parent);
        panel.sizeDelta = new Vector2(PanelWidth, SignHeight + SignGap + height);
        foreach (int side in new[] { -1, 1 }) UIBuilder.MakeRope(panel, side * 170f, SignHeight - 12f, SignGap + 30f);
        RectTransform board = UIBuilder.MakeBoard("Board", panel, PanelWidth, height);
        UIBuilder.PlaceFromTop(board, SignHeight + SignGap, PanelWidth, height);
        UIBuilder.PlaceFromTop(UIBuilder.MakeSign("Sign", panel, title, signWidth, SignHeight, 50), 0f, signWidth, SignHeight);
        page = board;
        return panel.gameObject;
    }

    internal static Button MakeButton(string name, Transform parent, string label, float top, int number)
    {
        Button button = UIBuilder.MakeButton(name, parent, label, ContentWidth, ButtonHeight, 28, number);
        UIBuilder.PlaceFromTop((RectTransform)button.transform, top, ContentWidth, ButtonHeight);
        return button;
    }

    private static Slider MakeSliderRow(Transform parent, string label, float top, out Text value)
    {
        RectTransform row = MakeRow(parent, label, top, 80f);
        ((RectTransform)row.GetChild(0)).offsetMin = new Vector2(0f, 44f);
        value = UIBuilder.MakeText("Value", row, "", 24, FontStyle.Bold, TextAnchor.MiddleRight);
        UIBuilder.AddShadow(value, 0.45f, 1.5f);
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
        keys.button = UIBuilder.MakeButton("Key", row, "", 92, height, 24, fits: true);
        keys.resetButton = UIBuilder.MakeButton("Reset", row, "Reset", 88, 38, 18, fits: true);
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
        Text text = UIBuilder.MakeText("Label", row, label, 26, FontStyle.Bold, TextAnchor.MiddleLeft);
        UIBuilder.AddShadow(text, 0.45f, 1.5f);
        UIBuilder.Stretch(text.rectTransform);
        return row;
    }
}
