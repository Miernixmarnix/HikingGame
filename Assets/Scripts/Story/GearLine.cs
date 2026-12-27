using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// A painted line on the ground from the bushes to where the backpack lies. The Gear Gate shows it, it grows towards the
// backpack, and it goes away when the backpack is picked up. Color, width and speed are in Resources/Start Of The Hike.
public class GearLine : MonoBehaviour
{
    [Tooltip("The first part, along the path. From its end the line finds a way around everything, to where the backpack is.")]
    public Vector3[] path;
    [Tooltip("The save remembers under this name that the line is there.")]
    public string shownAs = "shown-line-to-gear";

    private const float Step = 0.14f, Lift = 0.03f;                 // meters
    private const float Square = 0.35f, Around = 5f, Room = 0.75f;  // of the search
    private const float BeforeBackpack = 0.4f;
    private static readonly int Drawn = Shader.PropertyToID("_Drawn"), Strength = Shader.PropertyToID("_Strength"), PaintColor = Shader.PropertyToID("_Color"), Whole = Shader.PropertyToID("_Length");

    private Inventory inventory;
    private SaveSystem save;
    private BackpackPickup backpack;
    private MeshRenderer shown;
    private MaterialPropertyBlock block;
    private Mesh mesh;
    private float length, drawn, strength;
    private bool ready;

    private void Awake()
    {
        inventory = FindAnyObjectByType<Inventory>();
        save = FindAnyObjectByType<SaveSystem>();
        backpack = FindAnyObjectByType<BackpackPickup>();
        shown = GetComponent<MeshRenderer>();
        shown.enabled = false;
        block = new MaterialPropertyBlock();
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    public void Show()
    {
        if (shown.enabled || inventory.HasBackpack || backpack == null) return;
        Make();
        save.SetObjectiveDone(shownAs);
    }

    private void Update()
    {
        if (!ready)
        {
            if (!save.IsLoaded) return;
            ready = true;
            // Someone who continues finds it as it was.
            if (save.IsObjectiveDone(shownAs)) Show();
            drawn = length;
        }
        if (!shown.enabled) return;

        HikeStartSettings settings = HikeStartSettings.Current;
        // It starts and arrives softly.
        float speed = settings.lineSpeed * Mathf.Clamp(Mathf.Min(drawn + 0.3f, length - drawn + 0.3f) / 2.5f, 0.12f, 1f);
        if (!inventory.HasBackpack) drawn = Mathf.MoveTowards(drawn, length, speed * Time.deltaTime);
        else strength = Mathf.MoveTowards(strength, 0f, Time.deltaTime / Mathf.Max(settings.lineFade, 0.01f));
        if (strength <= 0f) shown.enabled = false;
        Paint(settings);
    }

    private void Paint(HikeStartSettings settings)
    {
        block.SetFloat(Drawn, drawn);
        block.SetFloat(Whole, length);
        block.SetFloat(Strength, Mathf.SmoothStep(0f, 1f, strength));
        block.SetColor(PaintColor, settings.lineColor);
        shown.SetPropertyBlock(block);
    }

    // ---- The model: a strip that lies on the ground ----

    private void Make()
    {
        Vector3[] line = Smooth(path.Concat(FindWay(path[path.Length - 1], backpack.transform.position)).ToArray());
        float half = HikeStartSettings.Current.lineWidth * 0.5f;
        List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        length = 0f;
        for (int i = 0; i < line.Length; i++)
        {
            if (i > 0) length += Flat(line[i] - line[i - 1]).magnitude;
            Vector3 along = Flat(line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized, across = new Vector3(along.z, 0f, -along.x);
            for (int side = -1; side <= 1; side++)
            {
                RaycastHit ground = Ground(line[i] + across * (side * half));
                points.Add(ground.point + Vector3.up * Lift);
                normals.Add(ground.normal);
                uvs.Add(new Vector2(side, length));
            }
            if (i == 0) continue;
            int a = i * 3 - 3;
            for (int k = a; k < a + 2; k++) triangles.AddRange(new[] { k, k + 3, k + 1, k + 1, k + 3, k + 4 });
        }

        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        mesh = new Mesh { name = "Line To The Gear", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        drawn = 0f;
        strength = 1f;
        shown.enabled = true;
        Paint(HikeStartSettings.Current);
    }

    private static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);

    private static RaycastHit Ground(Vector3 at)
    {
        if (!Physics.Raycast(at + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 12f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
        {
            hit.point = at;
            hit.normal = Vector3.up;
        }
        return hit;
    }

    // The same distance between all points, and round corners.
    private static Vector3[] Smooth(Vector3[] rough)
    {
        List<Vector3> even = new List<Vector3> { rough[0] };
        float left = Step;
        for (int i = 1; i < rough.Length; i++)
        {
            Vector3 from = rough[i - 1];
            for (float to = Flat(rough[i] - from).magnitude; to >= left; to = Flat(rough[i] - from).magnitude)
            {
                from = Vector3.Lerp(from, rough[i], left / to);
                even.Add(from);
                left = Step;
            }
            left -= Flat(rough[i] - from).magnitude;
        }
        Vector3[] line = even.ToArray(), last = new Vector3[line.Length];
        for (int round = 0; round < 30; round++)
        {
            line.CopyTo(last, 0);
            for (int i = 1; i < line.Length - 1; i++) line[i] = (last[i - 1] + last[i] * 2f + last[i + 1]) * 0.25f;
        }
        return line;
    }

    // ---- The way: the shortest one with room to walk, over a grid of squares ----

    private List<Vector3> FindWay(Vector3 from, Vector3 to)
    {
        Vector2 low = new Vector2(Mathf.Min(from.x, to.x) - Around, Mathf.Min(from.z, to.z) - Around);
        int wide = Mathf.CeilToInt((Mathf.Abs(from.x - to.x) + Around * 2f) / Square), high = Mathf.CeilToInt((Mathf.Abs(from.z - to.z) + Around * 2f) / Square);
        Vector3 Middle(int i) => new Vector3(low.x + (i % wide + 0.5f) * Square, Mathf.Lerp(from.y, to.y, 0.5f), low.y + (i / wide + 0.5f) * Square);
        int At(Vector3 p) => Mathf.FloorToInt((p.z - low.y) / Square) * wide + Mathf.FloorToInt((p.x - low.x) / Square);

        float[] cost = Enumerable.Repeat(float.MaxValue, wide * high).ToArray(), extra = new float[wide * high];
        int[] cameFrom = new int[wide * high];
        bool[] done = new bool[wide * high];
        List<int> open = new List<int> { At(from) };
        cost[open[0]] = 0f;
        // Beside the car, so the nearest free square to the backpack.
        int best = open[0];
        while (open.Count > 0)
        {
            int here = open[0];
            foreach (int one in open) if (cost[one] < cost[here]) here = one;
            open.Remove(here);
            done[here] = true;
            if (Flat(Middle(here) - to).sqrMagnitude < Flat(Middle(best) - to).sqrMagnitude) best = here;
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    int column = here % wide + x, row = here / wide + y, there = row * wide + column;
                    if (x == 0 && y == 0 || column < 0 || row < 0 || column >= wide || row >= high || done[there]) continue;
                    if (extra[there] == 0f) extra[there] = Crowded(Middle(there));
                    if (extra[there] < 0f) continue;
                    float total = cost[here] + Mathf.Sqrt(x * x + y * y) * extra[there];
                    if (total >= cost[there]) continue;
                    if (cost[there] == float.MaxValue) open.Add(there);
                    cost[there] = total;
                    cameFrom[there] = here;
                }
            }
        }

        List<Vector3> way = new List<Vector3>();
        for (int i = best; cost[i] > 0f; i = cameFrom[i]) way.Add(Middle(i));
        way.Reverse();
        // Straight where nothing is in between, instead of along the squares.
        List<Vector3> straight = new List<Vector3>();
        Vector3 corner = from;
        for (int i = 1; i < way.Count; i++)
        {
            if (IsFree(corner, way[i])) continue;
            straight.Add(corner = way[i - 1]);
        }
        Vector3 end = way.Count > 0 ? way[way.Count - 1] : from, last = Flat(to - end);
        straight.Add(end);
        if (last.magnitude > BeforeBackpack) straight.Add(end + last.normalized * (last.magnitude - BeforeBackpack));
        return straight;
    }

    // -1 = something stands there. More than 1 = there is little room.
    private float Crowded(Vector3 at)
    {
        Vector3 foot = Ground(at).point;
        if (Blocked(foot, 0.4f)) return -1f;
        return Blocked(foot, Room) ? 3f : 1f;
    }

    private bool IsFree(Vector3 a, Vector3 b)
    {
        int parts = Mathf.CeilToInt(Flat(b - a).magnitude / 0.25f);
        for (int i = 0; i <= parts; i++) if (Blocked(Ground(Vector3.Lerp(a, b, i / (float)parts)).point, 0.6f)) return false;
        return true;
    }

    private static readonly Collider[] found = new Collider[16];

    private bool Blocked(Vector3 foot, float room)
    {
        int count = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * (room + 0.12f), foot + Vector3.up * (room + 0.8f), room, found, ~LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (found[i].GetComponentInParent<PlayerMovement>() == null && found[i].GetComponentInParent<ThrowableItem>() == null && found[i].GetComponentInParent<BackpackPickup>() == null) return true;
        }
        return false;
    }
}
