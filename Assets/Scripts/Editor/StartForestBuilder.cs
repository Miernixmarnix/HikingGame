using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the dense forest around the starting spot, so the mountains stay hidden until the summit,
// and a path behind the start that ends in a dead end between the trees.
// The way from the start to the main trail stays open (see ClearWayToTrail).
// Works in the day and the night scene. Everything goes under one "StartForest" object, and only
// that object is replaced when you run it again; nothing else in the scene is moved or switched off.
//
// Order of work: back path, the closed end of it, logs, tall trees exactly where the view from the
// start is open, the rest of the forest around them, and undergrowth last. The same seed gives the same forest.
//
// The trees don't stand under a scatterer, so Scatter, Build Trail and Fix Clipping Props never
// move them.
public static class StartForestBuilder
{
    private const string OutputName = "StartForest";
    private const int Seed = 2024;

    // --- Back path. World positions (x, z), from just behind the start to the foot of the mountain ---
    private static readonly Vector2[] BackPathStops =
    {
        new Vector2(-35.5f, -23f), new Vector2(-53f, -33.5f), new Vector2(-71f, -31f), new Vector2(-88f, -43f), new Vector2(-104f, -41.5f), new Vector2(-113f, -47f),
    };
    private const float ClosedLength = 26f;      // the last meters, with walls on both sides
    private const float WallDistance = 3.4f;     // from the middle of the path to the invisible wall
    private const float WallHeight = 12f;

    // --- Forest ---
    private const float ForestRadius = 47f;      // around the start
    private const float BackForestWidth = 17f;   // on both sides of the back path
    private const float TrailForestWidth = 15f;  // on both sides of the first part of the main trail
    private const int TrailForestPoints = 55;
    private const float ClearingRadius = 10.5f;  // open space around the start
    private const float MaxTreeSlope = 34f;
    private const int OakCount = 9;
    private const int TreeTries = 5200, UndergrowthTries = 4200;

    // --- Logs ---
    private const int LogCount = 18;

    // --- The way from the start to the main trail. Nothing stands on it, so the player sees where to go ---
    private const float WayWidth = 3f;           // open on both sides of the straight line to the trail
    private const float TrailWayWidth = 2.6f;    // open on both sides of the first part of the trail
    private const int TrailWayPoints = 30;

    private static readonly Vector2 Backpack = new Vector2(-17.25f, -16.8f);
    private static readonly Vector2 Pickups = new Vector2(1.5f, -11f);

    // x, y, z, size. Big pines around the start; Trailhead > Setup Pine Cone Trees hangs cones in one of them.
    internal static readonly Vector4[] StartPines =
    {
        new Vector4(-13.45f, -5.87f, -20.88f, 1.00f), new Vector4(-17.70f, -4.95f, -9.12f, 1.12f), new Vector4(-17.57f, -6.89f, -27.15f, 0.92f), new Vector4(-25.38f, -5.16f, -5.52f, 1.05f),
        new Vector4(-4.74f, -4.05f, -21.46f, 1.15f), new Vector4(-35.28f, -5.11f, -1.65f, 1.10f), new Vector4(-44.71f, -5.36f, -16.75f, 1.05f),
    };

    // Name, size range, how common it is, and which part of the forest it likes (see PickTree).
    private static readonly (string name, float min, float max, float weight, int grove)[] Trees =
    {
        ("SM_Fir_A", 0.75f, 1.3f, 5f, 0), ("SM_Spruce_A", 0.8f, 1.2f, 3f, 0), ("SM_Pine_B", 0.9f, 1.25f, 1.2f, 0), ("SM_Pine_C", 0.85f, 1.2f, 1.5f, 0),
        ("SM_Birch_A", 0.85f, 1.35f, 2f, 1), ("SM_Oak_A", 0.7f, 1.2f, 4f, 1), ("SM_TreeRound_B", 0.9f, 1.4f, 0.8f, 1), ("SM_TreeDead_A", 0.8f, 1.3f, 0.35f, 1),
    };

    private static int groundMask;
    private static System.Random random;
    private static List<Thing> things;
    private static List<Vector3> backPath;
    private static List<Vector3> mainTrail;
    private static Vector2 start;
    private static float startEye;
    private static Transform treeParent, undergrowthParent, logParent;
    private static readonly Dictionary<string, float[]> profiles = new Dictionary<string, float[]>(), solids = new Dictionary<string, float[]>();

    // Something standing in the scene, simplified to a stack of circles: one radius per half meter.
    private class Thing
    {
        public Vector3 foot;
        public float size = 1f;
        public float[] radii;    // how far it reaches at most
        public float[] solid;    // how far it reaches in every direction, so it surely blocks the view
        public float Top => foot.y + (radii.Length + First) * Band * size;

        public float RadiusAt(float y) => At(radii, y);
        public float SolidAt(float y) => At(solid ?? radii, y);

        private float At(float[] profile, float y)
        {
            int band = Mathf.FloorToInt((y - foot.y) / size / Band) - First;
            return band < 0 || band >= profile.Length ? 0f : profile[band] * size;
        }

        // Widest part at the height of someone walking past.
        public float WidthNearGround()
        {
            float widest = 0f;
            for (float h = 0f; h < 2.6f; h += Band * 0.5f) widest = Mathf.Max(widest, RadiusAt(foot.y + h));
            return widest;
        }
    }

    private const float Band = 0.5f;
    private const int First = -1; // profiles begin half a meter below the origin

    [MenuItem("Trailhead/Build Start Forest")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Forest] Stop Play mode first.");
            return;
        }

        GameObject player = GameObject.Find("Player");
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        Material material = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        groundMask = LayerMask.GetMask("Ground");
        if (player == null || trail == null || material == null || groundMask == 0)
        {
            Debug.LogError("[Forest] Needs the player, the main trail (Trailhead > Build Trail) and the 'Ground' layer.");
            return;
        }

        PrepareModels();
        ShowClearedProps();
        Remove();
        Physics.SyncTransforms();
        random = new System.Random(Seed);
        profiles.Clear();
        solids.Clear();
        start = Flat(player.transform.position);
        startEye = player.transform.position.y + 0.4f;
        mainTrail = trail.route;

        GameObject root = new GameObject(OutputName);
        StartForestOutput output = root.AddComponent<StartForestOutput>();
        things = CollectScene(root.transform);

        // Each scene has its own path meshes, so building in one never changes the other.
        string meshName = "BackPath_" + root.scene.name;
        backPath = TrailBuilder.BuildSidePath(BackPathStops.ToList(), root.transform, material, meshName);
        if (backPath == null)
        {
            Object.DestroyImmediate(root);
            return;
        }
        output.backPath = backPath;

        treeParent = NewGroup("Trees", root.transform);
        undergrowthParent = NewGroup("Undergrowth", root.transform);
        logParent = NewGroup("Logs", root.transform);

        PlaceStartPines();
        CloseDeadEnd(root.transform, meshName + "Walls");
        int logs = PlaceLogs();
        // The trees that hide the mountains go first, while there is still room for tall ones.
        PlaceOaks();
        int gaps = CloseView(player.transform.position, 34f, 30f, 27f, 24f, 21f, 18f, 12f);
        int trees = PlaceForest();
        gaps += CloseView(player.transform.position, 34f, 30f, 27f, 24f, 21f, 18f, 12f, 7f, 3f, 1f);
        int undergrowth = PlaceUndergrowth();

        foreach (Transform t in root.GetComponentsInChildren<Transform>())
        {
            // Logs and stumps shake when the knife hits them, and loose logs roll.
            if (t.GetComponentInParent<PushableLog>() != null || t.GetComponentInParent<Choppable>() != null) continue;
            // Trees and plants sway in the wind, and a static one can't.
            if (t.TryGetComponent(out Renderer renderer) && WindSetup.Sways(renderer)) continue;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        Undo.RegisterCreatedObjectUndo(root, "Build Start Forest");
        Physics.SyncTransforms();
        ClearWayToTrail();
        BigOakSetup.MakeRoom();
        if (GameObject.Find("PineConeTrees") != null) ConeTreeSetup.Setup(); // one of its trees was in the old forest
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);

        float length = 0f;
        for (int i = 0; i + 1 < backPath.Count; i++) length += Vector3.Distance(backPath[i], backPath[i + 1]);
        string kinds = string.Join(", ", root.GetComponentsInChildren<MeshFilter>().GroupBy(f => f.name).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
        Debug.Log($"[Forest] Back path {length:F0} m, {treeParent.childCount} trees ({trees} scattered, {gaps} to hide the mountains), {logs} logs ({PhysicsLogSetup.CountIn(root)} physics), {undergrowth} undergrowth.\n{kinds}");
    }

    [MenuItem("Trailhead/Remove Start Forest")]
    public static void Remove()
    {
        foreach (StartForestOutput old in Object.FindObjectsByType<StartForestOutput>(FindObjectsInactive.Include))
        {
            EditorSceneManager.MarkSceneDirty(old.gameObject.scene);
            Undo.DestroyObjectImmediate(old.gameObject);
        }
    }

    // Prefabs and trunk colliders for the models of Kit_Forest.blend. Existing prefabs are left alone.
    private static void PrepareModels()
    {
        foreach (string name in Trees.Select(t => t.name).Concat(new[] { "SM_FirYoung_A", "SM_Bush_A", "SM_Bush_B", "SM_Fern_A" }))
        {
            ModelImporter importer = AssetImporter.GetAtPath($"{KitPrefabBuilder.KitModelsFolder}/{name}.fbx") as ModelImporter;
            if (importer == null || importer.materialImportMode == ModelImporterMaterialImportMode.None) continue;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }
        KitPrefabBuilder.BuildPrefabs();
        KitPrefabBuilder.EnsureColliders();
    }

    // ------------------------------------------------------------------
    // Dead end
    // ------------------------------------------------------------------

    // Walls the player can't see around the end of the path, hidden by a tight row of trees, boulders
    // and heavy logs, so it looks as closed as it is.
    private static void CloseDeadEnd(Transform root, string meshName)
    {
        List<Vector2> route = backPath.Select(Flat).ToList();
        int from = route.Count - 1;
        for (float length = 0f; from > 0 && length < ClosedLength; from--) length += Vector2.Distance(route[from], route[from - 1]);

        // The points 'distance' away from the last part of the path: along one side, around the end, back.
        List<Vector2> Outline(float distance)
        {
            List<Vector2> left = new List<Vector2>(), right = new List<Vector2>(), cap = new List<Vector2>();
            for (int i = from; i < route.Count; i++)
            {
                Vector2 along = (route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)]).normalized;
                Vector2 side = new Vector2(-along.y, along.x) * distance;
                left.Add(route[i] + side);
                right.Add(route[i] - side);
                if (i < route.Count - 1) continue;
                for (int a = 15; a < 180; a += 15)
                {
                    float angle = a * Mathf.Deg2Rad;
                    cap.Add(route[i] + side * Mathf.Cos(angle) + along * (distance * Mathf.Sin(angle)));
                }
            }
            right.Reverse();
            // On the inside of a bend, points can end up too close to another part of the path.
            return left.Concat(cap).Concat(right).Where(p => route.All(r => Vector2.Distance(r, p) > distance - 0.15f)).ToList();
        }

        TrailBuilder.FlatMesh walls = new TrailBuilder.FlatMesh();
        List<Vector2> line = Outline(WallDistance);
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vector3 a = OnGround(line[i]), b = OnGround(line[i + 1]);
            Vector3[] wall = { a + Vector3.down * 4f, b + Vector3.down * 4f, b + Vector3.up * WallHeight, a + Vector3.up * WallHeight };
            Vector3 normal = Vector3.Cross(b - a, Vector3.up);
            // Solid from both sides.
            walls.AddPolygon(wall, normal, Vector2.zero);
            walls.AddPolygon(wall, -normal, Vector2.zero);
        }
        TrailBarrier.AddWalls(root, "Dead End Walls (invisible)", TrailBuilder.SaveMesh(walls, meshName));

        // Boulders and big logs right across the end.
        Vector2 end = route.Last(), ahead = (end - route[route.Count - 6]).normalized, across = new Vector2(-ahead.y, ahead.x);
        float yaw = Mathf.Atan2(ahead.x, ahead.y) * Mathf.Rad2Deg;
        PlaceSolid("SM_Boulder_B", end + ahead * 5.4f, 1f, yaw + 10f, 0.45f);
        PlaceSolid("SM_Boulder_C", end + ahead * 3.2f + across * 4.6f, 1.15f, yaw + 70f, 0.3f);
        PlaceSolid("SM_Log_B", end + ahead * 3.0f - across * 4.3f, 1.35f, yaw + 40f, 0.08f, logParent);

        // First a hedge right behind the wall that nobody can look through, then taller trees over it.
        string[] hedge = { "SM_FirYoung_A", "SM_Bush_B", "SM_FirYoung_A" };
        foreach (float extra in new[] { 0.6f, 1.2f, 2.2f, 3.2f, 4.4f })
        {
            foreach (Vector2 p in Outline(WallDistance + extra))
            {
                string name = hedge[random.Next(hedge.Length)];
                TryPlace(name, p, Range(1f, 1.35f), name == "SM_Bush_B" ? undergrowthParent : treeParent, 48f, 0.8f);
            }
        }
        foreach (string name in new[] { "SM_Pine_C", "SM_Fir_A", "SM_Spruce_A" })
        {
            foreach (float extra in new[] { 1.4f, 2.4f, 3.6f, 5f, 6.5f, 8f })
            {
                foreach (Vector2 p in Outline(WallDistance + extra)) TryPlace(name, p, Range(0.9f, 1.2f), treeParent, 48f, 1f);
            }
        }
    }

    // Without looking for free space: used for the few hand-picked things at the dead end.
    private static void PlaceSolid(string name, Vector2 p, float size, float yaw, float sink, Transform parent = null)
    {
        if (!Ground(p, out RaycastHit hit)) return;
        GameObject go = NewProp(name, parent != null ? parent : treeParent);
        go.transform.localScale = Vector3.one * size;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = hit.point - hit.normal * sink;
        things.Add(new Thing { foot = go.transform.position, size = size, radii = Profile(name), solid = solids[name] });
    }

    private static void PlaceStartPines()
    {
        for (int i = 0; i < StartPines.Length; i++)
        {
            GameObject tree = NewProp("SM_Pine_B", treeParent);
            tree.transform.SetPositionAndRotation(StartPines[i], Quaternion.Euler(0f, i * 137f, 0f));
            tree.transform.localScale = Vector3.one * StartPines[i].w;
            things.Add(new Thing { foot = tree.transform.position, size = StartPines[i].w, radii = Profile("SM_Pine_B"), solid = solids["SM_Pine_B"] });
        }
    }

    // ------------------------------------------------------------------
    // Logs
    // ------------------------------------------------------------------
    private static int PlaceLogs()
    {
        int placed = 0;
        for (int tries = 0; tries < 3000 && placed < LogCount; tries++)
        {
            // Half of them near the start, the others along the back path.
            Vector2 p;
            if (placed % 2 == 0) p = start + Direction(Range(0f, 360f)) * Range(8.5f, 26f);
            else p = Flat(backPath[random.Next(6, backPath.Count - 45)]) + Direction(Range(0f, 360f)) * Range(5f, 10f);

            string name = random.NextDouble() < 0.5 ? "SM_Log_A" : "SM_Log_B";
            // Every third log is big and stays put. The rest are small enough to push.
            bool physics = placed % 3 != 2;
            float size = physics ? Range(0.65f, 0.95f) : Range(1.15f, 1.5f);
            float reach = Profile(name).Max() * size;
            if (FlatDistance(p, backPath) < reach + (physics ? 2.6f : 1.6f) || FlatDistance(p, mainTrail) < reach + 4f) continue;
            if (Vector2.Distance(p, start) < reach + 6f || Vector2.Distance(p, Backpack) < reach + 3f || Vector2.Distance(p, Pickups) < reach + 4f) continue;
            if (!Ground(p, out RaycastHit hit) || Slope(hit) > (physics ? PhysicsLogSetup.MaxSlope : 25f)) continue;
            if (!IsFree(new Thing { foot = hit.point, size = size, radii = Profile(name), solid = solids[name] }, 0.4f)) continue;

            GameObject log = NewProp(name, logParent);
            log.transform.localScale = new Vector3(size * Range(0.9f, 1.15f), size, size);
            log.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Range(0f, 360f), 0f);
            log.transform.position = hit.point - hit.normal * 0.06f;
            if (physics && !PhysicsLogSetup.LiesEven(log)) { Object.DestroyImmediate(log); continue; }
            if (physics) PhysicsLogSetup.MakePhysical(log, false);
            things.Add(new Thing { foot = hit.point, size = size * 1.15f, radii = Profile(name), solid = solids[name] });
            placed++;
        }
        return placed;
    }

    // ------------------------------------------------------------------
    // Trees and undergrowth
    // ------------------------------------------------------------------
    // The widest trees, so they need their place before everything else.
    private static void PlaceOaks()
    {
        int placed = 0;
        for (int i = 0; i < 400 && placed < OakCount; i++)
        {
            Vector2 p = i % 2 == 0 ? start + Direction(Range(0f, 360f)) * Range(13f, 30f) : Flat(backPath[random.Next(8, backPath.Count - 40)]) + Direction(Range(0f, 360f)) * Range(4f, 9f);
            bool crowded = things.Any(t => t.radii == Profile("SM_Oak_A") && Vector2.Distance(Flat(t.foot), p) < 13f);
            if (!crowded && TryPlace("SM_Oak_A", p, Range(0.85f, 1.3f), treeParent, 25f)) placed++;
        }
    }

    private static int PlaceForest()
    {
        int placed = 0;
        for (int i = 0; i < TreeTries; i++)
        {
            Vector2 p = RandomForestSpot();
            var tree = PickTree(p);
            if (TryPlace(tree.name, p, Range(tree.min, tree.max), treeParent, MaxTreeSlope)) placed++;
            // Young firs fill in between the bigger trees, once most of those stand.
            if (i > TreeTries / 2 && i % 12 == 0 && TryPlace("SM_FirYoung_A", p + Direction(Range(0f, 360f)) * Range(2f, 4f), Range(0.6f, 1.35f), treeParent, MaxTreeSlope)) placed++;
        }
        return placed;
    }

    private static int PlaceUndergrowth()
    {
        string[] names = { "SM_Bush_B", "SM_Bush_A", "SM_Fern_A", "SM_Fern_A", "SM_Bush_A" };
        int placed = 0;
        for (int i = 0; i < UndergrowthTries; i++)
        {
            Vector2 p = RandomForestSpot();
            // In patches, with open ground between them.
            if (Mathf.PerlinNoise(p.x * 0.11f + 50f, p.y * 0.11f + 50f) < 0.42f) continue;
            string name = names[random.Next(names.Length)];
            if (TryPlace(name, p, name == "SM_Bush_B" ? Range(0.6f, 1.15f) : Range(0.7f, 1.4f), undergrowthParent, 38f, 0.1f)) placed++;
        }
        return placed;
    }

    private static Vector2 RandomForestSpot()
    {
        double pick = random.NextDouble();
        if (pick < 0.6) return start + Direction(Range(0f, 360f)) * (ForestRadius * Mathf.Sqrt((float)random.NextDouble()));
        if (pick < 0.88) return Flat(backPath[random.Next(backPath.Count)]) + Direction(Range(0f, 360f)) * Range(0f, BackForestWidth);
        return Flat(mainTrail[random.Next(Mathf.Min(TrailForestPoints, mainTrail.Count))]) + Direction(Range(0f, 360f)) * Range(0f, TrailForestWidth);
    }

    // Conifers and leafy trees each have their own parts of the forest, with some mixing.
    private static (string name, float min, float max, float weight, int grove) PickTree(Vector2 p)
    {
        float leafy = Leafiness(p);
        float Weight((string name, float min, float max, float weight, int grove) t) => t.weight * (t.grove == 1 ? leafy : 1f - leafy);
        float roll = Range(0f, Trees.Sum(Weight));
        foreach (var tree in Trees)
        {
            roll -= Weight(tree);
            if (roll <= 0f) return tree;
        }
        return Trees[0];
    }

    private static float Leafiness(Vector2 p)
    {
        return Mathf.SmoothStep(0.12f, 0.88f, Mathf.InverseLerp(0.38f, 0.62f, Mathf.PerlinNoise(p.x * 0.045f + 20f, p.y * 0.045f + 20f)));
    }

    private static bool TryPlace(string name, Vector2 p, float size, Transform parent, float maxSlope, float pathGap = 0.9f)
    {
        if (Vector2.Distance(p, start) < ClearingRadius || !Ground(p, out RaycastHit hit) || Slope(hit) > maxSlope) return false;
        Thing thing = new Thing { foot = hit.point - Vector3.up * 0.08f, size = size, radii = Profile(name), solid = solids[name] };
        if (!LeavesRoom(thing, pathGap) || !IsFree(thing, 0.05f)) return false;

        GameObject go = NewProp(name, parent);
        go.transform.SetPositionAndRotation(thing.foot, Quaternion.Euler(0f, Range(0f, 360f), 0f));
        go.transform.localScale = Vector3.one * size;
        things.Add(thing);
        return true;
    }

    // Keeps the start, the paths and everything there is to find open.
    private static bool LeavesRoom(Thing thing, float pathGap)
    {
        Vector2 p = Flat(thing.foot);
        float low = thing.WidthNearGround();
        if (Vector2.Distance(p, start) < ClearingRadius) return false;
        if (Vector2.Distance(p, Backpack) < low + 4.5f || Vector2.Distance(p, Pickups) < low + 5f) return false;
        if (FlatDistance(p, backPath) < low + 1.1f + pathGap || FlatDistance(p, mainTrail) < low + 1.4f + pathGap) return false;
        // Open lanes from the clearing to the main trail and to the pickups, so both can be found.
        if (DistanceToWay(p, start, mainTrail) < low) return false;
        // Over the lane to the pickups only high crowns may hang, so they stay in sight from the start
        // while the mountain above them doesn't.
        float lane = low;
        for (float y = thing.foot.y; y < startEye + 0.8f; y += Band * 0.5f) lane = Mathf.Max(lane, thing.RadiusAt(y));
        return DistanceToLine(p, start, Pickups) >= lane + 2f;
    }

    // How far a spot is from the open way to the trail. 0 or less = on it.
    private static float DistanceToWay(Vector2 p, Vector2 from, List<Vector3> trail)
    {
        float distance = DistanceToLine(p, from, Flat(trail[0])) - WayWidth;
        for (int i = 0; i < TrailWayPoints && i < trail.Count; i++) distance = Mathf.Min(distance, Vector2.Distance(p, Flat(trail[i])) - TrailWayWidth);
        return distance;
    }

    // Switches off the trees, bushes and logs (not rocks) that reach over the way to the trail at eye height or
    // lower. Safe to run again: what doesn't stand in the way anymore comes back.
    internal static List<GameObject> ClearWayToTrail()
    {
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        if (forest == null || trail == null || player == null) return new List<GameObject>();
        groundMask = LayerMask.GetMask("Ground");

        ShowClearedProps();
        Undo.RecordObject(forest, "Clear Way To Trail");
        IEnumerable<Transform> props = Object.FindObjectsByType<NatureScatterer>().SelectMany(s => s.container != null ? new[] { s.transform, s.container } : new[] { s.transform })
            .Append(forest.transform).SelectMany(group => group.GetComponentsInChildren<Transform>()).Distinct();
        foreach (Transform prop in props)
        {
            if (!prop.name.StartsWith("SM_") || prop.name.StartsWith("SM_Boulder") || prop.parent.name.StartsWith("SM_")) continue;
            MeshFilter filter = prop.GetComponentInChildren<MeshFilter>();
            if (filter == null || DistanceToWay(Flat(prop.position), Flat(player.transform.position), trail.route) > 12f) continue;
            float ground = OnGround(Flat(prop.position)).y;
            bool blocks = filter.sharedMesh.vertices.Select(filter.transform.TransformPoint)
                .Any(v => v.y > ground + 0.35f && v.y < ground + 2.6f && DistanceToWay(Flat(v), Flat(player.transform.position), trail.route) < 0f);
            if (!blocks) continue;
            Undo.RecordObject(prop.gameObject, "Clear Way To Trail");
            prop.gameObject.SetActive(false);
            forest.clearedProps.Add(prop.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(forest.gameObject.scene);
        return forest.clearedProps;
    }

    private static void ShowClearedProps()
    {
        foreach (StartForestOutput forest in Object.FindObjectsByType<StartForestOutput>(FindObjectsInactive.Include))
        {
            Undo.RecordObject(forest, "Clear Way To Trail");
            foreach (GameObject prop in forest.clearedProps.Where(p => p != null))
            {
                Undo.RecordObject(prop, "Clear Way To Trail");
                prop.SetActive(true);
            }
            forest.clearedProps.Clear();
        }
    }

    private static bool IsFree(Thing thing, float gap)
    {
        foreach (Thing other in things)
        {
            float distance = Vector2.Distance(Flat(thing.foot), Flat(other.foot)) - gap;
            if (distance > 12f) continue;
            float top = Mathf.Min(thing.Top, other.Top);
            for (float y = Mathf.Max(thing.foot.y, other.foot.y) - Band; y < top; y += 0.25f)
            {
                float a = thing.RadiusAt(y), b = other.RadiusAt(y);
                if (a > 0f && b > 0f && a + b > distance) return false;
            }
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Hiding the mountains
    // ------------------------------------------------------------------

    // Looks around from the start and from the ground beside it. Wherever far ground, or open sky just
    // above the horizon, is still in view, a tree is put in that line of sight.
    private static int CloseView(Vector3 player, params float[] elevations)
    {
        List<Vector3> eyes = new List<Vector3> { player + Vector3.up * 0.4f };
        foreach (Vector2 step in new[] { new Vector2(8, 3), new Vector2(-8, 2), new Vector2(-2, -8), new Vector2(3, 8) }) eyes.Add(OnGround(start + step) + Vector3.up * 1.4f);
        for (int i = 8; i < backPath.Count; i += 12) eyes.Add(backPath[i] + Vector3.up * 1.4f);

        int placed = 0;
        foreach (Vector3 eye in eyes)
        {
            foreach (float elevation in elevations)
            {
                for (float yaw = 0f; yaw < 360f; yaw += 2f)
                {
                    Vector2 flat = Direction(yaw);
                    Vector3 direction = new Vector3(flat.x, Mathf.Tan(elevation * Mathf.Deg2Rad), flat.y);
                    bool hit = Physics.Raycast(eye, direction, out RaycastHit ground, 1500f, groundMask);
                    if (hit ? ground.distance < 60f : elevation > 9f) continue;
                    if (IsHidden(eye, direction)) continue;
                    if (PlugView(eye, flat, elevation)) placed++;
                }
            }
        }
        return placed;
    }

    private static bool IsHidden(Vector3 eye, Vector3 direction)
    {
        Vector2 flat = new Vector2(direction.x, direction.z);
        foreach (Thing thing in things)
        {
            Vector2 to = Flat(thing.foot) - Flat(eye);
            float along = Vector2.Dot(to, flat);
            if (along < 1f || along > 80f) continue;
            float aside = Mathf.Abs(to.x * flat.y - to.y * flat.x);
            if (thing.SolidAt(eye.y + direction.y * along) * 0.9f > aside) return true;
        }
        return false;
    }

    private static bool PlugView(Vector3 eye, Vector2 flat, float elevation)
    {
        float rise = Mathf.Tan(elevation * Mathf.Deg2Rad);
        // The slim spruce fits nearly everywhere, so it comes last or the forest would be all spruce.
        // Birches and oaks only get picked in the leafy parts.
        string[] conifers = { "SM_Pine_C", "SM_Fir_A", "SM_Fir_A" }, leafy = { "SM_Oak_A", "SM_Oak_A", "SM_Birch_A" };
        string[] Tall(Vector2 p) => (Leafiness(p) > 0.5f ? leafy : conifers).OrderBy(_ => random.Next()).Append("SM_Spruce_A").Append("SM_Birch_A").ToArray();
        string[] low = { "SM_Fir_A", "SM_Oak_A", "SM_FirYoung_A", "SM_Bush_B" };
        for (float distance = 11f; distance < 62f; distance += 1f)
        {
            // Also a little to the side, so a wide crown can cover the view over a path or a glade.
            foreach (float aside in new[] { 0f, 1.5f, -1.5f, 3f, -3f })
            {
                Vector2 p = Flat(eye) + flat * distance + new Vector2(flat.y, -flat.x) * aside;
                if (!Ground(p, out RaycastHit hit)) continue;
                foreach (string name in elevation > 6f ? Tall(p) : low)
                {
                    float size = name == "SM_Bush_B" ? 1.15f : Range(1.05f, 1.35f);
                    Thing thing = new Thing { foot = hit.point, size = size, radii = Profile(name), solid = solids[name] };
                    if (thing.SolidAt(eye.y + rise * distance) * 0.9f < Mathf.Abs(aside) + 0.3f) continue;
                    if (TryPlace(name, p, size, name == "SM_Bush_B" ? undergrowthParent : treeParent, MaxTreeSlope)) return true;
                }
            }
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Small helpers
    // ------------------------------------------------------------------

    // Everything already standing near the start. Obstacles, signs and items are treated as solid blocks.
    private static List<Thing> CollectScene(Transform ignore)
    {
        List<Thing> result = new List<Thing>();
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            Transform t = renderer.transform;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || t.IsChildOf(ignore) || (groundMask & (1 << t.gameObject.layer)) != 0) continue;
            if (t.name == "Path" || t.GetComponent<DistantScenery>() != null || t.GetComponentInParent<PlayerMovement>(true) != null) continue;
            if (t.root.name.ToLowerInvariant().Contains("marker") || t.root.name.StartsWith("Bridge")) continue;
            Bounds b = renderer.bounds;
            if (b.extents.x > 20f || Mathf.Abs(b.center.x - start.x) > 130f || Mathf.Abs(b.center.z - start.y) > 90f) continue;

            // Round bounds, so logs lying askew are covered too.
            float radius = new Vector2(b.extents.x, b.extents.z).magnitude;
            Thing thing = new Thing { foot = new Vector3(b.center.x, b.min.y, b.center.z) };
            if (t.name.StartsWith("SM_") && t.GetComponent<CapsuleCollider>() != null)
            {
                thing.foot = t.position;
                thing.size = Mathf.Max(t.lossyScale.x, t.lossyScale.y);
                thing.radii = ProfileOf(t.name, filter);
                thing.solid = solids[t.name.Split(' ')[0]];
            }
            else thing.radii = Enumerable.Repeat(radius, Mathf.CeilToInt(b.size.y / Band) - First).ToArray();
            result.Add(thing);
        }
        return result;
    }

    private static float[] Profile(string name)
    {
        return ProfileOf(name, LoadPrefab(name).GetComponentInChildren<MeshFilter>());
    }

    // How far the model reaches from its origin, per half meter of height.
    private static float[] ProfileOf(string name, MeshFilter filter)
    {
        name = name.Split(' ')[0]; // copies are called "SM_Pine_A (3)"
        if (profiles.TryGetValue(name, out float[] known)) return known;

        Mesh mesh = filter.sharedMesh;
        Vector3[] v = mesh.vertices;
        int[] t = mesh.triangles;
        float[] radii = new float[Mathf.CeilToInt(mesh.bounds.max.y / Band) - First];
        float[,] sides = new float[radii.Length, 8];
        for (int i = 0; i < t.Length; i++)
        {
            Vector3 a = v[t[i]], b = v[t[i % 3 == 2 ? i - 2 : i + 1]];
            for (int k = 0; k <= 12; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / 12f);
                int band = Mathf.Clamp(Mathf.FloorToInt(p.y / Band) - First, 0, radii.Length - 1);
                float reach = new Vector2(p.x, p.z).magnitude;
                radii[band] = Mathf.Max(radii[band], reach);
                int side = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f), 0.9999f) * 8f);
                sides[band, side] = Mathf.Max(sides[band, side], reach);
            }
        }
        profiles[name] = radii;
        solids[name] = Enumerable.Range(0, radii.Length).Select(b => Enumerable.Range(0, 8).Min(k => sides[b, k])).ToArray();
        return radii;
    }

    private static GameObject LoadPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(name));

    private static GameObject NewProp(string name, Transform parent) => (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(name), parent);

    private static Transform NewGroup(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static bool Ground(Vector2 p, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(p.x, 1000f, p.y), Vector3.down, out hit, 2000f, groundMask, QueryTriggerInteraction.Ignore);
    }

    private static Vector3 OnGround(Vector2 p) => Ground(p, out RaycastHit hit) ? hit.point : new Vector3(p.x, 0f, p.y);
    private static float Slope(RaycastHit hit) => Vector3.Angle(hit.normal, Vector3.up);
    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
    private static Vector2 Direction(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
    private static float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    private static float FlatDistance(Vector2 p, List<Vector3> route) => Mathf.Sqrt(SquareDistance(p, route));

    private static float SquareDistance(Vector2 p, List<Vector3> route)
    {
        float best = float.PositiveInfinity;
        for (int i = 0; i < route.Count; i++)
        {
            float x = route[i].x - p.x, z = route[i].z - p.y;
            best = Mathf.Min(best, x * x + z * z);
        }
        return best;
    }

    private static float DistanceToLine(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return Vector2.Distance(p, Vector2.Lerp(a, b, t));
    }
}
