using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The few trees with pine cones: one of the pines near the start, and some new ones beside the main
// trail. (The forest along the back path has no room for one.) Every cone is a real item that can be picked. Always gives the same trees
// and the same cones, with the same save ids, in the day and the night scene. Another Seed gives
// other places. Running it again replaces only what it made itself.
public static class ConeTreeSetup
{
    private const string GroupName = "PineConeTrees";
    private const string TreeModel = "SM_Pine_B", OldTreeModel = "SM_PineCones_A";
    private const string ConePath = "Assets/Prefabs/Gear/PineCone_Big.prefab";

    private const int Seed = 12;
    // One tree in each of these parts of the way, from 0 (the beginning) to 1 (the end).
    private static readonly Vector2[] AlongTrail = { new Vector2(0.12f, 0.32f), new Vector2(0.4f, 0.6f) };
    private const float NearestToPath = 4.6f, FarthestFromPath = 7.5f; // from the middle of the path to the trunk
    private const float MaxSlope = 20f, MaxStep = 1.6f;                // degrees; meters higher or lower than the path

    // The lowest branches of the model: eight corners, where the cones hang.
    private const float RimHeight = 2.42f, RimRadius = 2.3f, FirstCorner = 6f;
    private const float StemLength = 0.4f; // from the middle of a cone to its stem

    [MenuItem("Trailhead/Setup Pine Cone Trees")]
    public static void Setup()
    {
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        GameObject cone = AssetDatabase.LoadAssetAtPath<GameObject>(ConePath);
        if (EditorApplication.isPlaying || trail == null || forest == null || player == null || cone == null)
        {
            Debug.LogError("[Cones] Stop Play mode first, and open a scene with the player, the trail and the start forest. The pine cone comes from Trailhead > Setup Backpack And Items.");
            return;
        }

        int replaced = ReplaceOldTrees(forest);
        GameObject old = GameObject.Find(GroupName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        Physics.SyncTransforms();

        Transform group = new GameObject(GroupName).transform;
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Setup Pine Cone Trees");
        System.Random random = new System.Random(Seed);
        List<Transform> trees = new List<Transform>();

        // One of the closest pines that the player looks towards at the start.
        Vector3[] spots = StartForestBuilder.StartPines.Select(p => (Vector3)p).Where(p => Flat(p, player.transform.position) < 16.7f && Vector3.Dot(p - player.transform.position, player.transform.forward) > 0f).ToArray();
        Vector3 spot = spots[random.Next(spots.Length)];
        Transform start = Object.FindObjectsByType<Choppable>().Select(c => c.transform).FirstOrDefault(t => t.name.StartsWith(TreeModel) && Flat(t.position, spot) < 0.1f);
        if (start != null) trees.Add(start);

        foreach (Vector2 part in AlongTrail) trees.Add(PlaceTree(trail.route, part, group, random));
        Physics.SyncTransforms();

        int hanging = 0, lying = 0;
        for (int i = 0; i < trees.Count; i++)
        {
            if (trees[i] == null) continue;
            List<Vector3> path = trail.route.Concat(forest.backPath).ToList();
            path.Add(player.transform.position);
            Vector3 way = path.OrderBy(p => Flat(p, trees[i].position)).First() - trees[i].position;
            AddCones(trees[i], i, way, cone, group, random, ref hanging, ref lying);
        }

        EditorSceneManager.MarkSceneDirty(group.gameObject.scene);
        Debug.Log($"[Cones] {trees.Count(t => t != null)} trees with {hanging} hanging and {lying} lying pine cones; {replaced} old ones are ordinary pines now. Run Trailhead > Grow Grass and Setup Insects afterwards, and save the scene.");
    }

    // The trees with cones in the model become the same pines without, so the forest stays as closed.
    private static int ReplaceOldTrees(StartForestOutput forest)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(TreeModel));
        Transform parent = forest.transform.Find("Trees");
        int count = 0;
        foreach (Choppable old in Object.FindObjectsByType<Choppable>(FindObjectsInactive.Include))
        {
            if (!old.name.StartsWith(OldTreeModel)) continue;
            Transform tree = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
            Undo.RegisterCreatedObjectUndo(tree.gameObject, "Setup Pine Cone Trees");
            tree.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            tree.localScale = old.transform.lossyScale;
            Undo.DestroyObjectImmediate(old.gameObject);
            count++;
        }
        return count;
    }

    private static Transform PlaceTree(List<Vector3> path, Vector2 part, Transform group, System.Random random)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(TreeModel));
        Transform tree = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, group)).transform;
        List<Vector3> paths = Object.FindAnyObjectByType<TrailOutput>().route.Concat(Object.FindAnyObjectByType<StartForestOutput>().backPath).ToList();
        Bounds[] others = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)
            .Where(r => !r.transform.IsChildOf(tree) && r.gameObject.layer != LayerMask.NameToLayer("Ground"))
            .Where(r => r.name != "Path" && r.name != "Light Shafts" && r.GetComponent<DistantScenery>() == null && !r.name.StartsWith("Grass"))
            .Select(r => r.bounds).Where(b => b.size.y > 0.7f && b.size.x < 40f).ToArray();

        for (int tries = 0; tries < 6000; tries++)
        {
            Vector3 beside = path[(int)(Mathf.Lerp(part.x, part.y, (float)random.NextDouble()) * (path.Count - 1))];
            float angle = (float)random.NextDouble() * 360f, distance = Mathf.Lerp(NearestToPath, FarthestFromPath, (float)random.NextDouble());
            float size = Mathf.Lerp(0.95f, 1.1f, (float)random.NextDouble());
            Vector3 p = beside + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
            if (!Ground(p, out RaycastHit hit) || Vector3.Angle(hit.normal, Vector3.up) > MaxSlope || Mathf.Abs(hit.point.y - beside.y) > MaxStep) continue;
            if (paths.Any(q => Flat(q, p) < NearestToPath)) continue;

            tree.SetPositionAndRotation(hit.point - Vector3.up * 0.1f, Quaternion.Euler(0f, angle, 0f));
            tree.localScale = Vector3.one * size;
            // The crowns may touch other trees, as they do in the rest of the forest. It gets less strict.
            float width = Mathf.Lerp(3.8f, 1.6f, tries / 6000f) * size;
            Bounds room = new Bounds(hit.point + Vector3.up * 3f, new Vector3(width, 5f, width));
            if (!others.Any(room.Intersects)) return tree;
        }
        Debug.LogWarning("[Cones] There was no room for one of the trees.");
        Object.DestroyImmediate(tree.gameObject);
        return null;
    }

    // Three or so on the lowest branches, on the side of the path, and one or two on the ground below.
    private static void AddCones(Transform tree, int number, Vector3 toPath, GameObject prefab, Transform group, System.Random random, ref int hanging, ref int lying)
    {
        float size = tree.lossyScale.x;
        string id = prefab.GetComponent<ThrowableItem>().saveId;
        Vector3[] corners = Enumerable.Range(0, 8).Select(i => (FirstCorner + 45f * i) * Mathf.Deg2Rad)
            .Select(a => tree.TransformPoint(new Vector3(Mathf.Cos(a) * RimRadius, RimHeight, Mathf.Sin(a) * RimRadius)))
            .OrderBy(p => Vector3.Angle(Vector3.ProjectOnPlane(p - tree.position, Vector3.up), Vector3.ProjectOnPlane(toPath, Vector3.up)) + random.Next(60)).ToArray();

        int wantHanging = 2 + random.Next(2), wantLying = 1 + random.Next(2), cone = 0;
        foreach (Vector3 corner in corners)
        {
            if (wantHanging == 0) break;
            Vector3 middle = corner + Vector3.down * StemLength;
            // Within reach from the ground, and not inside something.
            if (!Ground(corner, out RaycastHit hit) || middle.y - hit.point.y < 1.3f || middle.y - hit.point.y > 2.7f) continue;
            if (Physics.CheckSphere(middle, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            GameObject item = NewCone(prefab, group, $"{id}#{number}-{cone++}", middle);
            // The stem is at the lower end of the model.
            item.transform.rotation = Quaternion.Euler(180f + random.Next(-9, 10), random.Next(360), random.Next(-9, 10));
            item.GetComponent<ThrowableItem>().startsStuck = true;
            item.AddComponent<HangingCone>().tree = tree.GetComponent<Choppable>();
            PrefabUtility.RecordPrefabInstancePropertyModifications(item.GetComponent<ThrowableItem>());
            Physics.SyncTransforms();
            wantHanging--;
            hanging++;
        }
        for (int tries = 0; tries < 200 && wantLying > 0; tries++)
        {
            Vector3 way = Quaternion.Euler(0f, random.Next(-100, 101), 0f) * Vector3.ProjectOnPlane(toPath, Vector3.up).normalized;
            Vector3 p = tree.position + way * (Mathf.Lerp(1.3f, 3f, (float)random.NextDouble()) * size);
            if (!Ground(p, out RaycastHit hit) || Vector3.Angle(hit.normal, Vector3.up) > MaxSlope) continue;
            Vector3 middle = hit.point + hit.normal * 0.34f;
            if (Physics.CheckSphere(middle, 0.33f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            GameObject item = NewCone(prefab, group, $"{id}#{number}-{cone++}", middle);
            item.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(75f, random.Next(360), 0f);
            Physics.SyncTransforms();
            wantLying--;
            lying++;
        }
    }

    private static GameObject NewCone(GameObject prefab, Transform group, string id, Vector3 position)
    {
        GameObject cone = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        cone.transform.position = position;
        ThrowableItem item = cone.GetComponent<ThrowableItem>();
        item.saveId = id;
        item.returnsToItsPlace = false; // once picked it never grows back
        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        return cone;
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static bool Ground(Vector3 p, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out hit, 400f, LayerMask.GetMask("Ground"));
    }
}
