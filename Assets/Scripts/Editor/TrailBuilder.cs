using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds a walkable dirt trail with signposts from the marker objects in the scene.
// Move the markers and run "Trailhead > Build Trail" again: only the generated "Trail_Output"
// object is replaced. The markers themselves are never moved, renamed or deleted.
//
// How it works:
//   1. Find the markers and put them in order (Start, numbered markers, End).
//   2. Search for a comfortable route between them that avoids cliffs and zigzags up steep parts.
//   3. Cut the path shape out of the ground's own triangles, so it always hugs the ground.
//   4. Switch off trees/rocks standing on the path, and place signposts beside it.
//   5. Markers floating high above the ground become a hanging bridge (see TrailBridge), and the
//      last stretch after it gets invisible walls, so nobody falls off the mountain (TrailBarrier).
public static class TrailBuilder
{
    private const string OutputName = "Trail_Output";
    private const string MeshFolder = "Assets/Models/Trail";

    // Same seed + same markers = exactly the same trail.
    private const int Seed = 4711;

    // --- Route ---
    private const float Cell = 0.5f;               // size of one search square, in meters
    private const float SearchMargin = 30f;        // how far outside the markers the route may wander
    private const float SnapRadius = 1.5f;         // how far the path may miss a marker to avoid a cliff
    private const float ComfortGrade = 0.36f;      // climbs steeper than this (about 20 deg) start to zigzag
    private const float ComfortSlope = 28f;        // ground steeper than this (degrees) is avoided
    private const float Spacing = 0.8f;            // distance between points on the finished route

    // --- Path look, in meters ---
    private const float HalfWidth = 1.1f;
    private const float EdgeLift = 0.04f;          // darker outer dirt, just above the ground
    private const float CenterLift = 0.07f;        // lighter worn middle, just above the outer dirt

    // --- Signs ---
    private const float SignInterval = 40f;
    private const float MinSignGap = 16f;
    private const float BendDegrees = 65f;

    // --- Bridge ---
    // A marker hanging at least this high above the ground, in meters, means "bridge here".
    private const float BridgeMarkerHeight = 7f;

    // Props are switched off when their collider is closer than this to the middle of the path.
    private const float PropClearance = 1.35f;

    // Colors are squares in T_Palette.png (4 x 4, counted from the bottom left).
    private static readonly Vector2 LightDirt = Swatch(0, 3);
    private static readonly Vector2 DarkDirt = Swatch(2, 0);
    internal static readonly Vector2 PostWood = Swatch(3, 2);
    internal static readonly Vector2 BoardWood = Swatch(1, 3);
    private static readonly Vector2 Lettering = Swatch(3, 1);

    private static int groundMask;

    [MenuItem("Trailhead/Build Trail")]
    public static void BuildTrail()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Trail] Stop Play mode first.");
            return;
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        GameObject markerRoot = FindMarkerRoot();
        if (groundLayer < 0 || material == null || markerRoot == null)
        {
            Debug.LogError("[Trail] Needs the 'Ground' layer, the M_TrailheadWorld material and an object named 'ClaudeTrailMarkers' with markers inside.");
            return;
        }

        List<Transform> markers = OrderMarkers(markerRoot.transform);
        if (markers.Count < 2)
        {
            Debug.LogError("[Trail] Needs at least a start and an end marker.");
            return;
        }

        groundMask = 1 << groundLayer;
        RemoveTrail();
        Physics.SyncTransforms();

        // One section of path, or several with a bridge between each of them.
        List<List<Vector2>> sections = new List<List<Vector2>>();
        foreach (List<Vector2> stops in SplitAtBridges(markers))
        {
            List<Vector2> section = stops.Count < 2 ? null : FindRoute(stops);
            if (section == null)
            {
                Debug.LogError("[Trail] Every stretch of path needs at least two markers close to the ground, also before and after a bridge.");
                return;
            }
            sections.Add(section);
        }
        for (int i = 0; i + 1 < sections.Count; i++) LeadOntoBridge(sections[i], sections[i + 1][0]);

        GameObject output = new GameObject(OutputName);
        TrailOutput record = output.AddComponent<TrailOutput>();
        record.markers = markerRoot;

        BuildPath(sections, output.transform, material);
        for (int i = 0; i < sections.Count; i++)
        {
            if (i > 0) record.route.AddRange(TrailBridge.Build(OnGround(sections[i - 1].Last()), OnGround(sections[i][0]), i, output.transform, material));
            record.route.AddRange(sections[i].Select(OnGround));
        }

        foreach (List<Vector2> section in sections) DisableBlockingProps(section, record);
        int signCount = PlaceSigns(sections, output.transform, material);
        // After the signs, because those look for free space and would see the walls as obstacles.
        if (sections.Count > 1) TrailBarrier.Build(sections.Last().Select(OnGround).ToList(), OnGround(sections[sections.Count - 2].Last()), TrailBridge.DeckWidth * 0.5f, output.transform, groundMask);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(output.scene);
        LogReport(sections, markers, signCount, record.disabledProps.Count);
    }

    // A path through the given points that looks like the main trail, without signs. It doesn't switch
    // off any props. Returns the middle of the path, or null if there is no way through.
    internal static List<Vector3> BuildSidePath(List<Vector2> stops, Transform parent, Material material, string meshName)
    {
        groundMask = LayerMask.GetMask("Ground");
        List<Vector2> route = FindRoute(stops);
        if (route == null) return null;
        BuildPath(new List<List<Vector2>> { route }, parent, material, meshName);
        return route.Select(OnGround).ToList();
    }

    // Splits the markers into stretches of path on the ground. Floating markers are left out: they
    // only show where a bridge goes and at what height it lands.
    private static List<List<Vector2>> SplitAtBridges(List<Transform> markers)
    {
        List<List<Vector2>> sections = new List<List<Vector2>> { new List<Vector2>() };
        Vector3? floating = null;
        foreach (Transform marker in markers)
        {
            Vector2 p = Flat(marker.position);
            if (sections[0].Count > 0 && marker != markers.Last() && marker.position.y - HeightAt(p) >= BridgeMarkerHeight)
            {
                floating = marker.position;
                continue;
            }

            if (floating.HasValue)
            {
                Vector2 landing = FindLanding(sections.Last().Last(), floating.Value, p);
                sections.Add(new List<Vector2> { landing });
                floating = null;
            }
            sections.Last().Add(p);
        }
        return sections;
    }

    // Continues the path a little straight towards the bridge, so the player can turn onto it
    // instead of walking into the side of its posts.
    private static void LeadOntoBridge(List<Vector2> section, Vector2 landing)
    {
        Vector2 step = (landing - section.Last()).normalized * Spacing;
        for (int i = 0; i < 2 && SlopeAt(section.Last() + step) < 45f; i++) section.Add(section.Last() + step);
    }

    // Follows the bridge past its last floating marker until there is solid, level enough ground
    // near that marker's height. Without such a spot the bridge ends at the next marker.
    private static Vector2 FindLanding(Vector2 start, Vector3 lastFloating, Vector2 nextMarker)
    {
        Vector2 from = Flat(lastFloating);
        Vector2 direction = (from - start).normalized;
        for (float distance = 0f; distance < 15f; distance += 0.25f)
        {
            Vector2 edge = from + direction * distance;
            Vector2 landing = edge + direction * 1.5f;
            if (HeightAt(edge) < lastFloating.y - 3f || HeightAt(landing) < lastFloating.y - 3f) continue;
            if (SlopeAt(landing) < 36f) return landing;
        }
        return nextMarker;
    }

    // Deletes the generated trail and switches the props it had hidden back on.
    [MenuItem("Trailhead/Remove Trail")]
    public static void RemoveTrail()
    {
        foreach (TrailOutput old in Object.FindObjectsByType<TrailOutput>(FindObjectsInactive.Include))
        {
            foreach (GameObject prop in old.disabledProps)
            {
                if (prop == null) continue;
                prop.SetActive(true);

                // Also forget the change on the prefab copy, so the scene file is as it was.
                if (PrefabUtility.IsPartOfPrefabInstance(prop))
                {
                    SerializedProperty active = new SerializedObject(prop).FindProperty("m_IsActive");
                    PrefabUtility.RevertPropertyOverride(active, InteractionMode.AutomatedAction);
                }
            }

            EditorSceneManager.MarkSceneDirty(old.gameObject.scene);
            Object.DestroyImmediate(old.gameObject);
        }
    }

    // ------------------------------------------------------------------
    // Markers
    // ------------------------------------------------------------------
    private static GameObject FindMarkerRoot()
    {
        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            string name = root.name.ToLowerInvariant();
            if (name.Contains("trail") && name.Contains("marker") && root.transform.childCount > 0) return root;
        }
        return null;
    }

    // Start first, End last, everything else by the number in its name ("Marker (3)").
    private static List<Transform> OrderMarkers(Transform root)
    {
        return root.Cast<Transform>().OrderBy(t =>
        {
            string name = t.name.ToLowerInvariant();
            if (name.Contains("start")) return -1;
            if (name.Contains("end")) return int.MaxValue;
            Match number = Regex.Match(name, @"\d+");
            return number.Success ? int.Parse(number.Value) : 0;
        }).ThenBy(t => t.GetSiblingIndex()).ToList();
    }

    // ------------------------------------------------------------------
    // Route
    // ------------------------------------------------------------------

    // The 16 directions the search can step in, in order around the circle.
    private static readonly Vector2Int[] Steps =
    {
        new Vector2Int(1, 0), new Vector2Int(2, 1), new Vector2Int(1, 1), new Vector2Int(1, 2),
        new Vector2Int(0, 1), new Vector2Int(-1, 2), new Vector2Int(-1, 1), new Vector2Int(-2, 1),
        new Vector2Int(-1, 0), new Vector2Int(-2, -1), new Vector2Int(-1, -1), new Vector2Int(-1, -2),
        new Vector2Int(0, -1), new Vector2Int(1, -2), new Vector2Int(1, -1), new Vector2Int(2, -1),
    };

    private static readonly Vector2[] SquareCorners = { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) };

    private static List<Vector2> FindRoute(List<Vector2> markers)
    {
        Vector2 min = markers.Aggregate(Vector2.Min) - Vector2.one * SearchMargin;
        Vector2 max = markers.Aggregate(Vector2.Max) + Vector2.one * SearchMargin;
        int width = Mathf.CeilToInt((max.x - min.x) / Cell) + 1;
        int depth = Mathf.CeilToInt((max.y - min.y) / Cell) + 1;

        // Measure the ground once per square: its height, and how unpleasant it is to walk on.
        float[] height = new float[width * depth];
        float[] discomfort = new float[width * depth];
        for (int z = 0; z < depth; z++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 p = min + new Vector2(x, z) * Cell;
                int i = z * width + x;
                if (!Ground(p, out RaycastHit hit)) { discomfort[i] = float.PositiveInfinity; continue; }

                height[i] = hit.point.y;
                // Also feel around inside the square, so thin cliff strips can't slip through.
                float slope = Slope(hit);
                foreach (Vector2 corner in SquareCorners)
                {
                    slope = Mathf.Max(slope, SlopeAt(p + corner * Cell * 0.5f));
                }
                float penalty = Mathf.Max(0f, slope - ComfortSlope) * 0.25f + Mathf.Max(0f, slope - 36f) * 1.5f + Mathf.Max(0f, slope - 44f) * 10f;
                // Gentle random "mood" of the ground, so the route bends even on an even slope.
                penalty += Mathf.PerlinNoise(p.x * 0.14f + Seed, p.y * 0.14f + Seed) * 1.6f;
                discomfort[i] = penalty;
            }
        }

        // Prefer walking around trees and rocks over removing them.
        foreach (Collider prop in PropColliders())
        {
            Vector2 center = Flat(prop.bounds.center);
            float radius = Mathf.Max(prop.bounds.extents.x, prop.bounds.extents.z) + PropClearance;
            int reach = Mathf.CeilToInt(radius / Cell);
            Vector2Int middle = Vector2Int.RoundToInt((center - min) / Cell);
            for (int z = Mathf.Max(0, middle.y - reach); z <= Mathf.Min(depth - 1, middle.y + reach); z++)
            {
                for (int x = Mathf.Max(0, middle.x - reach); x <= Mathf.Min(width - 1, middle.x + reach); x++)
                {
                    if ((min + new Vector2(x, z) * Cell - center).magnitude < radius) discomfort[z * width + x] += 3f;
                }
            }
        }

        List<Vector2> stops = markers.Select(SnapToGentleGround).ToList();
        List<Vector2> route = new List<Vector2> { stops[0] };
        HashSet<int> fixedPoints = new HashSet<int> { 0 };
        int heading = -1; // any direction is fine at the start

        for (int leg = 0; leg + 1 < stops.Count; leg++)
        {
            Vector2Int from = Vector2Int.RoundToInt((stops[leg] - min) / Cell);
            Vector2Int to = Vector2Int.RoundToInt((stops[leg + 1] - min) / Cell);
            List<Vector2Int> cells = SearchLeg(from, to, ref heading, width, depth, height, discomfort);
            if (cells == null)
            {
                Debug.LogError($"[Trail] No route found between marker {leg} and {leg + 1}.");
                return null;
            }

            // Leave out both ends (they are the stops themselves) and space the points evenly.
            List<Vector2> points = new List<Vector2> { stops[leg] };
            for (int i = 1; i < cells.Count - 1; i++) points.Add(min + (Vector2)cells[i] * Cell);
            points.Add(stops[leg + 1]);
            route.AddRange(Resample(points, Spacing).Skip(1));
            fixedPoints.Add(route.Count - 1);
        }

        Smooth(route, fixedPoints);
        return route;
    }

    // Moves a stop off a cliff face if there is gentler ground right beside the marker.
    private static Vector2 SnapToGentleGround(Vector2 marker)
    {
        Vector2 best = marker;
        float bestScore = float.PositiveInfinity;
        for (float x = -SnapRadius; x <= SnapRadius; x += 0.25f)
        {
            for (float z = -SnapRadius; z <= SnapRadius; z += 0.25f)
            {
                Vector2 offset = new Vector2(x, z);
                if (offset.magnitude > SnapRadius || !Ground(marker + offset, out RaycastHit hit)) continue;
                float score = Mathf.Max(0f, Slope(hit) - ComfortSlope) + offset.magnitude * 2f;
                if (score < bestScore) { bestScore = score; best = marker + offset; }
            }
        }
        return best;
    }

    // A* search that also remembers which way it is walking, so turning costs something.
    // Without that, "zigzag up the hill" would become a tiny wiggle every half meter.
    private static List<Vector2Int> SearchLeg(Vector2Int from, Vector2Int to, ref int heading, int width, int depth, float[] height, float[] discomfort)
    {
        int directions = Steps.Length;
        float[] cost = new float[width * depth * directions];
        int[] cameFrom = new int[cost.Length];
        System.Array.Fill(cost, float.PositiveInfinity);
        System.Array.Fill(cameFrom, -1);
        MinHeap open = new MinHeap();

        int startCell = from.y * width + from.x;
        for (int d = 0; d < directions; d++)
        {
            if (heading >= 0 && d != heading) continue;
            cost[startCell * directions + d] = 0f;
            open.Push(0f, startCell * directions + d);
        }

        int goalCell = to.y * width + to.x;
        bool[] done = new bool[cost.Length];
        while (open.Count > 0)
        {
            int state = open.Pop();
            if (done[state]) continue;
            done[state] = true;

            int cell = state / directions;
            int direction = state % directions;
            int x = cell % width;
            int z = cell / width;

            if (cell == goalCell)
            {
                heading = direction;
                List<Vector2Int> cells = new List<Vector2Int>();
                for (int s = state; s >= 0; s = cameFrom[s]) cells.Add(new Vector2Int(s / directions % width, s / directions / width));
                cells.Reverse();
                return cells;
            }

            for (int next = 0; next < directions; next++)
            {
                int nx = x + Steps[next].x;
                int nz = z + Steps[next].y;
                if (nx < 0 || nz < 0 || nx >= width || nz >= depth) continue;

                int nextCell = nz * width + nx;
                if (float.IsInfinity(discomfort[nextCell])) continue;

                float length = Steps[next].magnitude * Cell;
                float grade = Mathf.Abs(height[nextCell] - height[cell]) / length;
                float gradeCost = grade / ComfortGrade;
                int turn = Mathf.Abs(next - direction);
                turn = Mathf.Min(turn, directions - turn);

                float total = cost[state]
                    + length * (1f + gradeCost * gradeCost + (discomfort[cell] + discomfort[nextCell]) * 0.5f)
                    + turn * turn * 0.12f;

                int nextState = nextCell * directions + next;
                if (total >= cost[nextState]) continue;
                cost[nextState] = total;
                cameFrom[nextState] = state;
                open.Push(total + new Vector2(nx - to.x, nz - to.y).magnitude * Cell, nextState);
            }
        }
        return null;
    }

    // Rounds off the search's hard corners and adds small irregular bends, but refuses any move
    // that would push the path onto steeper ground. Points at the markers stay where they are.
    private static void Smooth(List<Vector2> route, HashSet<int> fixedPoints)
    {
        AvoidSteepPatches(route, fixedPoints);

        for (int pass = 0; pass < 10; pass++)
        {
            for (int i = 1; i < route.Count - 1; i++)
            {
                if (fixedPoints.Contains(i)) continue;
                TryMove(route, i, Vector2.Lerp(route[i], (route[i - 1] + route[i + 1]) * 0.5f, 0.6f));
            }
        }

        for (int i = 1; i < route.Count - 1; i++)
        {
            if (fixedPoints.Contains(i)) continue;
            float wander = (Mathf.PerlinNoise(i * 0.31f, Seed * 0.37f) - 0.5f) * 1.3f;
            TryMove(route, i, route[i] + Side(route, i) * wander);
        }

        for (int i = 1; i < route.Count - 1; i++)
        {
            if (!fixedPoints.Contains(i)) TryMove(route, i, Vector2.Lerp(route[i], (route[i - 1] + route[i + 1]) * 0.5f, 0.5f));
        }

        AvoidSteepPatches(route, fixedPoints);
    }

    // Shuffles points that still touch a steep patch sideways onto gentler ground nearby.
    private static void AvoidSteepPatches(List<Vector2> route, HashSet<int> fixedPoints)
    {
        for (int pass = 0; pass < 12; pass++)
        {
            for (int i = 1; i < route.Count - 1; i++)
            {
                if (fixedPoints.Contains(i)) continue;
                Vector2 origin = route[i];
                float best = SteepestAround(route, i, origin);
                if (best < 34f) continue;

                for (int d = 0; d < 16; d++)
                {
                    Vector2 target = origin + (Vector2)Steps[d % 8 * 2] * (d < 8 ? 0.2f : 0.45f);
                    // Keep the points spread out, so the path can't fold up on itself.
                    float before = Vector2.Distance(route[i - 1], target);
                    float after = Vector2.Distance(target, route[i + 1]);
                    if (Mathf.Min(before, after) < Spacing * 0.5f || Mathf.Max(before, after) > Spacing * 2f) continue;
                    if (Vector2.Dot(target - route[i - 1], route[i + 1] - target) < 0f) continue;

                    float steepest = SteepestAround(route, i, target);
                    if (steepest < best - 0.5f) { best = steepest; route[i] = target; }
                }
            }
        }
    }

    // Steepest ground touched if point i were at 'position'.
    private static float SteepestAround(List<Vector2> route, int i, Vector2 position)
    {
        return Mathf.Max(SteepestBetween(route[i - 1], position), SteepestBetween(position, route[i + 1]));
    }

    private static void TryMove(List<Vector2> route, int i, Vector2 target)
    {
        if (SteepestAround(route, i, target) <= Mathf.Max(SteepestAround(route, i, route[i]), ComfortSlope)) route[i] = target;
    }

    // Steepest ground on the line a-b. With bodyWidth on, cliffs within the player's own width
    // count too: a gap can be flat in the middle and still be too narrow to squeeze through.
    private static float SteepestBetween(Vector2 a, Vector2 b, bool bodyWidth = true)
    {
        float steepest = 0f;
        for (int i = 0; i <= 6; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / 6f);
            steepest = Mathf.Max(steepest, SlopeAt(p));
            if (!bodyWidth) continue;
            foreach (Vector2 corner in SquareCorners)
            {
                float nearby = SlopeAt(p + corner * 0.3f);
                if (nearby > 55f) steepest = Mathf.Max(steepest, nearby - 8f);
            }
        }
        return steepest;
    }

    // ------------------------------------------------------------------
    // Path mesh
    // ------------------------------------------------------------------
    private static void BuildPath(List<List<Vector2>> sections, Transform parent, Material material, string meshName = "TrailPath")
    {
        System.Random random = new System.Random(Seed);

        // Two layers: a wide dark strip with a narrower light one on top. Each layer has its own
        // height and color, so where the trail overlaps itself in a hairpin nothing can flicker.
        FlatMesh edge = new FlatMesh();
        FlatMesh center = new FlatMesh();
        FlatMesh walkable = new FlatMesh();
        foreach (List<Vector2> route in sections)
        {
            List<Vector3[]> ground = GroundTriangles(route);
            AddStrip(edge, walkable, ground, route, HalfWidth, 0.22f, EdgeLift, DarkDirt, random);
            AddStrip(center, null, ground, route, HalfWidth * 0.62f, 0.2f, CenterLift, LightDirt, random);
        }
        edge.Append(center);

        GameObject path = NewMeshObject("Path", parent, SaveMesh(edge, meshName), material);
        path.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Only the walking surface is solid. It stays off the Ground layer, so scattering and
        // rebuilding the trail keep measuring the real ground.
        path.AddComponent<MeshCollider>().sharedMesh = SaveMesh(walkable, meshName + "Collider");
        path.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Soil;
    }

    private static void AddStrip(FlatMesh mesh, FlatMesh walkable, List<Vector3[]> ground, List<Vector2> route, float halfWidth, float roughness, float lift, Vector2 color, System.Random random)
    {
        int count = route.Count;
        Vector2[] left = new Vector2[count];
        Vector2[] right = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            // Slow changes in width plus a jagged random edge, tapering at both ends.
            float taper = Mathf.Lerp(0.45f, 1f, Mathf.Min(i, count - 1 - i) / 2f);
            float slow = 1f + (Mathf.PerlinNoise(i * 0.17f, Seed * 0.11f + halfWidth) - 0.5f) * 0.5f;
            Vector2 side = Side(route, i);
            left[i] = route[i] + side * (halfWidth * slow + Jitter(random, roughness)) * taper;
            right[i] = route[i] - side * (halfWidth * slow + Jitter(random, roughness)) * taper;
        }

        for (int i = 0; i + 1 < count; i++)
        {
            bool first = i == 0;
            bool last = i + 2 == count;
            // The true/false flags say which sides are the outside of the path.
            CutFromGround(mesh, walkable, ground, new[] { left[i], left[i + 1], right[i + 1] }, new[] { true, last, false }, lift, color);
            CutFromGround(mesh, walkable, ground, new[] { left[i], right[i + 1], right[i] }, new[] { false, true, first }, lift, color);
        }
    }

    // Adds the part of the ground that lies inside a flat (top view) triangle. The result has
    // exactly the ground's own shape, so it can neither float above it nor sink into it.
    private static void CutFromGround(FlatMesh mesh, FlatMesh walkable, List<Vector3[]> ground, Vector2[] shape, bool[] outside, float lift, Vector2 color)
    {
        if (Cross(shape[1] - shape[0], shape[2] - shape[0]) < 0f)
        {
            shape = new[] { shape[0], shape[2], shape[1] };
            outside = new[] { outside[2], outside[1], outside[0] };
        }

        Vector2 min = Vector2.Min(shape[0], Vector2.Min(shape[1], shape[2]));
        Vector2 max = Vector2.Max(shape[0], Vector2.Max(shape[1], shape[2]));
        Vector3 up = Vector3.up * lift;

        foreach (Vector3[] triangle in ground)
        {
            if (Mathf.Max(triangle[0].x, triangle[1].x, triangle[2].x) < min.x || Mathf.Min(triangle[0].x, triangle[1].x, triangle[2].x) > max.x) continue;
            if (Mathf.Max(triangle[0].z, triangle[1].z, triangle[2].z) < min.y || Mathf.Min(triangle[0].z, triangle[1].z, triangle[2].z) > max.y) continue;

            List<Vector3> piece = new List<Vector3>(triangle);
            for (int e = 0; e < 3 && piece.Count > 0; e++) piece = KeepInside(piece, shape[e], shape[(e + 1) % 3]);
            if (piece.Count < 3) continue;

            Vector3 middle = piece.Aggregate(Vector3.zero, (sum, p) => sum + p) / piece.Count;
            // Skip ground hidden under other ground (the plain runs on below the mountain).
            if (!Ground(Flat(middle), out RaycastHit top) || top.point.y > middle.y + 0.05f) continue;

            Vector3[] lifted = piece.Select(p => p + up).ToArray();
            mesh.AddPolygon(lifted, Vector3.up, color);
            walkable?.AddPolygon(lifted, Vector3.up, color);

            // Close the outer rim down into the ground, so you can't see underneath it.
            for (int e = 0; e < 3; e++)
            {
                if (!outside[e]) continue;
                Vector2 a = shape[e];
                Vector2 along = (shape[(e + 1) % 3] - a).normalized;
                for (int p = 0; p < piece.Count; p++)
                {
                    Vector3 p0 = piece[p];
                    Vector3 p1 = piece[(p + 1) % piece.Count];
                    if (Mathf.Abs(Cross(along, Flat(p0) - a)) > 0.001f || Mathf.Abs(Cross(along, Flat(p1) - a)) > 0.001f) continue;
                    if ((p1 - p0).sqrMagnitude < 0.0001f) continue;
                    Vector3 down = Vector3.down * 0.1f;
                    mesh.AddPolygon(new[] { p0 + up, p1 + up, p1 + down, p0 + down }, new Vector3(along.y, 0f, -along.x), color);
                }
            }
        }
    }

    // Cuts a polygon along the line a-b (top view) and keeps the part on its left.
    private static List<Vector3> KeepInside(List<Vector3> polygon, Vector2 a, Vector2 b)
    {
        List<Vector3> kept = new List<Vector3>();
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector3 p = polygon[i];
            Vector3 q = polygon[(i + 1) % polygon.Count];
            float dp = Cross(b - a, Flat(p) - a);
            float dq = Cross(b - a, Flat(q) - a);
            if (dp >= 0f) kept.Add(p);
            if (dp >= 0f != dq >= 0f) kept.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
        }
        return kept;
    }

    private static List<Vector3[]> GroundTriangles(List<Vector2> route)
    {
        Vector2 min = route.Aggregate(Vector2.Min) - Vector2.one * 5f;
        Vector2 max = route.Aggregate(Vector2.Max) + Vector2.one * 5f;
        List<Vector3[]> result = new List<Vector3[]>();

        foreach (MeshCollider collider in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Exclude))
        {
            if ((groundMask & (1 << collider.gameObject.layer)) == 0 || collider.sharedMesh == null) continue;

            Vector3[] vertices = collider.sharedMesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = collider.transform.TransformPoint(vertices[i]);

            int[] indices = collider.sharedMesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                if (Mathf.Max(a.x, b.x, c.x) < min.x || Mathf.Min(a.x, b.x, c.x) > max.x) continue;
                if (Mathf.Max(a.z, b.z, c.z) < min.y || Mathf.Min(a.z, b.z, c.z) > max.y) continue;
                // Keep only triangles with some area seen from above.
                if (Mathf.Abs(Cross(Flat(b) - Flat(a), Flat(c) - Flat(a))) < 0.0001f) continue;
                if (route.Any(p => DistanceToTriangleBox(p, a, b, c) < HalfWidth * 2f + Spacing)) result.Add(new[] { a, b, c });
            }
        }
        return result;
    }

    private static float DistanceToTriangleBox(Vector2 p, Vector3 a, Vector3 b, Vector3 c)
    {
        float x = Mathf.Max(Mathf.Min(a.x, b.x, c.x) - p.x, 0f, p.x - Mathf.Max(a.x, b.x, c.x));
        float z = Mathf.Max(Mathf.Min(a.z, b.z, c.z) - p.y, 0f, p.y - Mathf.Max(a.z, b.z, c.z));
        return Mathf.Sqrt(x * x + z * z);
    }

    // ------------------------------------------------------------------
    // Props in the way
    // ------------------------------------------------------------------
    private static IEnumerable<Collider> PropColliders()
    {
        return Object.FindObjectsByType<NatureScatterer>(FindObjectsInactive.Exclude)
            .SelectMany(s => s.GetComponentsInChildren<Collider>().Concat(s.container != null ? s.container.GetComponentsInChildren<Collider>() : new Collider[0]))
            .Distinct();
    }

    private static void DisableBlockingProps(List<Vector2> route, TrailOutput record)
    {
        foreach (Collider prop in PropColliders().ToList())
        {
            if (!route.Any(p => Blocks(prop, p))) continue;
            GameObject go = PrefabUtility.GetNearestPrefabInstanceRoot(prop.gameObject);
            if (go == null) go = prop.gameObject;
            if (record.disabledProps.Contains(go)) continue;
            record.disabledProps.Add(go);
            go.SetActive(false);
        }

        // Anything else solid on the path is Marnix's own work: only point it out.
        HashSet<Collider> reported = new HashSet<Collider>();
        foreach (Vector2 p in route)
        {
            if (!Ground(p, out RaycastHit hit)) continue;
            foreach (Collider other in Physics.OverlapSphere(hit.point + Vector3.up * 1.2f, 0.8f, ~groundMask, QueryTriggerInteraction.Ignore))
            {
                if (other.transform.IsChildOf(record.transform) || other.transform.IsChildOf(record.markers.transform) || other.GetComponentInParent<NatureScatterer>() != null) continue;
                if (reported.Add(other)) Debug.LogWarning($"[Trail] '{other.name}' stands on the path and was left alone.", other);
            }
        }
    }

    private static bool Blocks(Collider prop, Vector2 p)
    {
        if (!Ground(p, out RaycastHit hit)) return false;
        Bounds bounds = prop.bounds;
        Vector3 feet = hit.point;
        // Compare at a height both share, so only the sideways distance counts.
        feet.y = Mathf.Clamp(feet.y + 1f, bounds.min.y, bounds.max.y);
        if (Mathf.Abs(feet.y - hit.point.y - 1f) > 1.5f) return false;
        return Vector3.Distance(prop.ClosestPoint(feet), feet) < PropClearance;
    }

    // ------------------------------------------------------------------
    // Signs
    // ------------------------------------------------------------------
    private static int PlaceSigns(List<List<Vector2>> sections, Transform parent, Material material)
    {
        Mesh post = SaveMesh(MakePost(), "SignPost");
        Mesh arrow = SaveMesh(MakeBoard(0.95f, 0.26f, true, null), "SignArrow");
        Mesh trail = SaveMesh(MakeBoard(1.25f, 0.34f, true, "TRAIL"), "SignTrail");
        Mesh end = SaveMesh(MakeBoard(1.5f, 0.34f, false, "TRAIL END"), "SignEnd");
        PhysicsMaterial slippery = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(KitPrefabBuilder.PropPhysicsMaterialPath);

        Transform signs = new GameObject("Signs").transform;
        signs.SetParent(parent, false);
        System.Random random = new System.Random(Seed + 1);
        int count = 0;
        foreach (List<Vector2> route in sections)
        {
            count = PlaceSectionSigns(route, route == sections[0], route == sections.Last(), count, signs, random, material, slippery, post, arrow, trail, end);
        }
        return count;
    }

    private static int PlaceSectionSigns(List<Vector2> route, bool isFirstSection, bool isLastSection, int count, Transform signs, System.Random random,
        Material material, PhysicsMaterial slippery, Mesh post, Mesh arrow, Mesh trail, Mesh end)
    {
        int last = route.Count - 1;

        // Start and end, then the sharpest bends, then whatever is needed to fill long gaps.
        // Right after a bridge there is no sign: the path is the only way to go there.
        List<int> places = new List<int> { last - 1 };
        if (isFirstSection) places.Insert(0, 1);
        int gap = Mathf.RoundToInt(MinSignGap / Spacing);
        foreach (int i in Enumerable.Range(0, route.Count).Where(i => BendAt(route, i) > BendDegrees).OrderByDescending(i => BendAt(route, i)))
        {
            if (places.All(p => Mathf.Abs(p - i) >= gap)) places.Add(i);
        }
        places.Sort();
        for (int i = places.Count - 2; i >= 0; i--)
        {
            int from = places[i];
            int length = places[i + 1] - from;
            int pieces = Mathf.CeilToInt(length * Spacing / SignInterval);
            for (int k = pieces - 1; k > 0; k--) places.Insert(i + 1, from + length * k / pieces);
        }

        foreach (int place in places)
        {
            bool isEnd = isLastSection && place == last - 1;
            if (!FindSignSpot(route, place, out Vector3 foot, out int at))
            {
                Debug.LogWarning($"[Trail] No room for a sign near {route[place]}.");
                continue;
            }

            Mesh board = isEnd ? end : isFirstSection && place == 1 ? trail : arrow;
            float boardWidth = board.bounds.size.x;
            Transform sign = new GameObject($"Sign ({++count})").transform;
            sign.SetParent(signs, false);
            sign.position = foot;
            // The whole sign leans a little, as if it has stood there for years.
            sign.rotation = Quaternion.Euler(Jitter(random, 2.5f), 0f, Jitter(random, 2.5f));

            GameObject postObject = NewMeshObject("Post", sign, post, material);
            AddBox(postObject, slippery);

            // The arrow follows the trail's next bend, but is always turned enough for someone
            // walking towards it to see its face instead of its thin edge.
            Vector2 walking = at < 2 ? route[4] - route[0] : route[at] - route[Mathf.Max(0, at - 5)];
            Vector3 forward = Unflat(walking.normalized);
            float bend = Vector3.SignedAngle(forward, Unflat(route[Mathf.Min(last, at + 7)] - route[at]), Vector3.up);
            float towardsPath = Mathf.Sign(Vector3.SignedAngle(forward, Unflat(route[at] - Flat(foot)), Vector3.up));
            float turnSide = Mathf.Abs(bend) > 10f ? Mathf.Sign(bend) : towardsPath;
            // Pointing away from the path needs a wider angle to stay readable from the path.
            float angle = turnSide * Mathf.Clamp(Mathf.Abs(bend), turnSide == towardsPath ? 40f : 60f, 140f);
            if (isEnd) angle = towardsPath * 80f;
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;

            // Tip the arrow up a little where the trail climbs.
            float climb = HeightAt(route[Mathf.Min(last, at + 7)]) - HeightAt(route[at]);
            if (!isEnd) direction = (direction + Vector3.up * Mathf.Clamp(climb / (7f * Spacing), -0.25f, 0.25f)).normalized;
            Vector3 face = Vector3.Cross(direction, Vector3.up).normalized;
            // Lined up with the board, so no corner of the post sticks out through the lettering.
            postObject.transform.localRotation = Quaternion.LookRotation(face);

            GameObject boardObject = NewMeshObject("Board", sign, board, material);
            boardObject.transform.localPosition = Vector3.up * 1.32f + new Vector3(direction.x, 0f, direction.z) * (isEnd ? 0f : boardWidth * 0.12f);
            boardObject.transform.localRotation = Quaternion.LookRotation(face, Vector3.Cross(face, direction)) * Quaternion.Euler(0f, 0f, Jitter(random, 2f));
            AddBox(boardObject, slippery);
        }
        return count;
    }

    // How sharply the trail turns around a point, in degrees, measured over a few meters.
    private static float BendAt(List<Vector2> route, int i)
    {
        const int reach = 5;
        if (i < reach || i >= route.Count - reach) return 0f;
        return Vector2.Angle(route[i] - route[i - reach], route[i + reach] - route[i]);
    }

    // Looks for a free, not too steep spot beside the path: outside of the bend first, then the
    // other side, then a little further along.
    private static bool FindSignSpot(List<Vector2> route, int place, out Vector3 foot, out int at)
    {
        int reach = Mathf.Min(5, Mathf.Min(place, route.Count - 1 - place));
        float turn = reach > 0 ? Cross(route[place] - route[place - reach], route[place + reach] - route[place]) : 0f;
        float outer = turn > 0f ? -1f : 1f;

        foreach (float maxSlope in new[] { 32f, 45f })
        {
            foreach (int shift in new[] { 0, 1, -1, 2, -2, 3, -3, 4, -4 })
            {
                at = place + shift;
                if (at < 0 || at >= route.Count) continue;
                foreach (float side in new[] { outer, -outer })
                {
                    foreach (float distance in new[] { 1.9f, 2.3f })
                    {
                        Vector2 spot = route[at] + Side(route, at) * side * distance;
                        if (!Ground(spot, out RaycastHit hit) || Slope(hit) > maxSlope) continue;
                        if (Mathf.Abs(hit.point.y - HeightAt(route[at])) > 1.2f) continue;
                        if (route.Any(p => Vector2.Distance(p, spot) < 1.75f)) continue;
                        if (Physics.CheckSphere(hit.point + Vector3.up * 1.3f, 0.7f, ~groundMask, QueryTriggerInteraction.Ignore)) continue;
                        foot = hit.point;
                        return true;
                    }
                }
            }
        }

        foot = default;
        at = place;
        return false;
    }

    // A slightly tapered square post. It reaches below its own origin, so it stays planted on slopes.
    private static FlatMesh MakePost()
    {
        FlatMesh mesh = new FlatMesh();
        Vector3[] bottom = { new Vector3(-0.075f, -0.35f, -0.075f), new Vector3(0.075f, -0.35f, -0.075f), new Vector3(0.075f, -0.35f, 0.075f), new Vector3(-0.075f, -0.35f, 0.075f) };
        Vector3[] top = bottom.Select(p => new Vector3(p.x * 0.75f, 1.62f + p.x * 0.5f, p.z * 0.75f)).ToArray();
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            mesh.AddPolygon(new[] { bottom[i], bottom[j], top[j], top[i] }, bottom[i] + bottom[j] + Vector3.up * 0.7f, PostWood);
        }
        mesh.AddPolygon(top, Vector3.up, BoardWood);
        return mesh;
    }

    // A flat wooden board along X. An arrow board points towards +X.
    private static FlatMesh MakeBoard(float length, float tall, bool pointed, string text)
    {
        const float half = 0.035f; // half the board's thickness
        const float gap = 0.08f;   // clears the post, which the board is nailed around
        float depth = half + gap * 0.5f;
        float x = length * 0.5f;
        float y = tall * 0.5f;

        // Corners are a little uneven on purpose, so it looks hand-sawn.
        List<Vector2> outline = new List<Vector2> { new Vector2(-x, -y * 0.94f), new Vector2(pointed ? x - tall * 0.7f : x * 0.98f, -y) };
        if (pointed) outline.Add(new Vector2(x, 0.01f));
        outline.Add(new Vector2(pointed ? x - tall * 0.62f : x, y * 0.96f));
        outline.Add(new Vector2(-x * 0.97f, y));

        FlatMesh mesh = new FlatMesh();
        Vector3 z = Vector3.forward * depth;
        mesh.AddPolygon(outline.Select(p => (Vector3)p + z).ToArray(), Vector3.forward, BoardWood);
        mesh.AddPolygon(outline.Select(p => (Vector3)p - z).ToArray(), Vector3.back, BoardWood);
        for (int i = 0; i < outline.Count; i++)
        {
            Vector3 a = outline[i];
            Vector3 b = outline[(i + 1) % outline.Count];
            mesh.AddPolygon(new[] { a + z, b + z, b - z, a - z }, new Vector3(b.y - a.y, a.x - b.x, 0f), PostWood);
        }

        if (text == null) return mesh;
        float room = length - (pointed ? tall * 0.75f : 0f);
        float middle = pointed ? -tall * 0.33f : 0f;
        float pixel = Mathf.Min(tall * 0.6f / 5f, room * 0.86f / (text.Length * 4 - 1));
        AddText(mesh, text, middle, pixel, depth + 0.004f, 1f);
        AddText(mesh, text, middle, pixel, depth + 0.004f, -1f);
        return mesh;
    }

    // Blocky 3 x 5 letters, so no font is needed and it suits the low-poly look.
    private static readonly Dictionary<char, string[]> Letters = new Dictionary<char, string[]>
    {
        ['T'] = new[] { "###", ".#.", ".#.", ".#.", ".#." },
        ['R'] = new[] { "##.", "#.#", "##.", "#.#", "#.#" },
        ['A'] = new[] { ".#.", "#.#", "###", "#.#", "#.#" },
        ['I'] = new[] { "###", ".#.", ".#.", ".#.", "###" },
        ['L'] = new[] { "#..", "#..", "#..", "#..", "###" },
        ['E'] = new[] { "###", "#..", "##.", "#..", "###" },
        ['N'] = new[] { "##.", "#.#", "#.#", "#.#", "#.#" },
        ['D'] = new[] { "##.", "#.#", "#.#", "#.#", "##." },
        [' '] = new[] { "...", "...", "...", "...", "..." },
    };

    // facing: 1 = the board's +Z side, -1 = its -Z side. Each reads left to right for its viewer.
    private static void AddText(FlatMesh mesh, string text, float middle, float pixel, float depth, float facing)
    {
        float width = (text.Length * 4 - 1) * pixel;
        for (int c = 0; c < text.Length; c++)
        {
            for (int row = 0; row < 5; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    if (Letters[text[c]][row][column] != '#') continue;
                    float x0 = (c * 4 + column) * pixel - width * 0.5f;
                    float y0 = (2.5f - row) * pixel;
                    Vector3 Corner(float dx, float dy) => new Vector3(middle - (x0 + dx) * facing, y0 - dy, depth * facing);
                    mesh.AddPolygon(new[] { Corner(0, 0), Corner(pixel, 0), Corner(pixel, pixel), Corner(0, pixel) }, Vector3.forward * facing, Lettering);
                }
            }
        }
    }

    private static void AddBox(GameObject go, PhysicsMaterial material)
    {
        go.AddComponent<BoxCollider>().sharedMaterial = material; // sizes itself to the mesh
    }

    // ------------------------------------------------------------------
    // Report
    // ------------------------------------------------------------------
    private static void LogReport(List<List<Vector2>> sections, List<Transform> markers, int signCount, int propCount)
    {
        float length = 0f, steepest = 0f, steepestClimb = 0f;
        List<string> steep = new List<string>();
        foreach (List<Vector2> route in sections)
        {
            for (int i = 0; i + 1 < route.Count; i++)
            {
                float flat = Vector2.Distance(route[i], route[i + 1]);
                float slope = SteepestBetween(route[i], route[i + 1], false);
                length += flat;
                steepest = Mathf.Max(steepest, slope);
                steepestClimb = Mathf.Max(steepestClimb, Mathf.Atan2(Mathf.Abs(HeightAt(route[i + 1]) - HeightAt(route[i])), flat) * Mathf.Rad2Deg);
                if (slope > 40f) steep.Add($"({route[i].x:F0}, {route[i].y:F0}) {slope:F0} deg");
            }
        }

        string steepSpots = string.Join(", ", steep);
        string misses = string.Join(", ", markers.Select(m => $"{m.name} {sections.Min(route => DistanceToRoute(route, Flat(m.position))):F1}m"));
        Debug.Log($"[Trail] Built {length:F0}m of trail, {sections.Count - 1} bridge(s), {signCount} signs, {propCount} props switched off. " +
                  $"Steepest ground underfoot {steepest:F0} deg, steepest climb along the path {steepestClimb:F0} deg. Spots over 40 deg (x, z): {(steepSpots == "" ? "none" : steepSpots)}.\n" +
                  $"Sideways distance from each marker to the path: {misses}");
    }

    private static float DistanceToRoute(List<Vector2> route, Vector2 p)
    {
        float best = float.PositiveInfinity;
        for (int i = 0; i + 1 < route.Count; i++)
        {
            Vector2 ab = route[i + 1] - route[i];
            float t = Mathf.Clamp01(Vector2.Dot(p - route[i], ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
            best = Mathf.Min(best, Vector2.Distance(p, route[i] + ab * t));
        }
        return best;
    }

    // ------------------------------------------------------------------
    // Small helpers
    // ------------------------------------------------------------------
    private static bool Ground(Vector2 p, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(p.x, 1000f, p.y), Vector3.down, out hit, 2000f, groundMask, QueryTriggerInteraction.Ignore);
    }

    private static float HeightAt(Vector2 p) => Ground(p, out RaycastHit hit) ? hit.point.y : 0f;
    private static float SlopeAt(Vector2 p) => Ground(p, out RaycastHit hit) ? Slope(hit) : 90f;
    private static float Slope(RaycastHit hit) => Vector3.Angle(hit.normal, Vector3.up);
    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
    private static Vector3 OnGround(Vector2 p) => new Vector3(p.x, HeightAt(p), p.y);
    private static Vector3 Unflat(Vector2 p) => new Vector3(p.x, 0f, p.y);
    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    private static float Jitter(System.Random random, float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;
    internal static Vector2 Swatch(int column, int row) => new Vector2((column + 0.5f) / 4f, (row + 0.5f) / 4f);

    // Direction pointing to the left of the path, seen from above.
    private static Vector2 Side(List<Vector2> route, int i)
    {
        Vector2 along = (route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)]).normalized;
        return new Vector2(-along.y, along.x);
    }

    private static List<Vector2> Resample(List<Vector2> points, float spacing)
    {
        float total = 0f;
        for (int i = 0; i + 1 < points.Count; i++) total += Vector2.Distance(points[i], points[i + 1]);
        int pieces = Mathf.Max(1, Mathf.RoundToInt(total / spacing));

        List<Vector2> result = new List<Vector2>();
        int segment = 0;
        float passed = 0f;
        for (int k = 0; k <= pieces; k++)
        {
            float target = total * k / pieces;
            float size = Vector2.Distance(points[segment], points[segment + 1]);
            while (passed + size < target && segment + 2 < points.Count)
            {
                passed += size;
                segment++;
                size = Vector2.Distance(points[segment], points[segment + 1]);
            }
            result.Add(Vector2.Lerp(points[segment], points[segment + 1], size > 0f ? (target - passed) / size : 1f));
        }
        return result;
    }

    internal static GameObject NewMeshObject(string name, Transform parent, Mesh mesh, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    // Writes into the existing asset when there is one, so re-running never piles up files.
    internal static Mesh SaveMesh(FlatMesh source, string name)
    {
        KitPrefabBuilder.EnsureFolderExists(MeshFolder);
        string path = $"{MeshFolder}/{name}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        source.WriteTo(mesh);
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // Collects flat-shaded polygons: every face gets its own corners and a single color.
    internal class FlatMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        // Corners in either order; the face is turned to look towards 'outward'.
        public void AddPolygon(Vector3[] corners, Vector3 outward, Vector2 color)
        {
            Vector3 normal = Vector3.zero;
            for (int i = 1; i + 1 < corners.Length; i++) normal += Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
            if (normal.magnitude < 0.00002f) return; // too small to see
            bool flip = Vector3.Dot(normal, outward) < 0f;
            normal = flip ? -normal.normalized : normal.normalized;

            int start = vertices.Count;
            foreach (Vector3 corner in corners)
            {
                vertices.Add(corner);
                normals.Add(normal);
                uvs.Add(color);
            }
            for (int i = 1; i + 1 < corners.Length; i++)
            {
                triangles.Add(start);
                triangles.Add(start + (flip ? i + 1 : i));
                triangles.Add(start + (flip ? i : i + 1));
            }
        }

        public void Append(FlatMesh other)
        {
            int start = vertices.Count;
            vertices.AddRange(other.vertices);
            normals.AddRange(other.normals);
            uvs.AddRange(other.uvs);
            triangles.AddRange(other.triangles.Select(i => i + start));
        }

        public void WriteTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }

    // Always hands back the entry with the lowest priority number first.
    private class MinHeap
    {
        private readonly List<(float priority, int item)> entries = new List<(float, int)>();
        public int Count => entries.Count;

        public void Push(float priority, int item)
        {
            entries.Add((priority, item));
            int i = entries.Count - 1;
            while (i > 0 && entries[i].priority < entries[(i - 1) / 2].priority)
            {
                (entries[i], entries[(i - 1) / 2]) = (entries[(i - 1) / 2], entries[i]);
                i = (i - 1) / 2;
            }
        }

        public int Pop()
        {
            int item = entries[0].item;
            entries[0] = entries[entries.Count - 1];
            entries.RemoveAt(entries.Count - 1);
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= entries.Count) return item;
                if (child + 1 < entries.Count && entries[child + 1].priority < entries[child].priority) child++;
                if (entries[i].priority <= entries[child].priority) return item;
                (entries[i], entries[child]) = (entries[child], entries[i]);
                i = child;
            }
        }
    }
}
