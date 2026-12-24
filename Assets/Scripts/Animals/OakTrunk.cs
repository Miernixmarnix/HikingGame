using System.Collections.Generic;
using UnityEngine;

// The bark of a big oak as something to climb on: how far the trunk reaches at every height and in
// every direction. An angle of 0 is the side with the hollow.
public class OakTrunk
{
    public const float Top = 3.2f;                          // the branches begin above this
    public static readonly Vector3 Hole = new Vector3(0f, 2.09f, 1.12f); // in the model

    private const int Turns = 72, Rows = 48;
    private const float RowHeight = 0.1f, Smooth = 1.16f;   // the radius where the hollow is
    private static readonly Dictionary<Mesh, float[]> measured = new Dictionary<Mesh, float[]>();

    private readonly Transform oak;
    private readonly float[] radii;

    public OakTrunk(Transform oak)
    {
        MeshFilter filter = oak.GetComponentInChildren<MeshFilter>();
        this.oak = filter.transform;
        if (!measured.TryGetValue(filter.sharedMesh, out radii)) measured[filter.sharedMesh] = radii = Measure(filter.sharedMesh);
    }

    public Vector3 ToWorld(Vector3 inModel) => oak.TransformPoint(inModel);
    public Vector3 WayToWorld(Vector3 inModel) => oak.TransformDirection(inModel);
    public Vector3 ToModel(Vector3 world) => oak.InverseTransformPoint(world);

    public float AngleOf(Vector3 world)
    {
        Vector3 p = ToModel(world);
        return Mathf.Atan2(p.x, p.z);
    }

    public static Vector3 Outward(float angle) => new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

    public float Radius(float angle, float height)
    {
        float column = Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * Turns, row = Mathf.Clamp(height / RowHeight, 0f, Rows - 1.001f);
        int c = (int)column % Turns, d = (c + 1) % Turns, r = (int)row;
        return Mathf.Lerp(Mathf.Lerp(radii[r * Turns + c], radii[r * Turns + d], column - (int)column), Mathf.Lerp(radii[(r + 1) * Turns + c], radii[(r + 1) * Turns + d], column - (int)column), row - r);
    }

    // The place on the bark and which way it faces, both in the world.
    public Vector3 PointAt(float angle, float height, out Vector3 normal)
    {
        Vector3 At(float a, float h) => Outward(a) * Radius(a, h) + Vector3.up * h;
        const float Step = 0.09f;
        normal = WayToWorld(Vector3.Cross(At(angle + Step, height) - At(angle - Step, height), At(angle, height + Step) - At(angle, height - Step)).normalized);
        return ToWorld(At(angle, height));
    }

    // Whether the straight way between two places on the bark leads over the hollow.
    public static bool CrossesHole(float fromAngle, float fromHeight, float angle, float height)
    {
        float turn = Turn(fromAngle, angle);
        for (int i = 0; i <= 10; i++)
        {
            float a = Turn(0f, fromAngle + turn * i / 10f), h = Mathf.Lerp(fromHeight, height, i / 10f);
            if (Mathf.Abs(a) * Smooth < 0.42f && Mathf.Abs(h - Hole.y) < 0.45f) return true;
        }
        return false;
    }

    public static float Turn(float from, float to) => Mathf.DeltaAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad;

    // Only the trunk counts: its color sits on the right side of the bark swatch in the palette texture.
    private static float[] Measure(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.triangles;
        List<Vector3> bark = new List<Vector3>();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector2 at = uv[triangles[i]] * 4f;
            if ((int)at.x == 3 && (int)at.y == 2 && at.x - (int)at.x > 0.65f) for (int k = 0; k < 3; k++) bark.Add(vertices[triangles[i + k]]);
        }

        float[] result = new float[Turns * Rows];
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Turns; c++)
            {
                float angle = c * Mathf.PI * 2f / Turns, height = r * RowHeight, side = Turn(0f, angle);
                float radius = 0f;
                bool hole = Mathf.Abs(side) * Smooth < 0.36f && Mathf.Abs(height - Hole.y) < 0.36f;
                if (!hole) for (int i = 0; i < bark.Count; i += 3) radius = Mathf.Max(radius, Reach(Outward(angle), height, bark[i], bark[i + 1], bark[i + 2]));
                result[r * Turns + c] = radius > 0f ? radius : Smooth;
            }
        }
        return result;
    }

    // How far a level line from the middle of the trunk goes before it leaves through this triangle.
    private static float Reach(Vector3 way, float height, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 one = b - a, two = c - a, p = Vector3.Cross(way, two);
        float det = Vector3.Dot(one, p);
        if (Mathf.Abs(det) < 1e-7f) return 0f;
        Vector3 from = new Vector3(0f, height, 0f) - a, q = Vector3.Cross(from, one);
        float u = Vector3.Dot(from, p) / det, v = Vector3.Dot(way, q) / det;
        return u < 0f || v < 0f || u + v > 1f ? 0f : Mathf.Max(Vector3.Dot(two, q) / det, 0f);
    }
}
