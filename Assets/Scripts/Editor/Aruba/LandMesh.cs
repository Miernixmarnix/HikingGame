using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paint = ArubaLayout.Paint;

// The ground as one net of triangles, for the shader Aruba Ground. Between the plants every triangle is flat and has one
// color. Where 'path' is above a half it is soft sand with stones.
internal class LandMesh
{
    internal struct Corner
    {
        public Vector3 at;
        public Paint paint;
        public Color sand;
        public float path, loose;
    }

    internal struct Triangle
    {
        public int a, b, c, part;
        public float away;
        public Paint paint;
    }

    internal readonly Corner[] corners;
    internal List<Triangle> triangles = new List<Triangle>();
    private Vector3[] normals;

    internal LandMesh(Corner[] corners) => this.corners = corners;

    // Turned so that it can be seen from above.
    internal void Add(int a, int b, int c, int part, float away, Paint? paint = null)
    {
        Paint color = paint ?? corners[a].paint;
        Vector3 up = Vector3.Cross(corners[b].at - corners[a].at, corners[c].at - corners[a].at);
        triangles.Add(up.y >= 0f ? new Triangle { a = a, b = b, c = c, part = part, away = away, paint = color } : new Triangle { a = a, b = c, c = b, part = part, away = away, paint = color });
    }

    internal Vector3 Middle(Triangle t) => (corners[t.a].at + corners[t.b].at + corners[t.c].at) / 3f;

    // From all triangles, so there is no seam between two parts.
    internal void MakeNormals()
    {
        normals = new Vector3[corners.Length];
        foreach (Triangle t in triangles)
        {
            Vector3 up = Vector3.Cross(corners[t.b].at - corners[t.a].at, corners[t.c].at - corners[t.a].at);
            normals[t.a] += up; normals[t.b] += up; normals[t.c] += up;
        }
        for (int i = 0; i < normals.Length; i++) normals[i] = normals[i].normalized;
    }

    internal Mesh Make(int part, string name)
    {
        // The shader takes the flat color from the first corner of a triangle, so only that one has to fit.
        Dictionary<(int, int), int> places = new Dictionary<(int, int), int>();
        Dictionary<int, int> any = new Dictionary<int, int>();
        List<(int corner, Paint paint)> used = new List<(int, Paint)>();
        List<int> order = new List<int>();
        foreach (Triangle t in triangles.Where(t => t.part == part))
        {
            if (!places.TryGetValue((t.a, (int)t.paint), out int first))
            {
                places[(t.a, (int)t.paint)] = any[t.a] = first = used.Count;
                used.Add((t.a, t.paint));
            }
            order.Add(first);
            foreach (int corner in new[] { t.b, t.c })
            {
                if (!any.TryGetValue(corner, out int place))
                {
                    any[corner] = places[(corner, (int)t.paint)] = place = used.Count;
                    used.Add((corner, t.paint));
                }
                order.Add(place);
            }
        }
        Mesh mesh = new Mesh { name = name, indexFormat = used.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(used.Select(u => corners[u.corner].at).ToArray());
        mesh.SetNormals(used.Select(u => normals[u.corner]).ToArray());
        mesh.SetUVs(0, used.Select(u => LowPoly.Color(u.paint)).ToArray());
        mesh.SetUVs(1, used.Select(u => new Vector2(corners[u.corner].path, 0f)).ToArray());
        mesh.SetColors(used.Select(u => { Color color = corners[u.corner].sand.linear; color.a = corners[u.corner].loose; return color; }).ToArray());
        mesh.SetTriangles(order, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
