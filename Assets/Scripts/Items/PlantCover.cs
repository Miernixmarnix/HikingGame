using System.Collections.Generic;
using UnityEngine;

// Tells whether something on the ground can be seen between the plants of Aruba, or lies hidden under a bush. The player
// walks through those bushes, so physics doesn't know them: this looks at the leaves themselves.
// Used by LostItems.
public class PlantCover
{
    private const float Reach = 1.7f;       // meters from the item in which leaves can hide it: about eye height
    private const float Square = 2f;        // meters, to find the plants nearby quickly

    private readonly PlantField field;
    private readonly Dictionary<Vector2Int, List<PlantField.Plant>> plants = new Dictionary<Vector2Int, List<PlantField.Plant>>();
    private readonly Vector3[][] corners;
    private readonly int[][] order;
    private readonly float[] wide;          // of every kind, from its foot
    private readonly Bounds[] around;
    private static readonly List<Vector3> ways = MakeWays();

    // Null when there are no such plants in this scene.
    public static PlantCover InScene()
    {
        ScatteredPlants shown = Object.FindAnyObjectByType<ScatteredPlants>();
        return shown != null && shown.field != null && shown.field.pieces != null ? new PlantCover(shown.field) : null;
    }

    private PlantCover(PlantField from)
    {
        field = from;
        corners = new Vector3[field.meshes.Length][];
        order = new int[field.meshes.Length][];
        wide = new float[field.meshes.Length];
        around = new Bounds[field.meshes.Length];
        for (int i = 0; i < wide.Length; i++)
        {
            Bounds bounds = around[i] = field.meshes[i].bounds;
            wide[i] = new Vector2(Mathf.Abs(bounds.center.x) + bounds.extents.x, Mathf.Abs(bounds.center.z) + bounds.extents.z).magnitude;
        }
        foreach (PlantField.Piece piece in field.pieces)
        {
            foreach (PlantField.Plant plant in piece.plants)
            {
                Vector2Int square = SquareOf(plant.position);
                if (!plants.TryGetValue(square, out List<PlantField.Plant> here)) plants.Add(square, here = new List<PlantField.Plant>());
                here.Add(plant);
            }
        }
    }

    private static Vector2Int SquareOf(Vector3 at) => new Vector2Int(Mathf.FloorToInt(at.x / Square), Mathf.FloorToInt(at.z / Square));

    // From where a player who stands next to it would look: from above, and from all sides.
    private static List<Vector3> MakeWays()
    {
        List<Vector3> made = new List<Vector3> { Vector3.up };
        foreach ((float tilt, int count) in new[] { (28f, 6), (50f, 8) })
        {
            for (int i = 0; i < count; i++) made.Add(Quaternion.Euler(0f, i * 360f / count, 0f) * (Quaternion.Euler(tilt, 0f, 0f) * Vector3.up));
        }
        return made;
    }

    // Which part of the ways to look at this place is closed off by leaves, from 0 to 1.
    public float Over(Vector3 place)
    {
        place += Vector3.up * 0.06f;
        bool[] closed = new bool[ways.Count];
        int count = 0;
        Vector2Int middle = SquareOf(place);
        for (int x = -4; x <= 4; x++)
        {
            for (int z = -4; z <= 4; z++)
            {
                if (!plants.TryGetValue(middle + new Vector2Int(x, z), out List<PlantField.Plant> here)) continue;
                foreach (PlantField.Plant plant in here)
                {
                    Vector3 way = place - plant.position;
                    way.y = 0f;
                    if (way.magnitude > wide[plant.mesh] * plant.size + Reach * 0.77f) continue;
                    count += Close(plant, place, closed);
                    if (count == closed.Length) return 1f;
                }
            }
        }
        return (float)count / closed.Length;
    }

    private int Close(PlantField.Plant plant, Vector3 place, bool[] closed)
    {
        int kind = plant.mesh, more = 0;
        corners[kind] ??= field.meshes[kind].vertices;
        order[kind] ??= field.meshes[kind].triangles;
        Vector3[] points = corners[kind];
        int[] sides = order[kind];
        // In the space of the plant, so its corners can stay as they are.
        Quaternion back = Quaternion.Inverse(plant.rotation);
        Vector3 from = back * (place - plant.position) / plant.size;
        float reach = Reach / plant.size;
        for (int w = 0; w < ways.Count; w++)
        {
            if (closed[w]) continue;
            Vector3 way = back * ways[w];
            if (!around[kind].IntersectRay(new Ray(from, way), out float begins) || begins > reach) continue;
            for (int i = 0; i < sides.Length; i += 3)
            {
                Vector3 a = points[sides[i]], ab = points[sides[i + 1]] - a, ac = points[sides[i + 2]] - a, p = Vector3.Cross(way, ac);
                float d = Vector3.Dot(ab, p);
                if (d > -1e-9f && d < 1e-9f) continue;
                Vector3 s = from - a;
                float u = Vector3.Dot(s, p) / d;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, ab);
                float v = Vector3.Dot(way, q) / d;
                if (v < 0f || u + v > 1f) continue;
                float far = Vector3.Dot(ac, q) / d;
                if (far < 0.02f || far > reach) continue;
                closed[w] = true;
                more++;
                break;
            }
        }
        return more;
    }
}
