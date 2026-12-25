using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Builds the Escape menu and adds saving to the scene. Safe to re-run: the menu is made
// anew every time, and only the settings of the hiker are kept. It looks like the start menu, and both get their parts from TextMenu.
public static class PauseMenuSetup
{
    private const float Dimming = 0.3f, ShadeWidth = 1350f;
    private const int TitleSize = 104;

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
        PauseHiker oldHiker = old != null ? old.GetComponentInChildren<PauseHiker>(true) : null;
        string hikerSettings = oldHiker != null ? EditorJsonUtility.ToJson(oldHiker) : null, feelSettings = oldHiker != null ? EditorJsonUtility.ToJson(oldHiker.hiker) : null;
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        PauseMenu menu = BuildMenu(hikerSettings, feelSettings);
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

    private static PauseMenu BuildMenu(string hikerSettings, string feelSettings)
    {
        Canvas canvas = UIBuilder.MakeCanvas("PauseMenu", 100); // above the crosshair, stamina bar and item counter
        PauseMenu menu = canvas.gameObject.AddComponent<PauseMenu>();

        // The game stays visible. This also stops clicks from reaching anything behind the menu.
        Image dim = UIBuilder.MakeImage("Menu", canvas.transform, HixzStyle.Fade(Color.black, Dimming));
        dim.raycastTarget = true;
        UIBuilder.Stretch(dim.rectTransform);
        menu.menu = dim.gameObject.AddComponent<CanvasGroup>();
        RectTransform shade = TextMenu.MakeShade(dim.transform).rectTransform;
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(0f, 1f);
        shade.pivot = new Vector2(0f, 0.5f);
        shade.sizeDelta = new Vector2(ShadeWidth, 0f);

        BuildHiker(dim.transform, hikerSettings, feelSettings);

        RectTransform lines = UIBuilder.MakeRect("Lines", dim.transform);
        UIBuilder.Stretch(lines);
        menu.lines = lines.gameObject.AddComponent<CanvasGroup>();
        Text title = TextMenu.MakeText("Title", lines, "PAUSED", TitleSize, Color.white, 0f);
        UIBuilder.AddShadow(title, 0.3f, 2f);
        TextMenu.Place(title.rectTransform, TextMenu.Left - 4f, TextMenu.PageTop + 40f, title.preferredWidth, TitleSize * 1.2f);

        float small = TextMenu.FirstLine + 114f;
        menu.resumeButton = TextMenu.MakeLine("ResumeButton", lines, "RESUME", TextMenu.FirstLine, TextMenu.LineSize);
        menu.settingsButton = TextMenu.MakeLine("SettingsButton", lines, "SETTINGS", small, TextMenu.SmallSize);
        menu.mainMenuButton = TextMenu.MakeLine("MainMenuButton", lines, "MAIN MENU", small + TextMenu.SmallStep, TextMenu.SmallSize);
        menu.quitButton = TextMenu.MakeLine("QuitButton", lines, "QUIT", small + TextMenu.SmallStep * 2f, TextMenu.SmallSize);

        menu.settingsPage = TextMenu.MakeSettings(dim.transform, out menu.settingsBackButton, out menu.firstSetting).GetComponent<CanvasGroup>();

        menu.black = UIBuilder.MakeImage("Black", canvas.transform, Color.clear);
        UIBuilder.Stretch(menu.black.rectTransform);
        dim.gameObject.SetActive(false);
        return menu;
    }

    // Behind the text. He hops in and out by himself, so he doesn't fade with the rest.
    private static void BuildHiker(Transform menu, string settings, string feel)
    {
        RectTransform holder = UIBuilder.MakeRect("PauseHiker", menu);
        holder.anchorMin = holder.anchorMax = new Vector2(1f, 0f);
        holder.pivot = new Vector2(0.5f, 0f);
        holder.sizeDelta = Vector2.zero;
        CanvasGroup group = holder.gameObject.AddComponent<CanvasGroup>();
        group.ignoreParentGroups = true;
        group.blocksRaycasts = group.interactable = false;

        PauseHiker hiker = holder.gameObject.AddComponent<PauseHiker>();
        if (settings != null) EditorJsonUtility.FromJsonOverwrite(settings, hiker);
        hiker.hiker = HikerFigure.BuildFlat(holder);
        if (feel != null)
        {
            // Only the numbers; the arms are new.
            MenuHiker old = new GameObject().AddComponent<MenuHiker>();
            EditorJsonUtility.FromJsonOverwrite(feel, old);
            (hiker.hiker.speed, hiker.hiker.bounce, hiker.hiker.weight, hiker.hiker.poke, hiker.hiker.lean) = (old.speed, old.bounce, old.weight, old.poke, old.lean);
            Object.DestroyImmediate(old.gameObject);
        }
        hiker.parts = holder.GetComponentsInChildren<Image>(true);
        hiker.textEdge = TextMenu.Left + TextMenu.PageWidth;
    }
}
