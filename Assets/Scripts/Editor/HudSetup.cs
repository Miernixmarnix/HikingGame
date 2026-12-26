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
        if (screen != null) GearSetup.BuildParts(screen);
        PickupCounterUI counter = canvas.GetComponentInChildren<PickupCounterUI>(true);
        if (counter != null) PlayerSetup.StyleCounter(counter);

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[HUD] The crosshair, the stamina bar, the hotbar, the open backpack, the prompts and the objectives are new. Save the scene to keep them.");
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
        Image edge = UIBuilder.MakeImage("Crosshair", canvas, new Color(0f, 0f, 0f, 0.3f));
        Undo.RegisterCreatedObjectUndo(edge.gameObject, "Setup HUD");
        edge.transform.SetAsFirstSibling();
        Image dot = UIBuilder.MakeImage("Dot", edge.transform, Color.white);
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

        Image board = UIBuilder.MakeImage("StaminaBar", canvas, Color.white);
        Undo.RegisterCreatedObjectUndo(board.gameObject, "Setup HUD");
        board.sprite = GearSetup.WoodSprite("HotbarBoard", 80, 10f, false);
        board.type = Image.Type.Sliced;
        RectTransform rect = board.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(Margin, Margin);
        rect.sizeDelta = new Vector2(BarWidth, BarHeight);

        Image slot = UIBuilder.MakeImage("Slot", rect, SlotColor);
        slot.sprite = RoundedSprite("StaminaSlot", 28, 8f, (y, inside) => Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(inside / Mathf.Lerp(3f, 7f, y))));
        slot.type = Image.Type.Sliced;
        UIBuilder.Stretch(slot.rectTransform);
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
            RectTransform holder = UIBuilder.MakeRect("Objectives", canvas);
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

        // Lined up on the right with the counter above it; ObjectiveRow puts the mark in front of the text.
        RectTransform rect = UIBuilder.MakeRect("Row", area);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(300f, 30f);

        ObjectiveRow row = rect.gameObject.AddComponent<ObjectiveRow>();
        row.group = rect.gameObject.AddComponent<CanvasGroup>();
        row.group.blocksRaycasts = row.group.interactable = false;
        row.spacing = 36f;

        row.label = UIBuilder.MakePlainText("Text", rect, "Objective", 22, false, TextAnchor.MiddleRight);
        UIBuilder.Stretch(row.label.rectTransform);

        // A thin ring with a tick in it that comes out a little at the top right.
        row.mark = UIBuilder.MakeImage("Mark", rect, Color.white);
        row.mark.sprite = DrawSprite("ObjectiveMark", 22, 0f, p => EdgedLine(Mathf.Abs(p.magnitude - 8f), 0.9f), 0f);
        row.mark.rectTransform.anchorMin = row.mark.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        row.mark.rectTransform.sizeDelta = Vector2.one * 22f;
        row.tick = UIBuilder.MakeImage("Tick", row.mark.transform, Color.white);
        row.tick.sprite = DrawSprite("ObjectiveTick", 26, 0f, p =>
        {
            Vector2 a = new Vector2(-4.5f, 0.5f), b = new Vector2(-1f, -3.5f), c = new Vector2(8f, 8f);
            return EdgedLine(Mathf.Min(ToLine(p, a, b), ToLine(p, b, c)), 1.5f);
        }, 0f);
        row.tick.rectTransform.sizeDelta = Vector2.one * 26f;

        row.line = UIBuilder.MakeImage("Line", rect, Color.white);
        row.line.rectTransform.anchorMin = row.line.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        row.line.rectTransform.pivot = new Vector2(0f, 0.5f);
        row.line.rectTransform.sizeDelta = new Vector2(0f, 2f);
        rect.gameObject.SetActive(false);
        ui.row = row;
        EditorUtility.SetDirty(ui);
    }

    private static Objectives.Objective Carry(string id, string text, string prefab)
    {
        ThrowableItem item = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Gear/{prefab}.prefab").GetComponent<ThrowableItem>();
        return new Objectives.Objective { id = id, text = text, goal = Objectives.Goal.CarriesItem, item = item };
    }

    // A white line with a dark edge like the one of the text, for DrawSprite.
    private static Vector2 EdgedLine(float distance, float half)
    {
        float white = Mathf.Clamp01((half - distance) * Sharpness + 0.5f), edge = 0.65f * Mathf.Clamp01((half + 1f - distance) * Sharpness + 0.5f);
        float alpha = white + edge * (1f - white);
        return new Vector2(alpha > 0f ? white / alpha : 0f, (alpha - 0.5f) / Sharpness);
    }

    internal static float ToLine(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 way = b - a;
        return (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude;
    }

    private static Image MakeFill(string name, RectTransform slot, Color color)
    {
        // Lighter along the top, like light on something round.
        Image bar = UIBuilder.MakeImage(name, slot, color);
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
    // 'border' is how much of each side keeps its shape when the sprite is stretched.
    internal const int Sharpness = 3;

    internal static Sprite DrawSprite(string name, int size, float radius, Func<Vector2, Vector2> draw, float border = -1f)
    {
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
        importer.spriteBorder = Vector4.one * (border >= 0f ? border * Sharpness : radius * Sharpness * 1.4f);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
