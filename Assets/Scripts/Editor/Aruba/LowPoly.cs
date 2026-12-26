using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Paint = ArubaLayout.Paint;
using Object = UnityEngine.Object;

// Puts together a flat-shaded low-poly model from simple shapes. Every triangle has one color, which is a
// small square in the picture T_Aruba.png.
internal class LowPoly
{
    private const int Squares = 16; // per side of the picture
    private const string PicturePath = "Assets/Textures/T_Aruba.png";

    private readonly List<Vector3> corners = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();

    internal int Triangles => corners.Count / 3;

    // ---- Colors ----

    // The tree shader keeps bark still, and knows it by its place in the picture: the right side of the fourth
    // square of four in the third row. Nothing else may be in the squares that it takes for a trunk.
    private static Vector2Int Square(Paint paint)
    {
        if (paint >= Paint.Bark && paint <= Paint.BarkPale) return new Vector2Int(15, 8 + (paint - Paint.Bark));
        int index = (int)paint - (paint > Paint.BarkPale ? 4 : 0);
        for (int i = 0; ; i++)
        {
            Vector2Int at = new Vector2Int(i % Squares, i / Squares), block = new Vector2Int(at.x / 4, at.y / 4);
            if (block == new Vector2Int(3, 2) || block == new Vector2Int(2, 1) || block == new Vector2Int(3, 1)) continue;
            if (index-- == 0) return at;
        }
    }

    internal static Vector2 Color(Paint paint) => ((Vector2)Square(paint) + Vector2.one * 0.5f) / Squares;

    internal static Texture2D SavePicture(Color[] colors)
    {
        Texture2D picture = new Texture2D(Squares, Squares);
        for (int i = 0; i < colors.Length; i++)
        {
            Vector2Int at = Square((Paint)i);
            picture.SetPixel(at.x, at.y, colors[i]);
        }
        byte[] file = picture.EncodeToPNG();
        Object.DestroyImmediate(picture);
        bool isNew = !File.Exists(PicturePath);
        if (isNew || !((ReadOnlySpan<byte>)File.ReadAllBytes(PicturePath)).SequenceEqual(file))
        {
            File.WriteAllBytes(PicturePath, file);
            AssetDatabase.ImportAsset(PicturePath);
        }
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
        if (isNew || importer.filterMode != FilterMode.Point)
        {
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath);
    }

    // ---- Triangles ----

    internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Paint paint)
    {
        if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-18f) return; // only a line: that has no side for the light
        corners.Add(a); corners.Add(b); corners.Add(c);
        Vector2 uv = Color(paint);
        uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
    }

    // Turned so that it can be seen from outside.
    internal void Facing(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Paint paint)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) >= 0f) Triangle(a, b, c, paint);
        else Triangle(a, c, b, paint);
    }

    internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Paint paint)
    {
        Facing(a, b, c, inside, paint);
        Facing(a, c, d, inside, paint);
    }

    internal void BothSides(Vector3 a, Vector3 b, Vector3 c, Paint paint)
    {
        Triangle(a, b, c, paint);
        Triangle(a, c, b, paint);
    }

    internal void Add(LowPoly other, Matrix4x4 place)
    {
        foreach (Vector3 corner in other.corners) corners.Add(place.MultiplyPoint3x4(corner));
        uvs.AddRange(other.uvs);
    }

    // Only what has one of these colors, up to a height.
    internal LowPoly Only(Paint[] paints, float below)
    {
        LowPoly part = new LowPoly();
        HashSet<Vector2> wanted = new HashSet<Vector2>();
        foreach (Paint paint in paints) wanted.Add(Color(paint));
        for (int i = 0; i < corners.Count; i += 3)
        {
            if (!wanted.Contains(uvs[i]) || Mathf.Min(corners[i].y, corners[i + 1].y, corners[i + 2].y) > below) continue;
            for (int k = 0; k < 3; k++) { part.corners.Add(corners[i + k]); part.uvs.Add(uvs[i + k]); }
        }
        return part;
    }

    internal void AddMirrored(LowPoly other)
    {
        for (int i = 0; i < other.corners.Count; i++)
        {
            int k = i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1; // the other way around, or it would be inside out
            corners.Add(Vector3.Scale(other.corners[k], new Vector3(-1f, 1f, 1f)));
            uvs.Add(other.uvs[k]);
        }
    }

    // ---- Shapes ----

    internal void Box(Vector3 middle, Vector3 size, Paint paint, Quaternion? turn = null, Paint? top = null)
    {
        Quaternion q = turn ?? Quaternion.identity;
        Vector3 P(int x, int y, int z) => middle + q * Vector3.Scale(size * 0.5f, new Vector3(x, y, z));
        Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), middle, paint);
        Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), middle, paint);
        Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), middle, paint);
        Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), middle, paint);
        Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), middle, top ?? paint);
        Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), middle, paint);
    }

    // A stem or branch through the given points. Ribs: every second corner lies this much deeper, like a cactus.
    internal void Tube(IList<Vector3> line, IList<float> radii, int sides, Func<int, Paint> paint, float ribs = 0f, bool roundTop = false, bool closed = false)
    {
        Vector3[] before = null, first = null;
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 along = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 right = Vector3.Cross(along, Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.right).normalized, up = Vector3.Cross(right, along);
            Vector3[] ring = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float angle = s * Mathf.PI * 2f / sides, radius = radii[i] * (s % 2 == 1 ? 1f - ribs : 1f);
                ring[s] = line[i] + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
            }
            if (before != null)
            {
                Vector3 inside = (line[i] + line[i - 1]) * 0.5f;
                for (int s = 0; s < sides; s++) Quad(before[s], before[(s + 1) % sides], ring[(s + 1) % sides], ring[s], inside, paint(s));
            }
            before = ring;
            if (i == 0) first = ring;
        }
        Vector3 end = line[line.Count - 1], last = (end - line[line.Count - 2]).normalized;
        Vector3 tip = end + last * (roundTop ? radii[radii.Count - 1] * 0.7f : 0f);
        for (int s = 0; s < sides; s++) Facing(before[s], before[(s + 1) % sides], tip, end - last, paint(s));
        if (!closed) return;
        for (int s = 0; s < sides; s++) Facing(first[s], first[(s + 1) % sides], line[0], end, paint(s));
    }

    // A bumpy ball: a tree crown, a bush or a rock. The light color is on top.
    internal void Blob(Vector3 middle, Vector3 size, int detail, float uneven, System.Random random, Paint light, Paint normal, Paint dark, float turn = 0f, float flatBelow = -1f)
    {
        (Vector3[] points, int[] triangles) = detail == 0 ? Ball0 : Ball1;
        Quaternion q = Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f), yaw = Quaternion.Euler(0f, turn, 0f);
        Vector3[] at = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = q * points[i] * (1f + ((float)random.NextDouble() * 2f - 1f) * uneven);
            p.y = Mathf.Max(p.y, flatBelow);
            at[i] = middle + yaw * Vector3.Scale(p, size * 0.5f);
        }
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = at[triangles[i]], b = at[triangles[i + 1]], c = at[triangles[i + 2]];
            Vector3 face = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(face, (a + b + c) / 3f - middle) < 0f) face = -face;
            float height = face.y + ((float)random.NextDouble() - 0.5f) * 0.5f;
            Facing(a, b, c, middle, height > 0.45f ? light : height > -0.35f ? normal : dark);
        }
    }

    private static readonly (Vector3[], int[]) Ball0 = MakeBall(0), Ball1 = MakeBall(1);

    private static (Vector3[], int[]) MakeBall(int detail)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        List<Vector3> points = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
            new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;
        List<int> triangles = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        for (int round = 0; round < detail; round++)
        {
            Dictionary<(int, int), int> middles = new Dictionary<(int, int), int>();
            int Middle(int a, int b)
            {
                (int, int) key = (Mathf.Min(a, b), Mathf.Max(a, b));
                if (middles.TryGetValue(key, out int found)) return found;
                points.Add(((points[a] + points[b]) * 0.5f).normalized);
                return middles[key] = points.Count - 1;
            }
            List<int> finer = new List<int>();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                finer.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            triangles = finer;
        }
        return (points.ToArray(), triangles.ToArray());
    }

    // ---- Saving ----

    internal Mesh ToMesh(string name)
    {
        Mesh mesh = new Mesh { name = name, indexFormat = corners.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(corners);
        mesh.SetUVs(0, uvs);
        int[] order = new int[corners.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        mesh.SetTriangles(order, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
