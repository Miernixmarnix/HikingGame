using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Draws the picture of sand and small stones for the paths of Aruba, and the relief that belongs to it. Both repeat
// without a seam. Delete the pictures in Assets/Textures and build again to have them drawn again.
internal static class ArubaGrain
{
    private const string PicturePath = "Assets/Textures/T_ArubaGrain.png", ReliefPath = "Assets/Textures/T_ArubaGrainRelief.png", MaterialPath = "Assets/Materials/M_ArubaGround.mat";
    private const int Size = 512;

    internal static Material GroundMaterial(Texture2D colors)
    {
        if (!File.Exists(PicturePath) || !File.Exists(ReliefPath)) Draw();
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Trailhead/Aruba Ground"));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.SetTexture("_BaseMap", colors);
        material.SetTexture("_Grain", AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath));
        material.SetTexture("_GrainNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(ReliefPath));
        return material;
    }

    private static void Draw()
    {
        System.Random random = new System.Random(15);
        float R() => (float)random.NextDouble();
        float[] sand = new float[Size * Size], high = new float[Size * Size], kind = new float[Size * Size], patches = new float[Size * Size];

        // Grains: noise of one and of three pixels.
        for (int i = 0; i < sand.Length; i++) sand[i] = R();
        float[] coarse = Repeating(random, 170, 1);
        for (int i = 0; i < sand.Length; i++) sand[i] = Mathf.Clamp01(0.5f + (sand[i] - 0.5f) * 0.55f + (coarse[i] - 0.5f) * 0.75f);

        // Stones of three sizes, each a rounded and slightly pointed blob of its own.
        foreach ((int count, float from, float to) in new[] { (2600, 1.6f, 3f), (620, 3f, 6f), (95, 6f, 12f) })
        {
            for (int k = 0; k < count; k++)
            {
                float x = R() * Size, y = R() * Size, radius = Mathf.Lerp(from, to, R() * R()), turn = R() * 6.28f, flat = Mathf.Lerp(0.6f, 1f, R()), tone = R(), top = Mathf.Lerp(0.55f, 1f, radius / 12f) * Mathf.Lerp(0.8f, 1f, R());
                float a = R() * 6.28f, b = R() * 6.28f;
                int reach = Mathf.CeilToInt(radius * 1.4f);
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        float u = dx * Mathf.Cos(turn) + dy * Mathf.Sin(turn), v = (dy * Mathf.Cos(turn) - dx * Mathf.Sin(turn)) / flat, around = Mathf.Atan2(v, u);
                        float edge = radius * (1f + 0.13f * Mathf.Sin(around * 3f + a) + 0.08f * Mathf.Sin(around * 5f + b)), inside = 1f - Mathf.Sqrt(u * u + v * v) / edge;
                        if (inside <= 0f) continue;
                        int at = ((int)x + dx + Size) % Size + ((int)y + dy + Size) % Size * Size;
                        float height = top * Mathf.Min(1f, 0.45f + inside * 1.5f);
                        if (height <= high[at]) continue;
                        high[at] = height;
                        kind[at] = tone;
                    }
                }
            }
        }

        float[] one = Repeating(random, 6, 1), two = Repeating(random, 14, 1), three = Repeating(random, 34, 1);
        for (int i = 0; i < patches.Length; i++) patches[i] = Mathf.Clamp01(0.5f + (one[i] * 0.55f + two[i] * 0.3f + three[i] * 0.15f - 0.5f) * 1.7f);

        Color[] picture = new Color[Size * Size], relief = new Color[Size * Size];
        float High(int x, int y) { int at = (x + Size) % Size + (y + Size) % Size * Size; return high[at] * 1.3f + sand[at] * 0.28f; }
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int i = x + y * Size;
                picture[i] = new Color(sand[i], high[i], kind[i], patches[i]);
                Vector2 slope = new Vector2(High(x - 1, y) - High(x + 1, y), High(x, y - 1) - High(x, y + 1)) * 0.8f;
                relief[i] = new Color(Mathf.Clamp01(slope.x * 0.5f + 0.5f), Mathf.Clamp01(slope.y * 0.5f + 0.5f), 1f, 1f);
            }
        }
        Save(PicturePath, picture);
        Save(ReliefPath, relief);
    }

    // Smooth noise with this many waves per side.
    private static float[] Repeating(System.Random random, int waves, float strength)
    {
        float[] corners = new float[waves * waves], result = new float[Size * Size];
        for (int i = 0; i < corners.Length; i++) corners[i] = (float)random.NextDouble();
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float u = x * waves / (float)Size, v = y * waves / (float)Size;
                int cx = (int)u, cy = (int)v;
                float At(int ax, int ay) => corners[ax % waves + ay % waves * waves];
                float s = Mathf.SmoothStep(0f, 1f, u - cx), t = Mathf.SmoothStep(0f, 1f, v - cy);
                result[x + y * Size] = Mathf.Lerp(Mathf.Lerp(At(cx, cy), At(cx + 1, cy), s), Mathf.Lerp(At(cx, cy + 1), At(cx + 1, cy + 1), s), t) * strength;
            }
        }
        return result;
    }

    private static void Save(string path, Color[] pixels)
    {
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
        texture.SetPixels(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.alphaIsTransparency = false;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 8;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }
}
