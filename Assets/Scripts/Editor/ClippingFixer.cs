using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Cleans up scattered trees, rocks and logs that stick into each other.
// Safe to run again at any time, and worth running after every new Scatter: Scatter_Trees and
// Scatter_Rocks each keep their own props apart, but know nothing about each other's.
//
//   - Models that are broken themselves (see BrokenModels) are removed everywhere.
//   - A rock sticking into another rock: the smaller one is removed.
//   - Anything else (log in a tree, tree on a rock, ...): one of the two moves to a free spot
//     nearby, or is removed if there is none.
//
// Only props under a NatureScatterer are ever touched. Everything is one Ctrl+Z step.
public static class ClippingFixer
{
    // Models whose own surface folds through itself, so every copy looks like several jagged rocks
    // in one. Empty because the only one, SM_Boulder_B, was remodeled in Kit_Nature.blend.
    private static readonly string[] BrokenModels = { };

    private const float MaxMoveDistance = 20f;
    private const float Gap = 0.3f;               // free space kept around a moved prop, in meters
    private const float TrailClearance = 2f;      // from the middle of the path to a moved prop's edge
    private const float SpawnClearance = 4f;
    private const float MaxGroundBump = 0.3f;     // how uneven the ground under a moved prop may be
    private const float BuriedDepth = 0.03f;      // overlaps hidden under the ground don't count

    private class Item
    {
        public GameObject go;
        public string name;
        public NatureScatterer owner; // null = not a scattered prop, never touched
        public Vector3[] points;      // mesh corners in world space
        public int[] triangles;
        public Bounds bounds;

        public bool IsRock => name.StartsWith("SM_Rock") || name.StartsWith("SM_Boulder");
        public bool IsTree => go.GetComponentInChildren<CapsuleCollider>(true) != null;
        public float Size => bounds.size.x * bounds.size.y * bounds.size.z;

        public void Refresh()
        {
            MeshFilter filter = go.GetComponentInChildren<MeshFilter>(true);
            points = filter.sharedMesh.vertices.Select(filter.transform.TransformPoint).ToArray();
            triangles = filter.sharedMesh.triangles;
            bounds = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 p in points) bounds.Encapsulate(p);
        }
    }

    private static int groundMask;

    [MenuItem("Trailhead/Check For Clipping Props")]
    public static void Check()
    {
        groundMask = LayerMask.GetMask("Ground");
        Physics.SyncTransforms();
        List<Item> items = Collect();
        List<(Item a, Item b)> pairs = FindClipping(items);
        StringBuilder report = new StringBuilder($"[Clipping] {pairs.Count} clipping pair(s), {items.Count(IsBroken)} broken model(s).\n");
        foreach (var (a, b) in pairs) report.AppendLine($"  {a.name} {a.go.transform.position} x {b.name} {b.go.transform.position}");
        Debug.Log(report);
    }

    [MenuItem("Trailhead/Fix Clipping Props")]
    public static void Fix()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Clipping] Stop Play mode first.");
            return;
        }

        groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0)
        {
            Debug.LogError("[Clipping] Needs the 'Ground' layer.");
            return;
        }

        Physics.SyncTransforms();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Fix Clipping Props");
        int undoGroup = Undo.GetCurrentGroup();

        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        GameObject player = GameObject.Find("Player");
        List<Item> items = Collect();
        List<string> removed = new List<string>();
        List<string> moved = new List<string>();

        foreach (Item item in items.Where(IsBroken).ToList()) Remove(item, items, trail, removed);

        // Each pass fixes the prop with the most overlaps first, so as few as possible change.
        List<(Item a, Item b)> pairs = FindClipping(items);
        while (pairs.Count > 0)
        {
            Dictionary<Item, int> overlaps = pairs.SelectMany(p => new[] { p.a, p.b }).GroupBy(i => i).ToDictionary(g => g.Key, g => g.Count());
            var (item, remove) = pairs
                .Select(p => Choose(p.a, p.b))
                .OrderByDescending(c => overlaps[c.item])
                .ThenBy(c => c.item.Size)
                .First();

            Vector3 from = item.go.transform.position;
            if (!remove && MoveToFreeSpot(item, items, trail, player))
            {
                moved.Add($"{item.name} {from} -> {item.go.transform.position}");
            }
            else
            {
                Remove(item, items, trail, removed);
            }

            // Only the changed prop's overlaps are different now, and its new spot has none.
            pairs.RemoveAll(p => p.a == item || p.b == item);
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (removed.Count + moved.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Clipping] Removed {removed.Count}, moved {moved.Count}.\nRemoved:\n  {string.Join("\n  ", removed)}\nMoved:\n  {string.Join("\n  ", moved)}");
    }

    private static bool IsBroken(Item item) => item.owner != null && BrokenModels.Contains(item.name);

    // Which of two clipping props has to give way, and whether it is removed or moved.
    private static (Item item, bool remove) Choose(Item a, Item b)
    {
        if (a.owner == null) return (b, false);
        if (b.owner == null) return (a, false);
        Item smaller = a.Size <= b.Size ? a : b;
        if (a.IsRock && b.IsRock) return (smaller, true);
        // Trees stay where they are, unless it is tree against tree.
        if (a.IsTree != b.IsTree) return (a.IsTree ? b : a, false);
        return (smaller, false);
    }

    private static void Remove(Item item, List<Item> items, TrailOutput trail, List<string> log)
    {
        log.Add($"{item.name} {item.go.transform.position}");
        items.Remove(item);
        if (trail != null && trail.disabledProps.Contains(item.go))
        {
            Undo.RecordObject(trail, "Fix Clipping Props");
            trail.disabledProps.Remove(item.go);
        }
        Undo.DestroyObjectImmediate(item.go);
    }

    // ------------------------------------------------------------------
    // Finding overlaps
    // ------------------------------------------------------------------
    private static List<Item> Collect()
    {
        List<Item> items = new List<Item>();
        foreach (MeshFilter filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
        {
            if (filter.sharedMesh == null) continue;
            // The ground, and the path lying on it, are not things you can clip into.
            if (((1 << filter.gameObject.layer) & groundMask) != 0) continue;
            if (filter.GetComponentInParent<TrailOutput>(true) != null && filter.name == "Path") continue;
            if (filter.GetComponentInParent<StartForestOutput>(true) != null && filter.name == "Path") continue;
            if (filter.GetComponent<DistantScenery>() != null || filter.name == "Light Shafts") continue;

            NatureScatterer owner = filter.GetComponentInParent<NatureScatterer>(true);
            GameObject go = owner != null ? PrefabUtility.GetNearestPrefabInstanceRoot(filter.gameObject) : filter.gameObject;
            if (go == null) go = filter.gameObject;
            GameObject source = owner != null ? PrefabUtility.GetCorrespondingObjectFromSource(go) : null;
            Item item = new Item { go = go, owner = owner, name = source != null ? source.name : go.name };
            item.Refresh();
            items.Add(item);
        }
        return items;
    }

    private static List<(Item, Item)> FindClipping(List<Item> items)
    {
        List<(Item, Item)> pairs = new List<(Item, Item)>();
        // Props switched off by the trail are invisible, so they can't visibly clip.
        List<Item> visible = items.Where(i => i.go.activeInHierarchy).ToList();
        for (int i = 0; i < visible.Count; i++)
        {
            for (int j = i + 1; j < visible.Count; j++)
            {
                Item a = visible[i], b = visible[j];
                if (a.owner == null && b.owner == null) continue;
                if (!a.bounds.Intersects(b.bounds)) continue;
                if (EdgesCross(a, b) || EdgesCross(b, a)) pairs.Add((a, b));
            }
        }
        return pairs;
    }

    // True if any triangle edge of one model goes through a triangle of the other, above ground.
    private static bool EdgesCross(Item edges, Item faces)
    {
        for (int i = 0; i < edges.triangles.Length; i += 3)
        {
            for (int e = 0; e < 3; e++)
            {
                Vector3 p = edges.points[edges.triangles[i + e]];
                Vector3 q = edges.points[edges.triangles[i + (e + 1) % 3]];
                Bounds edge = new Bounds(p, Vector3.zero);
                edge.Encapsulate(q);
                if (!edge.Intersects(faces.bounds)) continue;

                for (int f = 0; f < faces.triangles.Length; f += 3)
                {
                    if (SegmentHitsTriangle(p, q, faces.points[faces.triangles[f]], faces.points[faces.triangles[f + 1]], faces.points[faces.triangles[f + 2]], out Vector3 hit)
                        && !IsBuried(hit)) return true;
                }
            }
        }
        return false;
    }

    private static bool IsBuried(Vector3 point)
    {
        const float up = 60f;
        return Physics.Raycast(point + Vector3.up * up, Vector3.down, up - BuriedDepth, groundMask);
    }

    // Moller-Trumbore intersection test.
    private static bool SegmentHitsTriangle(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c, out Vector3 hit)
    {
        hit = default;
        Vector3 dir = q - p, ab = b - a, ac = c - a;
        Vector3 pv = Vector3.Cross(dir, ac);
        float det = Vector3.Dot(ab, pv);
        if (Mathf.Abs(det) < 1e-9f) return false;
        Vector3 s = p - a;
        float u = Vector3.Dot(s, pv) / det;
        if (u < 0f || u > 1f) return false;
        Vector3 qv = Vector3.Cross(s, ab);
        float v = Vector3.Dot(dir, qv) / det;
        if (v < 0f || u + v > 1f) return false;
        float t = Vector3.Dot(ac, qv) / det;
        if (t < 0f || t > 1f) return false;
        hit = p + dir * t;
        return true;
    }

    // ------------------------------------------------------------------
    // Moving
    // ------------------------------------------------------------------
    private static bool MoveToFreeSpot(Item item, List<Item> items, TrailOutput trail, GameObject player)
    {
        Transform t = item.go.transform;
        Undo.RecordObject(t, "Fix Clipping Props");
        Vector3 oldPosition = t.position;
        Quaternion oldRotation = t.rotation;
        NatureScatterer rules = item.owner;
        float yaw = t.eulerAngles.y;
        float maxSlope = Mathf.Min(rules.maxSlopeDegrees, 35f);

        // Rings around the old spot, nearest first.
        for (float radius = 1f; radius <= MaxMoveDistance; radius += 1f)
        {
            int steps = Mathf.CeilToInt(radius * 4f);
            for (int s = 0; s < steps; s++)
            {
                float angle = (s + radius * 0.37f) * Mathf.PI * 2f / steps;
                Vector3 spot = oldPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!GroundAt(spot, out RaycastHit hit)) continue;
                if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) continue;
                if (hit.point.y < rules.minHeight && oldPosition.y >= rules.minHeight || hit.point.y > rules.maxHeight) continue;

                // Same way of standing on the ground as when it was scattered.
                Quaternion tilt = rules.alignToGroundNormal
                    ? Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, hit.normal), rules.alignBlend)
                    : Quaternion.identity;
                t.SetPositionAndRotation(hit.point - Vector3.up * rules.sinkIntoGround, tilt * Quaternion.Euler(0f, yaw, 0f));
                item.Refresh();

                if (IsFree(item, items, trail, player) && GroundIsEven(item, hit))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    Physics.SyncTransforms();
                    return true;
                }
            }
        }

        t.SetPositionAndRotation(oldPosition, oldRotation);
        item.Refresh();
        return false;
    }

    private static bool IsFree(Item item, List<Item> items, TrailOutput trail, GameObject player)
    {
        Bounds roomy = item.bounds;
        roomy.Expand(Gap * 2f);
        // Switched-off props count too, so nothing clips when the trail is removed.
        if (items.Any(other => other != item && other.bounds.Intersects(roomy))) return false;
        if (player != null && FlatDistance(item.bounds, player.transform.position) < SpawnClearance) return false;
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        if (forest != null && forest.backPath.Any(p => FlatDistance(item.bounds, p) < TrailClearance)) return false;
        return trail == null || trail.route.All(p => FlatDistance(item.bounds, p) >= TrailClearance);
    }

    // Long props would hover or sink at one end on bumpy ground.
    private static bool GroundIsEven(Item item, RaycastHit center)
    {
        if (item.IsTree) return true;
        Transform t = item.go.transform;
        Bounds local = item.go.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds;
        foreach (Vector2 corner in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
        {
            Vector3 foot = t.TransformPoint(new Vector3(local.center.x + local.extents.x * corner.x * 0.9f, 0f, local.center.z + local.extents.z * corner.y * 0.9f));
            if (!GroundAt(foot, out RaycastHit hit) || Mathf.Abs(hit.point.y - foot.y) > MaxGroundBump) return false;
        }
        return true;
    }

    private static bool GroundAt(Vector3 p, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out hit, 400f, groundMask);
    }

    private static float FlatDistance(Bounds b, Vector3 p)
    {
        p.y = b.center.y;
        return Mathf.Sqrt(b.SqrDistance(p));
    }
}
