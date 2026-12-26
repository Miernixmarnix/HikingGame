using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Finds out what the player can ever see. Every thing gets a color of its own, and then it takes small pictures in all
// directions from many places. What is in none of them doesn't have to be in the game.
internal class SeenFromPath : IDisposable
{
    private const int Size = 384;           // pixels, for 90 degrees
    private const float Square = 14f, Reach = 130f;

    private class Part
    {
        public readonly List<Vector3> corners = new List<Vector3>();
        public readonly List<Color32> colors = new List<Color32>();
        public Mesh mesh;
    }

    private readonly Dictionary<Vector2Int, Part> parts = new Dictionary<Vector2Int, Part>();
    private int things;

    // Returns the number of the thing.
    internal int Add(Vector3[] corners, int[] triangles, Matrix4x4 place)
    {
        int number = ++things;
        Color32 color = new Color32((byte)(number & 255), (byte)(number >> 8 & 255), (byte)(number >> 16 & 255), 255);
        Vector3 at = place.MultiplyPoint3x4(corners[0]);
        Vector2Int key = Vector2Int.FloorToInt(new Vector2(at.x, at.z) / Square);
        if (!parts.TryGetValue(key, out Part part)) parts[key] = part = new Part();
        foreach (int i in triangles)
        {
            part.corners.Add(place.MultiplyPoint3x4(corners[i]));
            part.colors.Add(color);
        }
        return number;
    }

    // For every thing the most pixels that it had in one picture. 'seen' hears which things are visible from which eye.
    internal int[] Look(IReadOnlyList<Vector3> eyes, Action<int, int> seen)
    {
        foreach (Part part in parts.Values)
        {
            part.mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            part.mesh.SetVertices(part.corners);
            part.mesh.SetColors(part.colors);
            part.mesh.SetTriangles(Enumerable.Range(0, part.corners.Count).ToArray(), 0);
            part.mesh.RecalculateBounds();
        }
        Material plain = new Material(Shader.Find("Hidden/Internal-Colored"));
        plain.SetInt("_SrcBlend", (int)BlendMode.One);
        plain.SetInt("_DstBlend", (int)BlendMode.Zero);
        plain.SetInt("_Cull", (int)CullMode.Off);
        plain.SetInt("_ZWrite", 1);
        plain.SetInt("_ZTest", (int)CompareFunction.LessEqual);

        RenderTexture picture = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Texture2D copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
        CommandBuffer draw = new CommandBuffer();
        int[] most = new int[things + 1], count = new int[things + 1];
        List<int> found = new List<int>();
        Matrix4x4 lens = Matrix4x4.Perspective(90f, 1f, 0.1f, Reach * 1.5f), flip = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
        Quaternion[] ways = { Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(0f, 270f, 0f), Quaternion.Euler(-90f, 0f, 0f) };
        for (int e = 0; e < eyes.Count; e++)
        {
            Part[] near = parts.Values.Where(p => p.mesh.bounds.SqrDistance(eyes[e]) < Reach * Reach).ToArray();
            foreach (Quaternion way in ways)
            {
                draw.Clear();
                draw.SetRenderTarget(picture);
                draw.ClearRenderTarget(true, true, Color.clear);
                Matrix4x4 view = flip * Matrix4x4.TRS(eyes[e], way, Vector3.one).inverse;
                draw.SetViewProjectionMatrices(view, lens);
                Plane[] sides = GeometryUtility.CalculateFrustumPlanes(lens * view);
                foreach (Part part in near) if (GeometryUtility.TestPlanesAABB(sides, part.mesh.bounds)) draw.DrawMesh(part.mesh, Matrix4x4.identity, plain, 0, 0);
                Graphics.ExecuteCommandBuffer(draw);
                RenderTexture.active = picture;
                copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);

                found.Clear();
                foreach (Color32 c in copy.GetPixelData<Color32>(0))
                {
                    int number = c.r | c.g << 8 | c.b << 16;
                    if (number == 0 || number > things) continue;
                    if (count[number]++ == 0) found.Add(number);
                }
                foreach (int number in found)
                {
                    most[number] = Mathf.Max(most[number], count[number]);
                    count[number] = 0;
                    seen(e, number);
                }
            }
        }
        RenderTexture.active = null;
        draw.Release();
        Object.DestroyImmediate(picture);
        Object.DestroyImmediate(copy);
        Object.DestroyImmediate(plain);
        return most;
    }

    public void Dispose()
    {
        foreach (Part part in parts.Values) if (part.mesh != null) Object.DestroyImmediate(part.mesh);
    }
}
