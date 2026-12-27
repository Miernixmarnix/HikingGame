using System.Collections.Generic;
using UnityEngine;

// The visible parts of an item (or of the bag itself), in a form that BackpackView can draw and that the hand can
// feel. An item is made exactly 1 long, with its middle at the origin.
public class BagModel
{
    public readonly struct Part
    {
        public readonly Mesh Mesh;
        public readonly Matrix4x4 Matrix;
        public readonly MaterialPropertyBlock Look;

        public Part(Mesh mesh, Matrix4x4 matrix, MaterialPropertyBlock look) => (Mesh, Matrix, Look) = (mesh, matrix, look);
    }

    public readonly List<Part> Parts = new List<Part>();
    public Bounds Bounds { get; private set; }
    private Vector3[] corners;      // three for every triangle

    private static readonly int Picture = Shader.PropertyToID("_MainTex"), Tint = Shader.PropertyToID("_Tint");
    private static readonly Dictionary<ThrowableItem, BagModel> known = new Dictionary<ThrowableItem, BagModel>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget() => known.Clear();

    // Of a prefab, see BagLayout.PrefabOf.
    public static BagModel Of(ThrowableItem prefab)
    {
        if (known.TryGetValue(prefab, out BagModel model)) return model;
        return known[prefab] = new BagModel(prefab.transform, true);
    }

    public BagModel(Transform root, bool makeOneLong)
    {
        List<(MeshFilter filter, Matrix4x4 matrix)> found = new List<(MeshFilter, Matrix4x4)>();
        Find(root, Matrix4x4.identity, found);

        List<Vector3> points = new List<Vector3>();
        foreach ((MeshFilter filter, Matrix4x4 matrix) in found)
        {
            Vector3[] vertices = filter.sharedMesh.vertices;
            foreach (int i in filter.sharedMesh.triangles) points.Add(matrix.MultiplyPoint3x4(vertices[i]));
        }
        corners = points.ToArray();
        Measure();

        Matrix4x4 fit = Matrix4x4.identity;
        if (makeOneLong)
        {
            float longest = Mathf.Max(Bounds.size.x, Bounds.size.y, Bounds.size.z);
            fit = Matrix4x4.Scale(Vector3.one / longest) * Matrix4x4.Translate(-Bounds.center);
            for (int i = 0; i < corners.Length; i++) corners[i] = fit.MultiplyPoint3x4(corners[i]);
            Measure();
        }

        foreach ((MeshFilter filter, Matrix4x4 matrix) in found)
        {
            Material material = filter.GetComponent<Renderer>().sharedMaterial;
            MaterialPropertyBlock look = new MaterialPropertyBlock();
            look.SetTexture(Picture, material.HasTexture("_BaseMap") && material.GetTexture("_BaseMap") != null ? material.GetTexture("_BaseMap") : Texture2D.whiteTexture);
            // The bag is made darker in the world, where the sun is strong.
            look.SetColor(Tint, makeOneLong && material.HasColor("_BaseColor") ? material.GetColor("_BaseColor") : Color.white);
            Parts.Add(new Part(filter.sharedMesh, fit * matrix, look));
        }
    }

    // What is switched off, like the flame of the lighter, doesn't count. The item itself may be: it is put away.
    private static void Find(Transform at, Matrix4x4 matrix, List<(MeshFilter, Matrix4x4)> found)
    {
        if (at.TryGetComponent(out MeshFilter filter) && at.TryGetComponent(out MeshRenderer _)) found.Add((filter, matrix));
        foreach (Transform child in at)
        {
            if (child.gameObject.activeSelf) Find(child, matrix * Matrix4x4.TRS(child.localPosition, child.localRotation, child.localScale), found);
        }
    }

    private void Measure()
    {
        Bounds bounds = new Bounds(corners.Length > 0 ? corners[0] : Vector3.zero, Vector3.zero);
        foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
        Bounds = bounds;
    }

    // How far along the ray it is hit from the front, or infinity.
    public float Hit(Ray ray, Matrix4x4 place)
    {
        Matrix4x4 back = place.inverse;
        Vector3 start = back.MultiplyPoint3x4(ray.origin), way = back.MultiplyVector(ray.direction); // not normalized, so distances stay
        if (!Bounds.IntersectRay(new Ray(start, way))) return float.PositiveInfinity;

        float nearest = float.PositiveInfinity;
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector3 a = corners[i], ab = corners[i + 1] - a, ac = corners[i + 2] - a;
            Vector3 p = Vector3.Cross(way, ac);
            float d = Vector3.Dot(ab, p);
            if (d < 1e-12f) continue;
            Vector3 s = start - a;
            float u = Vector3.Dot(s, p);
            if (u < 0f || u > d) continue;
            Vector3 q = Vector3.Cross(s, ab);
            float v = Vector3.Dot(way, q);
            if (v < 0f || u + v > d) continue;
            float t = Vector3.Dot(ac, q) / d;
            if (t > 0f && t < nearest) nearest = t;
        }
        return nearest;
    }
}
