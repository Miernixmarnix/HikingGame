using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Everything on screen while playing: the dot in the middle, the stamina bar at the bottom left, the hotbar at the bottom
// middle, the objectives at the top right and the small things around them. Run it in the day scene and in the night scene; both then
// look the same. Safe to run again: it throws its own parts away and makes them anew.
public static class HudSetup
{
    private const float BarWidth = 330f, BarHeight = 40f, Margin = 26f;
    private const float DotSize = 7f; // across, on a 1080p screen

    private static readonly Color SlotColor = new Color32(0x05, 0x0A, 0x06, 255);
    private static readonly Color TrailColor = new Color32(0x36, 0x66, 0x42, 255);

    [MenuItem("Trailhead/Setup HUD")]
    public static void Setup()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        StaminaUI stamina = Object.FindAnyObjectByType<StaminaUI>(FindObjectsInactive.Include);
        if (EditorApplication.isPlaying || player == null || stamina == null)
        {
            Debug.LogError("[HUD] Stop Play mode first, and open a scene with a player and a stamina bar.");
            return;
        }

        Canvas canvas = stamina.GetComponentInParent<Canvas>(true);
        ScaleWithScreen(canvas);
        BuildCrosshair(canvas.transform, player);
        BuildStamina(canvas.transform, player);
        BuildObjectives(canvas.transform, player);

        InventoryUI screen = Object.FindAnyObjectByType<InventoryUI>();
        if (screen != null) GearSetup.BuildSlots(screen);

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[HUD] The crosshair, the stamina bar, the hotbar and the objectives are new. Save the scene to keep them.");
    }

    // As large on every screen as on a 1080p one, like the inventory and the pause menu.
    private static void ScaleWithScreen(Canvas canvas)
    {
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        Undo.RecordObject(scaler, "Setup HUD");
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
    }

    // One small round dot, exactly in the middle.
    private static void BuildCrosshair(Transform canvas, PlayerMovement player)
    {
        foreach (string old in new[] { "CrosshairLine1", "CrosshairLine2", "Crosshair" })
        {
            Transform part = canvas.Find(old);
            if (part != null) Undo.DestroyObjectImmediate(part.gameObject);
        }

        Sprite round = DrawSprite("Dot", 16, 0f, p => new Vector2(1f, 7.5f - p.magnitude));
        Image edge = PauseMenuSetup.MakeImage("Crosshair", canvas, new Color(0f, 0f, 0f, 0.3f));
        Undo.RegisterCreatedObjectUndo(edge.gameObject, "Setup HUD");
        edge.transform.SetAsFirstSibling();
        Image dot = PauseMenuSetup.MakeImage("Dot", edge.transform, Color.white);
        foreach ((Image image, float size) in new[] { (edge, DotSize + 2.5f), (dot, DotSize) })
        {
            image.sprite = round;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * (size * 16f / 15f); // the circle fills 15 of the 16
        }
        Crosshair crosshair = edge.gameObject.AddComponent<Crosshair>();
        crosshair.interaction = player.GetComponentInChildren<PlayerInteraction>();
        crosshair.dot = dot;
        crosshair.edge = edge;
    }

    private static void BuildStamina(Transform canvas, PlayerMovement player)
    {
        foreach (string old in new[] { "StaminaBar_Background", "StaminaUI", "StaminaBar" })
        {
            Transform part = canvas.Find(old);
            if (part != null) Undo.DestroyObjectImmediate(part.gameObject);
        }

        Image board = PauseMenuSetup.MakeImage("StaminaBar", canvas, Color.white);
        Undo.RegisterCreatedObjectUndo(board.gameObject, "Setup HUD");
        board.sprite = GearSetup.WoodSprite("HotbarBoard", 80, 10f, false);
        board.type = Image.Type.Sliced;
        RectTransform rect = board.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(Margin, Margin);
        rect.sizeDelta = new Vector2(BarWidth, BarHeight);

        Image slot = PauseMenuSetup.MakeImage("Slot", rect, SlotColor);
        slot.sprite = RoundedSprite("StaminaSlot", 28, 8f, (y, inside) => Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(inside / Mathf.Lerp(3f, 7f, y))));
        slot.type = Image.Type.Sliced;
        PauseMenuSetup.Stretch(slot.rectTransform);
        slot.rectTransform.offsetMin = Vector2.one * 6f;
        slot.rectTransform.offsetMax = -Vector2.one * 6f;

        StaminaUI ui = board.gameObject.AddComponent<StaminaUI>();
        ui.player = player;
        ui.trail = MakeFill("Trail", slot.rectTransform, TrailColor);
        ui.fill = MakeFill("Fill", slot.rectTransform, ui.color);
    }

    // The lines themselves are made while playing, from the row here. The list of objectives is only
    // filled in the first time, so what you change in the Inspector stays.
    private static void BuildObjectives(Transform canvas, PlayerMovement player)
    {
        Objectives ui = canvas.GetComponentInChildren<Objectives>(true);
        if (ui == null)
        {
            RectTransform holder = PauseMenuSetup.MakeRect("Objectives", canvas);
            Undo.RegisterCreatedObjectUndo(holder.gameObject, "Setup HUD");
            AudioSource source = holder.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            ui = holder.gameObject.AddComponent<Objectives>();
            bool night = Object.FindAnyObjectByType<WakeUpSequence>() != null;
            if (night) ui.list.Add(Carry("get-lighter", "Get your lighter", "Lighter_A"));
            else
            {
                ui.list.Add(new Objectives.Objective { id = "find-backpack", text = "Find your backpack", goal = Objectives.Goal.HasBackpack });
                ui.list.Add(Carry("pick-up-knife", "Pick up your knife", "PocketKnife_A"));
            }
        }
        Undo.RecordObject(ui, "Setup HUD");
        RectTransform area = (RectTransform)ui.transform;
        area.anchorMin = area.anchorMax = area.pivot = Vector2.one;
        area.anchoredPosition = new Vector2(-24f, -66f); // below the item counter
        area.sizeDelta = Vector2.zero;
        ui.player = player;
        ui.inventory = player.GetComponent<Inventory>();
        ui.saveSystem = Object.FindAnyObjectByType<SaveSystem>();
        ui.newSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Items/Objective New.wav");
        ui.doneSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Items/Objective Done.wav");
        if (ui.row != null) Undo.DestroyObjectImmediate(ui.row.gameObject);

        Image board = PauseMenuSetup.MakeImage("Row", area, Color.white);
        board.sprite = GearSetup.WoodSprite("HotbarBoard", 80, 10f, false);
        board.type = Image.Type.Sliced;
        RectTransform rect = board.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(340f, 54f);

        ObjectiveRow row = board.gameObject.AddComponent<ObjectiveRow>();
        row.group = board.gameObject.AddComponent<CanvasGroup>();
        row.group.blocksRaycasts = row.group.interactable = false;

        row.box = PauseMenuSetup.MakeImage("Box", rect, new Color32(118, 82, 63, 255));
        row.box.sprite = GearSetup.WoodSprite("InventorySlot", 84, 9f, true);
        FromLeft(row.box.rectTransform, 8f, 38f, 38f);
        row.tick = PauseMenuSetup.MakeImage("Tick", row.box.transform, new Color32(0x8D, 0xD4, 0x9D, 255));
        row.tick.sprite = TickSprite();
        row.tick.rectTransform.sizeDelta = new Vector2(36f, 36f);

        row.label = PauseMenuSetup.MakeText("Text", rect, "Objective", 27, FontStyle.Bold, TextAnchor.MiddleLeft);
        PauseMenuSetup.Stretch(row.label.rectTransform);
        row.label.rectTransform.offsetMin = new Vector2(58f, 0f);
        Shadow shadow = row.label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        row.line = PauseMenuSetup.MakeImage("Line", rect, new Color32(0xE4, 0xF2, 0xE0, 230));
        FromLeft(row.line.rectTransform, 58f, 0f, 3f);
        board.gameObject.SetActive(false);
        ui.row = row;
        EditorUtility.SetDirty(ui);
    }

    private static Objectives.Objective Carry(string id, string text, string prefab)
    {
        ThrowableItem item = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Gear/{prefab}.prefab").GetComponent<ThrowableItem>();
        return new Objectives.Objective { id = id, text = text, goal = Objectives.Goal.CarriesItem, item = item };
    }

    private static void FromLeft(RectTransform rect, float left, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(left, 0f);
        rect.sizeDelta = new Vector2(width, height);
    }

    // A thick tick with round ends.
    private static Sprite TickSprite() => DrawSprite("Tick", 40, 0f, p =>
    {
        Vector2 a = new Vector2(-11f, 0f), b = new Vector2(-3.5f, -8f), c = new Vector2(12f, 9.5f);
        return new Vector2(1f, 3.4f - Mathf.Min(ToLine(p, a, b), ToLine(p, b, c)));
    });

    private static float ToLine(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 way = b - a;
        return (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude;
    }

    private static Image MakeFill(string name, RectTransform slot, Color color)
    {
        // Lighter along the top, like light on something round.
        Image bar = PauseMenuSetup.MakeImage(name, slot, color);
        bar.sprite = RoundedSprite("StaminaFill", 20, 6f, (y, inside) => y > 0.62f ? 1f : Mathf.Lerp(0.74f, 0.86f, y / 0.62f));
        bar.type = Image.Type.Sliced;
        RectTransform rect = bar.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(4f, 0f);
        rect.sizeDelta = new Vector2(BarWidth - 20f, 20f);
        return bar;
    }

    // A white square with round corners that can be stretched sideways and tinted. 'shade' gives its
    // brightness from the height (0 to 1) and the distance to the edge.
    internal static Sprite RoundedSprite(string name, int size, float radius, Func<float, float, float> shade) => DrawSprite(name, size, radius, p =>
    {
        Vector2 corner = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - Vector2.one * (size / 2f - radius);
        float inside = radius - Vector2.Max(corner, Vector2.zero).magnitude - Mathf.Min(Mathf.Max(corner.x, corner.y), 0f);
        return new Vector2(shade(p.y / size + 0.5f, inside), inside);
    });

    // 'draw' gives the brightness at a place from the middle, and the distance to the edge of the shape.
    private static Sprite DrawSprite(string name, int size, float radius, Func<Vector2, Vector2> draw)
    {
        const int Sharpness = 3;
        string path = $"{GearSetup.IconFolder}/{name}.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) return AssetDatabase.LoadAssetAtPath<Sprite>(path);

        int pixels = size * Sharpness;
        Texture2D texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false);
        for (int x = 0; x < pixels; x++)
        {
            for (int y = 0; y < pixels; y++)
            {
                Vector2 look = draw(new Vector2(x + 0.5f, y + 0.5f) / Sharpness - Vector2.one * (size / 2f));
                Color color = Color.white * look.x;
                color.a = Mathf.Clamp01(look.y * Sharpness + 0.5f);
                texture.SetPixel(x, y, color);
            }
        }
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f * Sharpness;
        importer.spriteBorder = Vector4.one * (radius * Sharpness * 1.4f);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
