using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Draws the round HIXZ badge from the exact shapes of the logo: the hiker on two hills in a green circle.
// It is made once; delete the picture and run Trailhead > Setup Lighter And Knife to draw it again.
internal static class HixzBadge
{
    private const string Path = "Assets/Textures/T_HixzBadge.png";
    private const int Size = 512, Fine = 4; // every pixel is the average of Fine x Fine places

    private static readonly Color Green = new Color32(0x39, 0x60, 0x5F, 255);

    // In pixels, x to the right and y down.
    private static readonly Color BackColor = new Color32(0x86, 0xA0, 0x9E, 255), FrontColor = new Color32(0xBB, 0xC9, 0xC9, 255);
    private static readonly List<Vector2> BackHill = Points(338, 433, 357, 426, 395, 417, 435, 405, 458, 410, 512, 436, 512, 512, 420, 480);
    private static readonly List<Vector2> FrontHill = Points(0, 416, 38, 387, 78, 367, 161, 366, 189, 391, 228, 410, 265, 411, 306, 422, 400, 468, 512, 500, 512, 512, 0, 512);

    internal static Texture2D Texture()
    {
        Texture2D picture = AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
        if (picture != null) return picture;

        List<(List<Vector2> shape, Color color)> layers = new List<(List<Vector2>, Color)> { (BackHill, BackColor), (FrontHill, FrontColor) };
        // Together these parts are exactly the hiker of the logo.
        foreach (HikerFigure.Part part in new[] { HikerFigure.LeftUpperArm, HikerFigure.LeftForearm, HikerFigure.RightUpperArm, HikerFigure.RightForearm, HikerFigure.Body })
        {
            layers.Add((part.outline.ConvertAll(p => new Vector2(168.5f + 0.735f * p.x, 426f - 0.757f * p.y)), Color.white));
        }

        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                Color sum = Color.clear;
                float inside = 0f;
                for (int i = 0; i < Fine * Fine; i++)
                {
                    Vector2 p = new Vector2(x + (i % Fine + 0.5f) / Fine, y + (i / Fine + 0.5f) / Fine);
                    Color color = Green;
                    foreach ((List<Vector2> shape, Color paint) in layers) if (Contains(shape, p)) color = paint;
                    sum += color;
                    if ((p - Vector2.one * (Size / 2f)).sqrMagnitude <= Size * Size / 4f) inside++;
                }
                sum /= Fine * Fine;
                sum.a = inside / (Fine * Fine); // see-through outside the circle, but with the color going on
                texture.SetPixel(x, Size - 1 - y, sum);
            }
        }
        File.WriteAllBytes(Path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(Path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Path);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 8;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
    }

    private static List<Vector2> Points(params float[] numbers)
    {
        List<Vector2> points = new List<Vector2>();
        for (int i = 0; i < numbers.Length; i += 2) points.Add(new Vector2(numbers[i], numbers[i + 1]));
        return points;
    }

    private static bool Contains(List<Vector2> shape, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = shape.Count - 1; i < shape.Count; j = i++)
        {
            Vector2 a = shape[i], b = shape[j];
            if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }
}
