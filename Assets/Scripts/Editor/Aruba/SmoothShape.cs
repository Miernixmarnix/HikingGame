using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Puts together a model with rounded edges, for things that people made, like the jeep and its wheels. Where two faces
// meet at a gentle angle the light flows over the edge; the large faces stay flat. Every triangle belongs to a material,
// and has a column of the picture with the colors: see ArubaJeep.
internal class SmoothShape
{
    private const float Sharp = 0.62f; // cosine of the angle from which an edge is an edge

    private readonly List<Vector3> corners = new List<Vector3>();
    private readonly List<(int material, int color)> faces = new List<(int, int)>();
    internal Matrix4x4 place = Matrix4x4.identity;
    internal int material, color;

    internal int Triangles => faces.Count;

    internal void Use(int material, int color) { this.material = material; this.color = color; }

    internal void Facing(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b);
        if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-14f) return;
        corners.Add(place.MultiplyPoint3x4(a)); corners.Add(place.MultiplyPoint3x4(b)); corners.Add(place.MultiplyPoint3x4(c));
        faces.Add((material, color));
    }

    internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
    {
        Facing(a, b, c, inside);
        Facing(a, c, d, inside);
    }

    // A box without sharp edges. 'top' makes it narrower or shorter above.
    internal void Box(Vector3 middle, Vector3 size, float round, Quaternion? turn = null, Vector2? top = null)
    {
        Quaternion q = turn ?? Quaternion.identity;
        Vector2 above = top ?? Vector2.one;
        Vector3 half = size * 0.5f;
        round = Mathf.Min(round, half.x * 0.9f, half.y * 0.9f, half.z * 0.9f);
        // Three points at every corner, one on each of its faces.
        Vector3 P(int x, int y, int z, int axis)
        {
            Vector3 p = new Vector3(x * (half.x - (axis == 0 ? 0f : round)), y * (half.y - (axis == 1 ? 0f : round)), z * (half.z - (axis == 2 ? 0f : round)));
            float up = p.y / size.y + 0.5f;
            return middle + q * Vector3.Scale(p, new Vector3(Mathf.Lerp(1f, above.x, up), 1f, Mathf.Lerp(1f, above.y, up)));
        }
        int[] both = { -1, 1 };
        foreach (int s in both)
        {
            Quad(P(s, -1, -1, 0), P(s, 1, -1, 0), P(s, 1, 1, 0), P(s, -1, 1, 0), middle);
            Quad(P(-1, s, -1, 1), P(1, s, -1, 1), P(1, s, 1, 1), P(-1, s, 1, 1), middle);
            Quad(P(-1, -1, s, 2), P(1, -1, s, 2), P(1, 1, s, 2), P(-1, 1, s, 2), middle);
            foreach (int t in both)
            {
                Quad(P(s, t, -1, 0), P(s, t, 1, 0), P(s, t, 1, 1), P(s, t, -1, 1), middle);
                Quad(P(s, -1, t, 0), P(s, 1, t, 0), P(s, 1, t, 2), P(s, -1, t, 2), middle);
                Quad(P(-1, s, t, 1), P(1, s, t, 1), P(1, s, t, 2), P(-1, s, t, 2), middle);
                foreach (int u in both) Facing(P(s, t, u, 0), P(s, t, u, 1), P(s, t, u, 2), middle);
            }
        }
    }

    // A shape seen from the side (x = forward, y = up), as wide as from one x to the other, with rounded edges. 'lean'
    // moves a side inwards per meter above 'leanFrom', like the windows of a car.
    internal void Slab(Vector2[] outline, float left, float right, float round, float lean = 0f, float leanFrom = 0f)
    {
        if (Area(outline) < 0f) outline = outline.Reverse().ToArray();
        int n = outline.Length;
        Vector2[] inner = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 a = (outline[i] - outline[(i + n - 1) % n]).normalized, b = (outline[(i + 1) % n] - outline[i]).normalized;
            Vector2 na = new Vector2(-a.y, a.x), nb = new Vector2(-b.y, b.x), middle = (na + nb).normalized;
            inner[i] = outline[i] + middle * (round / Mathf.Max(0.5f, Vector2.Dot(middle, na)));
        }
        float center = (left + right) * 0.5f;
        Vector3 P(Vector2 p, float x)
        {
            float shift = lean * Mathf.Max(0f, p.y - leanFrom);
            return new Vector3(Mathf.MoveTowards(x, 0f, shift), p.y, p.x);
        }
        List<(int, int, int)> cap = Ears(inner);
        foreach (float side in new[] { left, right })
        {
            float edge = side + Mathf.Sign(center - side) * round;
            foreach ((int a, int b, int c) in cap)
            {
                Vector3 middle = P((inner[a] + inner[b] + inner[c]) / 3f, side);
                Facing(P(inner[a], side), P(inner[b], side), P(inner[c], side), middle + Vector3.right * Mathf.Sign(center - side));
            }
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                Vector2 d = (outline[k] - outline[i]).normalized, inwards = new Vector2(-d.y, d.x) * 0.5f;
                Vector2 m = (outline[i] + outline[k]) * 0.5f + inwards;
                Quad(P(outline[i], edge), P(outline[k], edge), P(inner[k], side), P(inner[i], side), new Vector3(edge + Mathf.Sign(center - side) * 0.5f, m.y, m.x));
            }
        }
        float from = left + Mathf.Sign(center - left) * round, to = right + Mathf.Sign(center - right) * round;
        for (int i = 0; i < n; i++)
        {
            int k = (i + 1) % n;
            Vector2 d = (outline[k] - outline[i]).normalized, m = (outline[i] + outline[k]) * 0.5f + new Vector2(-d.y, d.x) * 0.5f;
            Quad(P(outline[i], from), P(outline[k], from), P(outline[k], to), P(outline[i], to), new Vector3(center, m.y, m.x));
        }
    }

    private static float Area(Vector2[] line)
    {
        float sum = 0f;
        for (int i = 0, j = line.Length - 1; i < line.Length; j = i++) sum += line[j].x * line[i].y - line[i].x * line[j].y;
        return sum;
    }

    // Cuts a shape into triangles, one corner at a time.
    private static List<(int, int, int)> Ears(Vector2[] line)
    {
        List<int> left = Enumerable.Range(0, line.Length).ToList();
        List<(int, int, int)> found = new List<(int, int, int)>();
        float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        while (left.Count > 3)
        {
            int best = -1;
            float roundest = -1f;
            for (int i = 0; i < left.Count; i++)
            {
                int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                float area = Cross(line[a], line[b], line[c]);
                if (area <= 1e-9f) continue;
                if (left.Any(k => k != a && k != b && k != c && Cross(line[a], line[b], line[k]) > 0f && Cross(line[b], line[c], line[k]) > 0f && Cross(line[c], line[a], line[k]) > 0f)) continue;
                float good = area / Mathf.Max((line[a] - line[b]).sqrMagnitude, (line[b] - line[c]).sqrMagnitude, (line[c] - line[a]).sqrMagnitude);
                if (good > roundest) { roundest = good; best = i; }
            }
            if (best < 0) break;
            found.Add((left[(best + left.Count - 1) % left.Count], left[best], left[(best + 1) % left.Count]));
            left.RemoveAt(best);
        }
        if (left.Count == 3) found.Add((left[0], left[1], left[2]));
        return found;
    }

    // Turned on a lathe around the x axis: pairs of (x, radius).
    internal void Turned(Vector3 middle, Vector2[] profile, int sides)
    {
        Vector3 P(Vector2 p, int s)
        {
            float angle = s * Mathf.PI * 2f / sides;
            return middle + new Vector3(p.x, Mathf.Cos(angle) * p.y, Mathf.Sin(angle) * p.y);
        }
        for (int i = 1; i < profile.Length; i++)
        {
            // Outward is left of the way that the profile goes.
            Vector2 d = (profile[i] - profile[i - 1]).normalized, m = (profile[i] + profile[i - 1]) * 0.5f - new Vector2(-d.y, d.x) * 0.02f;
            for (int s = 0; s < sides; s++)
            {
                float angle = (s + 0.5f) * Mathf.PI * 2f / sides;
                Quad(P(profile[i - 1], s), P(profile[i - 1], s + 1), P(profile[i], s + 1), P(profile[i], s), middle + new Vector3(m.x, Mathf.Cos(angle) * m.y, Mathf.Sin(angle) * m.y));
            }
        }
    }

    internal void Rod(IList<Vector3> line, float radius, int sides, bool closed = false)
    {
        Vector3[] Ring(int i)
        {
            Vector3 before = line[closed ? (i + line.Count - 1) % line.Count : Mathf.Max(i - 1, 0)], after = line[closed ? (i + 1) % line.Count : Mathf.Min(i + 1, line.Count - 1)];
            Vector3 along = (after - before).normalized, right = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, up = Vector3.Cross(right, along);
            return Enumerable.Range(0, sides).Select(s => line[i] + (right * Mathf.Cos(s * Mathf.PI * 2f / sides) + up * Mathf.Sin(s * Mathf.PI * 2f / sides)) * radius).ToArray();
        }
        for (int i = closed ? 0 : 1; i < line.Count; i++)
        {
            int j = (i + line.Count - 1) % line.Count;
            Vector3[] a = Ring(j), b = Ring(i);
            for (int s = 0; s < sides; s++) Quad(a[s], a[(s + 1) % sides], b[(s + 1) % sides], b[s], (line[i] + line[j]) * 0.5f);
        }
        if (closed) return;
        Vector3[] first = Ring(0), last = Ring(line.Count - 1);
        for (int s = 1; s < sides - 1; s++)
        {
            Facing(first[0], first[s], first[s + 1], line[1]);
            Facing(last[0], last[s], last[s + 1], line[line.Count - 2]);
        }
    }

    // Vector3.normalized gives up on very small faces and says zero. A corner without a direction has no light that can be
    // calculated: it becomes a broken pixel, and the bloom makes a flashing white ball of it.
    private static Vector3 Unit(Vector3 way) => way / Mathf.Max(way.magnitude, 1e-12f);

    // 'uv' gives the place in the picture for a color at a point.
    internal Mesh ToMesh(string name, int materials, Func<int, Vector3, Vector2> uv)
    {
        Vector3[] normals = new Vector3[faces.Count];
        Dictionary<Vector3Int, List<int>> around = new Dictionary<Vector3Int, List<int>>();
        Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 5000f);
        for (int f = 0; f < faces.Count; f++)
        {
            normals[f] = Vector3.Cross(corners[f * 3 + 1] - corners[f * 3], corners[f * 3 + 2] - corners[f * 3]); // as long as the face is large
            for (int k = 0; k < 3; k++)
            {
                Vector3Int key = Key(corners[f * 3 + k]);
                if (!around.TryGetValue(key, out List<int> list)) around[key] = list = new List<int>();
                list.Add(f);
            }
        }
        Dictionary<(Vector3Int, Vector3Int, int), int> places = new Dictionary<(Vector3Int, Vector3Int, int), int>();
        List<Vector3> points = new List<Vector3>(), directions = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int>[] order = Enumerable.Range(0, materials).Select(_ => new List<int>()).ToArray();
        for (int f = 0; f < faces.Count; f++)
        {
            Vector3 own = Unit(normals[f]);
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = corners[f * 3 + k], sum = Vector3.zero;
                foreach (int other in around[Key(p)]) if (Vector3.Dot(Unit(normals[other]), own) > Sharp) sum += normals[other];
                Vector3 direction = Unit(sum);
                var key = (Key(p), Vector3Int.RoundToInt(direction * 200f), faces[f].color * 8 + faces[f].material);
                if (!places.TryGetValue(key, out int place))
                {
                    places[key] = place = points.Count;
                    points.Add(p);
                    directions.Add(direction);
                    uvs.Add(uv(faces[f].color, p));
                }
                order[faces[f].material].Add(place);
            }
        }
        Mesh mesh = new Mesh { name = name, subMeshCount = materials };
        mesh.SetVertices(points);
        mesh.SetNormals(directions);
        mesh.SetUVs(0, uvs);
        for (int m = 0; m < materials; m++) mesh.SetTriangles(order[m], m);
        mesh.RecalculateBounds();
        return mesh;
    }
}
