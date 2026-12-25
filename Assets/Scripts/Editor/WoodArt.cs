using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Draws the wood of the menus: planks with uneven edges and flat, chunky sides, paint, pegs, nails, rope and
// a leaf. Everything is drawn once in greys and kept as a picture, and gets its color from HixzStyle.
// Delete the pictures that start with "Wood" and run Setup Pause Menu and Setup HUD to draw them again.
internal static class WoodArt
{
    private const int Sharpness = 2; // pixels per unit on a 1080p screen
    private const float Side = 6f;   // how wide the visible sides of a plank are

    // ---- Planks ----

    // Exactly this large, so nothing is stretched. Another number gives another plank.
    internal static Sprite Plank(int width, int height, int number, bool arrow = false) =>
        Draw($"Wood{(arrow ? "Arrow" : "Plank")}{width}x{height}_{number}", width, height, Vector4.zero, p => PlankAt(p, width, height, number, arrow));

    // For planks that get as wide as their text: only the middle is stretched.
    internal static Sprite WidePlank(int height)
    {
        int end = Mathf.Max(16, height / 2), width = end * 2 + 120;
        return Draw($"WoodWide{height}", width, height, new Vector4(end, 0f, end, 0f), p => PlankAt(p, width, height, 3, false));
    }

    private static Color PlankAt(Vector2 p, int width, int height, int number, bool arrow)
    {
        float side = Mathf.Min(Side, height * 0.11f), rough = Mathf.Min(3.4f, height * 0.05f);
        float left = p.x - 1f - Uneven(p.y, number + 11, rough, 23f);
        float right = width - 1f - p.x - Uneven(p.y, number + 23, rough, 19f);
        float bottom = p.y - 1f - Uneven(p.x, number + 37, rough, 64f);
        float top = height - 1f - p.y - Uneven(p.x, number + 41, rough, 71f);
        if (arrow) right = (width - 1f - p.x - Mathf.Abs(p.y - height * 0.5f) * 0.72f) * 0.81f;

        // Which side is closest decides how light it is, with hard edges in between like on a low-poly model.
        float inside = left, shade = 0.92f;
        void Edge(float distance, float light)
        {
            if (distance >= inside) return;
            inside = distance;
            shade = light;
        }
        Edge(right, 0.72f);
        Edge(bottom, 0.6f);
        Edge(top, 1f);
        float cut = Mathf.Min(9f, height * 0.13f);
        Edge((p.x + (height - p.y) - cut * (0.8f + 0.7f * Random(number, 1))) * 0.707f, 0.97f);
        Edge((p.x + p.y - cut * (0.8f + 0.7f * Random(number, 2))) * 0.707f, 0.7f);
        if (!arrow)
        {
            Edge((width - p.x + height - p.y - cut * (0.8f + 0.7f * Random(number, 3))) * 0.707f, 0.84f);
            Edge((width - p.x + p.y - cut * (0.8f + 0.7f * Random(number, 4))) * 0.707f, 0.58f);
        }
        if (inside > side) shade = 0.86f * Grain(p, width, height, number);
        return Grey(shade, inside);
    }

    // Long quiet stripes in a few flat tones, a knot away from the text, and a few thin cracks from the ends.
    private static float Grain(Vector2 p, int width, int height, int number)
    {
        float shift = number * 17.3f;
        Vector2 knot = new Vector2(width * (number % 2 == 0 ? 0.86f : 0.14f) + 30f * (Random(number, 5) - 0.5f), height * (0.3f + 0.4f * Random(number, 6)));
        Vector2 away = (p - knot) / new Vector2(3.2f, 1f);
        float bend = height > 60 && width > 200 ? 9f * Mathf.Exp(-away.sqrMagnitude / 90f) * Mathf.Sign(p.y - knot.y) : 0f;

        float stripes = Mathf.PerlinNoise(p.x * 0.0045f + shift, (p.y - bend) * 0.075f + shift);
        float tone = Mathf.Lerp(0.93f, 1.03f, Mathf.Floor(Mathf.Clamp01(stripes * 1.3f - 0.15f) * 5f) / 4f);
        float line = Mathf.PerlinNoise(p.x * 0.007f + shift + 50f, (p.y - bend) * 0.21f + shift);
        if (line > 0.7f) tone *= 0.93f;
        if (bend != 0f && away.magnitude < 5f) tone *= away.magnitude < 3f ? 0.74f : 0.86f;

        for (int i = 0; i < 2; i++)
        {
            float length = width * (0.05f + 0.08f * Random(number, 7 + i));
            float fromEnd = i == 0 ? p.x : width - p.x;
            float middle = height * (0.25f + 0.5f * Random(number, 9 + i)) + Uneven(p.x, number + 60 + i, 2f, 15f);
            if (fromEnd < length && Mathf.Abs(p.y - middle) < 1.5f * (1f - fromEnd / length)) tone *= 0.62f;
        }
        return tone;
    }

    // A coat of paint for a plank of this size, brushed on by hand: it stops just before the edges.
    internal static Sprite PaintFor(int width, int height, int number, bool arrow = false) =>
        Draw($"WoodPaint{(arrow ? "Arrow" : "")}{width}x{height}_{number}", width, height, Vector4.zero, p => PaintAt(p, width, height, number, arrow));

    internal static Sprite WidePaint(int height)
    {
        int end = Mathf.Max(16, height / 2), width = end * 2 + 120;
        return Draw($"WoodPaintWide{height}", width, height, new Vector4(end, 0f, end, 0f), p => PaintAt(p, width, height, 3, false));
    }

    private static Color PaintAt(Vector2 p, int width, int height, int number, bool arrow)
    {
        float edge = Mathf.Min(Side, height * 0.11f) + 2.5f;
        float right = arrow ? (width - p.x - Mathf.Abs(p.y - height * 0.5f) * 0.72f) * 0.81f : width - p.x;
        float ends = Mathf.Min(p.x, right) - edge - Uneven(p.y, number + 70, 7f, 5f);
        float sides = Mathf.Min(p.y, height - p.y) - edge - Uneven(p.x, number + 80, 2.5f, 26f);
        float strokes = Mathf.PerlinNoise(p.x * 0.006f + number, p.y * 0.24f);
        return Grey(strokes > 0.62f ? 1f : strokes > 0.36f ? 0.965f : 0.93f, Mathf.Min(ends, sides));
    }

    // ---- Small things ----

    // Cut into the wood: darkest at the top, where no light comes.
    internal static Sprite Groove(int height)
    {
        int end = height / 2, width = end * 2 + 24;
        return Draw($"WoodGroove{height}", width, height, new Vector4(end, 0f, end, 0f), p =>
        {
            float inside = Chamfered(p, width, height, height * 0.3f);
            float depth = Mathf.Max(3f, height * 0.16f);
            return Grey(inside > depth ? 1f : p.y > height * 0.5f ? 0.55f : 1.35f, inside);
        }, 0.72f);
    }

    // The end of a round piece of wood, with eight flat sides.
    internal static Sprite Peg(int size) => Draw($"WoodPeg{size}", size, size, Vector4.zero, p =>
    {
        Vector2 from = p - Vector2.one * (size * 0.5f);
        float turn = Mathf.Atan2(from.y, from.x), step = Mathf.PI / 4f;
        float middle = (Mathf.Floor(turn / step) + 0.5f) * step;
        float inside = size * 0.46f - from.magnitude * Mathf.Cos(turn - middle);
        float light = 0.76f + 0.2f * Mathf.Sin(middle + 0.5f);
        if (inside > size * 0.13f) light = from.magnitude > size * 0.17f && from.magnitude < size * 0.215f ? 0.84f : 0.92f;
        return Grey(light, inside);
    });

    internal static Sprite Nail() => Draw("WoodNail", 12, 12, Vector4.zero, p =>
    {
        Vector2 from = p - Vector2.one * 6f;
        return Grey(from.x + from.y * 1.6f > 2f ? 1f : 0.62f, 4.6f - from.magnitude);
    });

    // Repeats from top to bottom.
    internal static Sprite Rope() => Draw("WoodRope", 10, 14, Vector4.zero, p =>
    {
        float strand = Mathf.Repeat(p.y / 14f + p.x / 10f * 0.6f, 0.5f) * 2f;
        float bulge = 0.7f * Mathf.Sin(strand * Mathf.PI);
        float light = strand < 0.16f ? 0.55f : p.x < 3.4f ? 1f : p.x < 6.8f ? 0.9f : 0.74f;
        return Grey(light, Mathf.Min(p.x, 10f - p.x) - 1.2f + bulge);
    });

    // Two flat halves with a stem between them.
    internal static Sprite Leaf() => Draw("WoodLeaf", 48, 48, Vector4.zero, p =>
    {
        Vector2 from = p - new Vector2(24f, 24f);
        float along = (from.x + from.y) * 0.707f, across = (from.y - from.x) * 0.707f;
        float t = Mathf.InverseLerp(-17f, 22f, along);
        float width = t <= 0f || t >= 1f ? -1f : 10.5f * (t < 0.36f ? Mathf.Sqrt(t / 0.36f) : (1f - t) / 0.64f);
        float leaf = width - Mathf.Abs(across), stem = 1.3f - Mathf.Max(Mathf.Abs(across), Mathf.Max(-22f - along, along - 14f));
        if (stem > leaf || stem > 0f) return Grey(0.6f, Mathf.Max(stem, leaf));
        float vein = Mathf.Repeat(along - Mathf.Abs(across) * 0.9f, 8f);
        return Grey((across > 0f ? 1f : 0.82f) * (vein < 1f ? 0.88f : 1f), leaf);
    });

    // ---- Drawing ----

    // Wanders between 0 and 'most', in straight pieces of about 'step' long.
    private static float Uneven(float at, int number, float most, float step)
    {
        float place = at / step;
        int from = Mathf.FloorToInt(place);
        return most * Mathf.Lerp(Random(number, from), Random(number, from + 1), place - from);
    }

    private static float Random(int number, int index) => Mathf.Repeat(Mathf.Sin(number * 127.1f + index * 311.7f) * 43758.55f, 1f);

    private static float Chamfered(Vector2 p, float width, float height, float cut)
    {
        float x = Mathf.Min(p.x, width - p.x), y = Mathf.Min(p.y, height - p.y);
        return Mathf.Min(Mathf.Min(x, y), (x + y - cut) * 0.707f);
    }

    private static Color Grey(float light, float inside) => new Color(light, light, light, inside);

    // 'look' gives the brightness and, as alpha, the distance to the edge. 'border' is what keeps its shape
    // at the left and right when the picture is stretched.
    private static Sprite Draw(string name, int width, int height, Vector4 border, Func<Vector2, Color> look, float brightness = 1f)
    {
        string path = $"{GearSetup.IconFolder}/{name}.png";
        Sprite known = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (known != null) return known;

        // Every pixel is the average of four, so slanted lines stay smooth.
        Texture2D texture = new Texture2D(width * Sharpness, height * Sharpness, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[texture.width * texture.height];
        for (int i = 0; i < pixels.Length; i++)
        {
            float light = 0f, alpha = 0f;
            for (int k = 0; k < 4; k++)
            {
                Color here = look(new Vector2(i % texture.width + 0.25f + 0.5f * (k % 2), i / texture.width + 0.25f + 0.5f * (k / 2)) / Sharpness);
                light += here.r * brightness * 0.25f;
                alpha += Mathf.Clamp01(here.a * Sharpness + 0.5f) * 0.25f;
            }
            pixels[i] = new Color(light, light, light, alpha);
        }
        texture.SetPixels(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f * Sharpness;
        importer.spriteBorder = border * Sharpness;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
