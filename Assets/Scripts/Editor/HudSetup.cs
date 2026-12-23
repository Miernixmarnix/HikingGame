using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Everything on screen while playing: the stamina bar at the bottom left, the hotbar at the bottom
// middle and the small things around them. Run it in the day scene and in the night scene; both then
// look the same. Safe to run again: it throws its own parts away and makes them anew.
public static class HudSetup
{
    private const float BarWidth = 330f, BarHeight = 40f, Margin = 26f;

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
        BuildStamina(canvas.transform, player);

        InventoryUI screen = Object.FindAnyObjectByType<InventoryUI>();
        if (screen != null) GearSetup.BuildSlots(screen);

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[HUD] The stamina bar and the hotbar are new. Save the scene to keep them.");
    }

    // As large on every screen as on a 1080p one, like the inventory and the pause menu.
    private static void ScaleWithScreen(Canvas canvas)
    {
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        Undo.RecordObject(scaler, "Setup HUD");
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        Resize(canvas.transform.Find("CrosshairLine1"), new Vector2(20f, 3f));
        Resize(canvas.transform.Find("CrosshairLine2"), new Vector2(3f, 20f));
    }

    private static void Resize(Transform line, Vector2 size)
    {
        if (line == null) return;
        Undo.RecordObject(line, "Setup HUD");
        ((RectTransform)line).sizeDelta = size;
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
    internal static Sprite RoundedSprite(string name, int size, float radius, Func<float, float, float> shade)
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
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / Sharpness - Vector2.one * (size / 2f);
                Vector2 corner = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - Vector2.one * (size / 2f - radius);
                float inside = radius - Vector2.Max(corner, Vector2.zero).magnitude - Mathf.Min(Mathf.Max(corner.x, corner.y), 0f);
                Color color = Color.white * shade((y + 0.5f) / pixels, inside);
                color.a = Mathf.Clamp01(inside * Sharpness + 0.5f);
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
