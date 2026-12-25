using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The hiker of the HIXZ logo, traced from the logo file and cut into a body and two arms. The feet are at y = 0
// and he is 451 high. Together the parts are exactly the logo; don't change his shape. What sticks out at the
// joints, and the pointing fingers, hides behind the rest until he moves.
// MenuStageBuilder makes the figure on the hill from it, and PauseMenuSetup the flat one in the Escape menu.
internal static class HikerFigure
{
    internal const float Height = 451f;

    internal class Part
    {
        internal readonly string name;
        internal readonly Vector2 joint, disc; // what it turns around, and the round piece that keeps a bent joint smooth
        internal readonly float radius;
        internal readonly List<Vector2> outline = new List<Vector2>();

        internal Part(string name, Vector2 joint, Vector2 disc, float radius, int[] shape)
        {
            this.name = name;
            this.joint = joint;
            this.disc = disc;
            this.radius = radius;
            for (int i = 0; i < shape.Length; i += 2) outline.Add(new Vector2(shape[i], shape[i + 1]));
        }
    }

    // Left and right as we see him. The body turns around the middle between his feet.
    internal static readonly Part Body = new Part("Body", new Vector2(97f, 0f), new Vector2(66f, 325f), 15f, new[]
    {
        123,449, 101,449, 87,444, 84,439, 81,439, 81,435, 73,424, 72,409, 77,404, 78,393, 82,394, 84,386, 89,385, 92,382, 93,370, 80,354, 58,344,
        54,334, 56,320, 61,310, 65,307, 71,296, 76,277, 76,213, 63,166, 60,128, 50,100, 44,66, 44,53, 34,19, 34,8, 41,2, 53,2, 61,12,
        74,54, 77,78, 81,88, 94,146, 102,166, 110,177, 116,177, 118,175, 124,157, 126,76, 130,48, 129,25, 132,8, 136,2, 142,0, 151,1, 156,5,
        158,11, 154,139, 156,147, 155,185, 149,220, 150,251, 154,286, 169,327, 174,337, 172,350, 164,359, 154,361, 142,360, 136,363, 127,376, 126,381, 129,385,
        132,385, 133,389, 136,390, 136,393, 139,396, 140,406, 137,408, 141,412, 141,422, 144,430, 142,438, 131,444, 129,447,
    });
    internal static readonly Part LeftUpperArm = new Part("LeftUpperArm", new Vector2(62f, 328f), new Vector2(14f, 267f), 13f, new[]
    {
        70,345, 58,344, 33,318, 21,303, 0,269, 0,263, 6,257, 16,255, 26,262, 28,272, 43,286, 61,310, 72,316, 78,330,
    });
    internal static readonly Part LeftForearm = new Part("LeftForearm", new Vector2(14f, 267f), new Vector2(14f, 267f), 0f, new[]
    {
        0,269, 0,263, 14,250, 42,236, 65,229, 72,229, 78,228, 97,225, 99,229, 97,233, 80,238, 77,244, 71,246, 36,263, 28,270, 24,277, 14,281,
        5,277,
    });
    internal static readonly Part RightUpperArm = new Part("RightUpperArm", new Vector2(163f, 345f), new Vector2(223f, 371f), 11.5f, new[]
    {
        152,350, 158,334, 169,327, 176,338, 199,346, 236,365, 239,369, 237,375, 230,384, 215,382, 201,376, 169,366, 160,361,
    });
    internal static readonly Part RightForearm = new Part("RightForearm", new Vector2(223f, 371f), new Vector2(223f, 371f), 0f, new[]
    {
        236,365, 239,369, 237,375, 195,416, 171,430, 144,441, 134,440, 111,446, 108,440, 130,430, 141,422, 145,425, 151,423, 158,415, 192,387, 201,376, 210,364, 224,359,
    });

    // 'make' gets a part, what it hangs on, and the joint of that.
    internal static void AddArms(MenuHiker hiker, Func<Part, Transform, Vector2, Transform> make)
    {
        hiker.leftShoulder = make(LeftUpperArm, hiker.transform, Body.joint);
        hiker.leftElbow = make(LeftForearm, hiker.leftShoulder, LeftUpperArm.joint);
        hiker.rightShoulder = make(RightUpperArm, hiker.transform, Body.joint);
        hiker.rightElbow = make(RightForearm, hiker.rightShoulder, RightUpperArm.joint);
    }

    // ---- On the screen ----

    private const string PictureFolder = "Assets/Textures/Menu";
    private const int Sharpness = 2, Border = 3;

    // A flat figure of 451 high, with its feet at the pivot of 'holder'.
    internal static MenuHiker BuildFlat(RectTransform holder)
    {
        RectTransform Make(Part part, Transform parent, Vector2 parentJoint)
        {
            Image image = UIBuilder.MakeImage(part.name, parent, Color.white);
            image.sprite = Picture(part, out Rect area);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = ((RectTransform)parent).pivot;
            rect.pivot = (part.joint - area.min) / area.size;
            rect.sizeDelta = area.size;
            rect.anchoredPosition = part.joint - parentJoint;
            return rect;
        }
        MenuHiker hiker = Make(Body, holder, Body.joint).gameObject.AddComponent<MenuHiker>();
        hiker.name = "Hiker";
        AddArms(hiker, Make);
        hiker.height = Height;
        return hiker;
    }

    // White, with a soft edge of one pixel. Delete the pictures to have them drawn again.
    private static Sprite Picture(Part part, out Rect area)
    {
        Vector2 low = part.outline.Aggregate(Vector2.Min), high = part.outline.Aggregate(Vector2.Max);
        if (part.radius > 0f)
        {
            low = Vector2.Min(low, part.disc - Vector2.one * part.radius);
            high = Vector2.Max(high, part.disc + Vector2.one * part.radius);
        }
        low = new Vector2(Mathf.Floor(low.x), Mathf.Floor(low.y)) - Vector2.one * Border;
        high = new Vector2(Mathf.Ceil(high.x), Mathf.Ceil(high.y)) + Vector2.one * Border;
        area = new Rect(low, high - low);

        string path = $"{PictureFolder}/Hiker{part.name}.png";
        Sprite known = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (known != null) return known;

        Texture2D texture = new Texture2D((int)area.width * Sharpness, (int)area.height * Sharpness, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[texture.width * texture.height];
        for (int i = 0; i < pixels.Length; i++)
        {
            Vector2 at = low + new Vector2(i % texture.width + 0.5f, i / texture.width + 0.5f) / Sharpness;
            float inside = Mathf.Max(Inside(part.outline, at), part.radius - (at - part.disc).magnitude);
            pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(inside * Sharpness + 0.5f));
        }
        texture.SetPixels(pixels);
        Directory.CreateDirectory(PictureFolder);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f * Sharpness;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // How far a point is from the edge; below 0 outside.
    private static float Inside(List<Vector2> loop, Vector2 p)
    {
        bool inside = false;
        float nearest = float.MaxValue;
        for (int i = 0, j = loop.Count - 1; i < loop.Count; j = i++)
        {
            Vector2 a = loop[j], b = loop[i], way = b - a;
            nearest = Mathf.Min(nearest, (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude);
            if (a.y > p.y != b.y > p.y && p.x < a.x + (p.y - a.y) / way.y * way.x) inside = !inside;
        }
        return inside ? nearest : -nearest;
    }
}
