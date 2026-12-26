using System.Collections.Generic;
using UnityEngine;

// On every tree, stump and log: the knife leaves a mark in it and makes it shake. Nothing ever breaks.
// Trailhead > Setup Lighter And Knife puts it on the prefabs.
public class Choppable : MonoBehaviour
{
    public bool isTree;

    [Tooltip("The leaves or needles that a hit shakes loose. Fully see-through = none.")]
    public Color leafColor = Color.clear;
    public bool needles;

    [Tooltip("Meters above the foot where the leaves begin, and how far they reach to the side.")]
    public float crownHeight = 3f, crownRadius = 1.5f;

    [Tooltip("Bark farther than this from the middle of the tree belongs to a branch and moves in the wind.")]
    public float barkRadius = 0.65f;

    [Tooltip("For plants that are drawn many at once (see ScatteredPlants): only the wood of this one. Empty = found in the model on this object.")]
    public Mesh woodModel;

    [Tooltip("A low tree bends as much as one that is this many times as high.")]
    public float stretch = 1f;

    private const float BarkHeight = 5f; // above this the wind moves the trunk too

    // The corners of the wood of each model, three per triangle.
    private static readonly Dictionary<Mesh, Vector3[]> woods = new Dictionary<Mesh, Vector3[]>();

    private Vector3[] Wood
    {
        get
        {
            Mesh mesh = woodModel != null ? woodModel : GetComponentInChildren<MeshFilter>().sharedMesh;
            if (woods.TryGetValue(mesh, out Vector3[] corners) && corners != null) return corners;
            return woods[mesh] = FindWood(mesh);
        }
    }

    // In a tree the bark is told apart from the leaves by its color in the palette texture.
    private Vector3[] FindWood(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.triangles;
        List<Vector3> corners = new List<Vector3>();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
            if (isTree && woodModel == null)
            {
                (int, int) swatch = ((int)(uv[triangles[i]].x * 4f), (int)(uv[triangles[i]].y * 4f));
                Vector3 middle = (a + b + c) / 3f;
                if (swatch != (3, 2) && swatch != (2, 1) && swatch != (3, 1)) continue;
                if (Mathf.Min(a.y, b.y, c.y) > BarkHeight || middle.x * middle.x + middle.z * middle.z > barkRadius * barkRadius) continue;
            }
            corners.Add(a);
            corners.Add(b);
            corners.Add(c);
        }
        return corners.ToArray();
    }

    // Colliders are simpler than what you see, so this finds the real surface behind (or before) a hit.
    public bool FindSurface(Ray ray, RaycastHit hit, out Vector3 point, out Vector3 normal)
    {
        Vector3 from = transform.InverseTransformPoint(ray.origin), way = transform.InverseTransformDirection(ray.direction);
        if (!CastLocal(from, way, out point, out normal))
        {
            // It hit the collider beside the trunk: aim at the middle instead.
            Vector3 at = transform.InverseTransformPoint(hit.point);
            Vector3 inward = isTree ? new Vector3(-at.x, 0f, -at.z) : -transform.InverseTransformDirection(hit.normal);
            if (!CastLocal(at - inward.normalized * 0.3f, inward.normalized, out point, out normal) && !CastAtNearest(at, out point, out normal)) return false;
        }
        point = transform.TransformPoint(point);
        normal = transform.TransformDirection(normal);
        return true;
    }

    // Where several crooked trunks grow from one foot, there may be nothing in the middle.
    private bool CastAtNearest(Vector3 at, out Vector3 point, out Vector3 normal)
    {
        point = normal = Vector3.zero;
        if (woodModel == null) return false;
        Vector3[] wood = Wood;
        Vector3 to = Vector3.zero;
        float nearest = 0.8f * 0.8f;
        for (int i = 0; i < wood.Length; i += 3)
        {
            Vector3 way = (wood[i] + wood[i + 1] + wood[i + 2]) / 3f - at;
            if (way.sqrMagnitude >= nearest || Vector3.Dot(way, Vector3.Cross(wood[i + 1] - wood[i], wood[i + 2] - wood[i])) >= 0f) continue;
            nearest = way.sqrMagnitude;
            to = way;
        }
        return to != Vector3.zero && CastLocal(at, to.normalized, out point, out normal);
    }

    // From outside onto the wood, everything in the space of the model.
    public bool CastLocal(Vector3 from, Vector3 direction, out Vector3 point, out Vector3 normal)
    {
        Vector3[] wood = Wood;
        float nearest = float.MaxValue;
        point = normal = Vector3.zero;
        for (int i = 0; i < wood.Length; i += 3)
        {
            Vector3 a = wood[i], ab = wood[i + 1] - a, ac = wood[i + 2] - a, face = Vector3.Cross(ab, ac);
            float facing = -Vector3.Dot(direction, face);
            if (facing < 1e-9f) continue;
            Vector3 ao = from - a;
            float t = Vector3.Dot(ao, face) / facing;
            if (t < 0f || t >= nearest) continue;
            Vector3 side = Vector3.Cross(ao, direction);
            float u = Vector3.Dot(ac, side) / facing, v = -Vector3.Dot(ab, side) / facing;
            if (u < 0f || v < 0f || u + v > 1f) continue;
            nearest = t;
            normal = face.normalized;
        }
        if (nearest == float.MaxValue) return false;
        point = from + direction * nearest;
        return true;
    }
}
