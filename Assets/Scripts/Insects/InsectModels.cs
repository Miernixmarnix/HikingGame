using System.Collections.Generic;
using UnityEngine;

// Builds the low-poly insects. Every model is about 1 long, looks along +Z and stands on Y = 0.
// What the extra numbers mean is explained in Insects.shader.
public static class InsectModels
{
    private const int Body = 0, Leg = 1, Wing = 2, Cover = 3;

    private static readonly Color Black = new Color(0.11f, 0.1f, 0.11f, 0.5f);
    private static readonly Color Red = new Color(0.86f, 0.17f, 0.1f, 0.5f);
    private static readonly Color White = new Color(0.95f, 0.93f, 0.88f, 0f);
    private static readonly Color Rust = new Color(0.8f, 0.34f, 0.16f, 0.3f);
    private static readonly Color DarkRust = new Color(0.4f, 0.16f, 0.1f, 0.4f);
    private static readonly Color Green = new Color(0.13f, 0.32f, 0.28f, 0.6f);
    private static readonly Color PaleWing = new Color(0.8f, 0.8f, 0.76f, 0.2f);

    private class Builder
    {
        public readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(), hinges = new List<Vector3>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<Vector4> parts = new List<Vector4>();
        public int part;
        public float side, phase;
        public Vector3 hinge;

        // 'outward' says which way the front has to face.
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 outward, float wa = 0f, float wb = 0f, float wc = 0f)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, c, wb, wc) = (c, b, wc, wb);
                normal = -normal;
            }
            Corner(a, normal, color, wa);
            Corner(b, normal, color, wb);
            Corner(c, normal, color, wc);
        }

        private void Corner(Vector3 point, Vector3 normal, Color color, float weight)
        {
            points.Add(point);
            normals.Add(normal);
            colors.Add(color);
            parts.Add(new Vector4(part, side, weight, phase));
            hinges.Add(hinge);
        }

        // Part of a ball: 'from' and 'to' are angles around Y, starting at +Z; 'low' is how far down it goes.
        public void Ball(Vector3 center, Vector3 radius, Color color, int around = 6, int rows = 4, float from = 0f, float to = 360f, float low = -90f)
        {
            Vector3 At(int column, int row)
            {
                float turn = Mathf.Lerp(from, to, column / (float)around) * Mathf.Deg2Rad, up = Mathf.Lerp(low, 90f, row / (float)rows) * Mathf.Deg2Rad;
                return Vector3.Scale(radius, new Vector3(Mathf.Sin(turn) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(turn) * Mathf.Cos(up)));
            }
            for (int column = 0; column < around; column++)
            {
                for (int row = 0; row < rows; row++)
                {
                    Vector3 a = At(column, row), b = At(column + 1, row), c = At(column, row + 1), d = At(column + 1, row + 1);
                    Vector3 outward = a + b + c + d;
                    if ((a - b).sqrMagnitude > 1e-6f) Triangle(center + a, center + b, center + d, color, outward);
                    if ((c - d).sqrMagnitude > 1e-6f) Triangle(center + a, center + d, center + c, color, outward);
                }
            }
        }

        public void Stick(Vector3 a, Vector3 b, float width, Color color, float wa = 0f, float wb = 0f)
        {
            Vector3 along = (b - a).normalized, one = Vector3.Cross(along, Vector3.forward).normalized * width, two = Vector3.Cross(along, one).normalized * width;
            Vector3[] ring = { one, -0.5f * one + 0.87f * two, -0.5f * one - 0.87f * two };
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = ring[i], q = ring[(i + 1) % 3];
                Triangle(a + p, a + q, b + q, color, p + q, wa, wa, wb);
                Triangle(a + p, b + q, b + p, color, p + q, wa, wb, wb);
            }
        }

        public void Dot(Vector3 center, Vector3 outward, float radius, Color color, int sides = 5)
        {
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, outward);
            Vector3 At(int i) => center + turn * new Vector3(Mathf.Sin(i * Mathf.PI * 2f / sides), 0f, Mathf.Cos(i * Mathf.PI * 2f / sides)) * radius;
            for (int i = 0; i < sides; i++) Triangle(center, At(i), At(i + 1), color, outward);
        }

        // Three legs on each side. Neighbors step in turn, like real insects.
        public void Legs(float hipX, float hipY, float[] hipZ, float kneeX, float kneeY, float footX, float[] footZ, float width, Color color)
        {
            part = Leg;
            for (int i = 0; i < 6; i++)
            {
                float s = i < 3 ? 1f : -1f;
                int row = i % 3;
                phase = (row + (i < 3 ? 0 : 1)) % 2 * Mathf.PI;
                Vector3 hip = new Vector3(s * hipX, hipY, hipZ[row]), foot = new Vector3(s * footX, 0f, footZ[row]);
                Vector3 knee = new Vector3(s * kneeX, kneeY, Mathf.Lerp(hip.z, foot.z, 0.5f));
                Stick(hip, knee, width, color, 0f, 0.45f);
                Stick(knee, foot, width * 0.8f, color, 0.45f, 1f);
            }
            part = Body;
            phase = 0f;
        }

        public Mesh Finish(string name)
        {
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, parts);
            mesh.SetUVs(1, hinges);
            int[] triangles = new int[points.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5f);
            return mesh;
        }
    }

    public static Mesh Ladybug()
    {
        Builder b = new Builder();
        b.Ball(new Vector3(0f, 0.17f, -0.05f), new Vector3(0.33f, 0.13f, 0.42f), Black);
        b.Ball(new Vector3(0f, 0.18f, 0.39f), new Vector3(0.21f, 0.16f, 0.13f), Black);
        foreach (float s in new[] { 1f, -1f })
        {
            b.Dot(new Vector3(s * 0.13f, 0.27f, 0.46f), new Vector3(s * 0.5f, 0.8f, 0.7f), 0.055f, White);
            b.Stick(new Vector3(s * 0.07f, 0.24f, 0.48f), new Vector3(s * 0.15f, 0.31f, 0.64f), 0.014f, Black);
        }
        Shell(b, new Vector3(0f, 0.17f, -0.05f), new Vector3(0.38f, 0.36f, 0.46f), Red, new[] { new Vector2(50f, 35f), new Vector2(100f, 45f), new Vector2(140f, 22f), new Vector2(88f, 10f) });
        FlightWings(b, 0.3f, 0.2f, 1f);
        b.Legs(0.24f, 0.14f, new[] { 0.22f, -0.04f, -0.28f }, 0.42f, 0.17f, 0.52f, new[] { 0.32f, -0.05f, -0.42f }, 0.026f, Black);
        return b.Finish("Ladybug");
    }

    public static Mesh Beetle()
    {
        Builder b = new Builder();
        b.Ball(new Vector3(0f, 0.15f, -0.1f), new Vector3(0.22f, 0.1f, 0.4f), Black);
        b.Ball(new Vector3(0f, 0.17f, 0.25f), new Vector3(0.21f, 0.12f, 0.13f), Green);
        b.Ball(new Vector3(0f, 0.15f, 0.41f), new Vector3(0.13f, 0.09f, 0.11f), Black);
        foreach (float s in new[] { 1f, -1f })
        {
            b.Stick(new Vector3(s * 0.05f, 0.14f, 0.48f), new Vector3(s * 0.09f, 0.13f, 0.6f), 0.022f, Black);
            b.Stick(new Vector3(s * 0.08f, 0.19f, 0.46f), new Vector3(s * 0.24f, 0.27f, 0.62f), 0.012f, Black);
        }
        Shell(b, new Vector3(0f, 0.15f, -0.13f), new Vector3(0.26f, 0.22f, 0.4f), Green, new Vector2[0]);
        b.Legs(0.17f, 0.13f, new[] { 0.24f, 0.02f, -0.2f }, 0.34f, 0.22f, 0.44f, new[] { 0.4f, 0f, -0.42f }, 0.024f, Black);
        return b.Finish("Beetle");
    }

    public static Mesh Ant()
    {
        Builder b = new Builder();
        b.Ball(new Vector3(0f, 0.2f, -0.29f), new Vector3(0.14f, 0.13f, 0.2f), DarkRust, 6, 4);
        b.Ball(new Vector3(0f, 0.18f, 0.02f), new Vector3(0.075f, 0.08f, 0.15f), Rust, 5, 4);
        b.Ball(new Vector3(0f, 0.2f, 0.29f), new Vector3(0.12f, 0.1f, 0.13f), Rust, 6, 4);
        foreach (float s in new[] { 1f, -1f })
        {
            b.Stick(new Vector3(s * 0.05f, 0.25f, 0.38f), new Vector3(s * 0.14f, 0.35f, 0.44f), 0.013f, DarkRust);
            b.Stick(new Vector3(s * 0.14f, 0.35f, 0.44f), new Vector3(s * 0.17f, 0.24f, 0.62f), 0.011f, DarkRust);
        }
        b.Legs(0.05f, 0.16f, new[] { 0.1f, 0.02f, -0.06f }, 0.23f, 0.3f, 0.38f, new[] { 0.34f, 0.02f, -0.34f }, 0.017f, DarkRust);
        return b.Finish("Ant");
    }

    // White wings that get their color from the script. Also used for moths.
    public static Mesh Butterfly()
    {
        Builder b = new Builder();
        Color fur = new Color(0.2f, 0.17f, 0.16f, 0f), edge = new Color(0.27f, 0.23f, 0.22f, 0f), light = new Color(0.98f, 0.96f, 0.92f, 0f), dim = new Color(0.8f, 0.77f, 0.72f, 0f);
        b.Ball(new Vector3(0f, 0.16f, -0.12f), new Vector3(0.06f, 0.06f, 0.38f), fur, 5, 4);
        b.Ball(new Vector3(0f, 0.18f, 0.33f), new Vector3(0.08f, 0.08f, 0.1f), fur, 5, 4);
        foreach (float s in new[] { 1f, -1f })
        {
            b.Stick(new Vector3(s * 0.03f, 0.24f, 0.4f), new Vector3(s * 0.2f, 0.36f, 0.68f), 0.013f, fur);
            b.part = Wing;
            b.side = s;
            b.hinge = new Vector3(s * 0.04f, 0.19f, 0f);
            Vector3 P(float x, float z) => new Vector3(s * x, 0.19f, z);
            Vector3 a = P(0.04f, 0.2f), c = P(0.04f, -0.05f), d = P(0.04f, -0.25f);
            Vector3 tip = P(1.3f, 0.75f), outer = P(1.2f, 0.12f), front = P(0.7f, 0.62f), back = P(0.95f, -0.62f), low = P(0.4f, -0.85f);
            Vector3 innerTip = P(1.02f, 0.55f), innerOuter = P(0.98f, 0.14f), innerBack = P(0.8f, -0.5f), innerLow = P(0.38f, -0.68f);
            // Fore wing with a dark edge, then the hind wing.
            b.Triangle(a, front, innerTip, light, Vector3.up);
            b.Triangle(a, innerTip, innerOuter, light, Vector3.up);
            b.Triangle(a, innerOuter, c, light, Vector3.up);
            b.Triangle(front, tip, innerTip, edge, Vector3.up);
            b.Triangle(tip, outer, innerOuter, edge, Vector3.up);
            b.Triangle(tip, innerOuter, innerTip, edge, Vector3.up);
            b.Triangle(c, innerOuter, innerBack, dim, Vector3.up);
            b.Triangle(c, innerBack, innerLow, dim, Vector3.up);
            b.Triangle(c, innerLow, d, dim, Vector3.up);
            b.Triangle(innerOuter, back, innerBack, edge, Vector3.up);
            b.Triangle(innerBack, back, low, edge, Vector3.up);
            b.Triangle(innerBack, low, innerLow, edge, Vector3.up);
            b.part = Body;
        }
        return b.Finish("Butterfly");
    }

    public static Mesh Gnat()
    {
        Builder b = new Builder();
        b.Ball(new Vector3(0f, 0f, 0f), new Vector3(0.16f, 0.16f, 0.45f), new Color(0.13f, 0.12f, 0.12f, 0f), 4, 3);
        foreach (float s in new[] { 1f, -1f })
        {
            b.part = Wing;
            b.side = s;
            b.hinge = new Vector3(s * 0.05f, 0.1f, 0.1f);
            b.Triangle(b.hinge, new Vector3(s * 0.8f, 0.1f, 0.1f), new Vector3(s * 0.55f, 0.1f, -0.4f), PaleWing, Vector3.up);
            b.part = Body;
        }
        return b.Finish("Gnat");
    }

    // The dark hole in the bark where the ants go in, with a rough rim.
    public static Mesh Knot()
    {
        Builder b = new Builder();
        Color hole = new Color(0.05f, 0.04f, 0.04f, 0f), rim = new Color(0.3f, 0.21f, 0.17f, 0f), rimLight = new Color(0.4f, 0.29f, 0.22f, 0f);
        Vector3 At(int i, float radius, float y)
        {
            float a = i % 8 * Mathf.PI / 4f, rough = 1f + 0.13f * Mathf.Sin(i % 8 * 2.4f);
            return new Vector3(Mathf.Sin(a) * radius * 0.72f * rough, y, Mathf.Cos(a) * radius * rough);
        }
        for (int i = 0; i < 8; i++)
        {
            b.Triangle(new Vector3(0f, 0.08f, 0f), At(i, 0.3f, 0.08f), At(i + 1, 0.3f, 0.08f), hole, Vector3.up);
            Color color = i % 2 == 0 ? rim : rimLight;
            Vector3 a = At(i, 0.3f, 0.08f), c = At(i + 1, 0.3f, 0.08f), d = At(i, 0.38f, 0.17f), e = At(i + 1, 0.38f, 0.17f), f = At(i, 0.5f, -0.06f), g = At(i + 1, 0.5f, -0.06f);
            b.Triangle(a, d, e, color, Vector3.up);
            b.Triangle(a, e, c, color, Vector3.up);
            b.Triangle(d, f, g, color, Vector3.up);
            b.Triangle(d, g, e, color, Vector3.up);
        }
        return b.Finish("Knot");
    }

    // Two halves that open to the sides. Spots are given as angles: around from the front, and up.
    private static void Shell(Builder b, Vector3 center, Vector3 radius, Color color, Vector2[] spots)
    {
        b.part = Cover;
        foreach (float s in new[] { 1f, -1f })
        {
            b.side = s;
            b.hinge = center + new Vector3(s * radius.x * 0.25f, radius.y * 0.6f, radius.z * 0.85f);
            b.Ball(center + Vector3.right * (s * 0.008f), radius, color, 5, 4, 0f, s * 180f, 0f);
            foreach (Vector2 spot in spots)
            {
                float turn = spot.x * Mathf.Deg2Rad, up = spot.y * Mathf.Deg2Rad;
                Vector3 way = new Vector3(s * Mathf.Sin(turn) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(turn) * Mathf.Cos(up));
                Vector3 outward = new Vector3(way.x / radius.x, way.y / radius.y, way.z / radius.z).normalized;
                b.Dot(center + Vector3.Scale(way, radius) + outward * 0.006f, outward, 0.085f, Black, 6);
            }
        }
        b.part = Body;
    }

    private static void FlightWings(Builder b, float y, float z, float length)
    {
        b.part = Wing;
        foreach (float s in new[] { 1f, -1f })
        {
            b.side = s;
            b.hinge = new Vector3(s * 0.06f, y, z);
            Vector3 P(float x, float back) => new Vector3(s * x * length, y, z + back * length);
            b.Triangle(b.hinge, P(0.95f, 0.05f), P(1.05f, -0.25f), PaleWing, Vector3.up);
            b.Triangle(b.hinge, P(1.05f, -0.25f), P(0.5f, -0.45f), PaleWing, Vector3.up);
        }
        b.part = Body;
    }
}
