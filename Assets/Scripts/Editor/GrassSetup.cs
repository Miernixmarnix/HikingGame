using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Grows grass on the green parts of the terrain near the trail, the back path and the start. Safe to
// run again: it replaces the old grass, and keeps the settings on the Grass and Wind objects. Run it
// again after moving the trail or big rocks.
//
// None grows on the paths, on rock or snow, on steep ground, under rocks and logs, or around the
// start and the things to pick up.
public static class GrassSetup
{
    private const string FieldFolder = "Assets/Models/Grass";
    private const string MaterialPath = "Assets/Materials/M_Grass.mat";
    private const string PalettePath = "Assets/Textures/T_Palette.png";

    private const int Seed = 21;
    private const float CellSize = 8f;
    private const float Spacing = 0.44f;          // meters between tufts where the grass is thickest
    private const float ThickWithin = 16f;        // meters from a path
    private const float ThinAt = 46f;             // the grass gets thinner up to here, and then ends
    private const float MinUp = 0.78f;            // steeper ground stays bare
    private const float PropGap = 0.35f;          // meters around a path, rock or log
    private const float StartGap = 3f;
    private const float WayGap = 0.9f;            // a trodden line through the grass, from the start to the trail
    private const float ItemGap = 1.3f, ItemLow = 3f; // bare, and up to where it stays low

    // Columns and rows of the palette texture that are green ground.
    private static readonly Vector2Int[] Green = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(3, 0) };

    [MenuItem("Trailhead/Grow Grass")]
    public static void Grow()
    {
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        int ground = LayerMask.NameToLayer("Ground");
        if (EditorApplication.isPlaying || trail == null || player == null || ground < 0)
        {
            Debug.LogError("[Grass] Stop Play mode first, and open a scene with a trail, a player and the 'Ground' layer.");
            return;
        }

        List<Vector2> paths = trail.route.Select(Flat).ToList();
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        if (forest != null) paths.AddRange(forest.backPath.Select(Flat));
        Vector2 start = Flat(player.transform.position);
        paths.Add(start);
        Vector2 trailStart = paths[0];
        BigOaks big = Object.FindAnyObjectByType<BigOaks>();
        List<Vector2> oaks = big == null ? new List<Vector2>() : big.transform.Cast<Transform>().Select(t => Flat(t.position)).ToList();
        List<Vector2> items = Object.FindObjectsByType<ThrowableItem>().Where(i => i.GetComponent<HangingCone>() == null).Select(i => Flat(i.transform.position))
            .Concat(Object.FindObjectsByType<Pickup>().Select(p => Flat(p.transform.position))).ToList();

        Color32[] palette = ReadPalette();
        System.Random random = new System.Random(Seed);
        SortedDictionary<(int, int), List<(Vector3 p, Vector3 n, Color32 c)>> cells = new SortedDictionary<(int, int), List<(Vector3, Vector3, Color32)>>();
        Physics.SyncTransforms();

        Vector2 min = paths.Aggregate(Vector2.Min) - Vector2.one * ThinAt, max = paths.Aggregate(Vector2.Max) + Vector2.one * ThinAt;
        for (float x = min.x; x < max.x; x += Spacing)
        {
            for (float z = min.y; z < max.y; z += Spacing)
            {
                Vector2 spot = new Vector2(x + (float)random.NextDouble() * Spacing, z + (float)random.NextDouble() * Spacing);
                double luck = random.NextDouble();
                float away = Nearest(spot, paths);
                if (luck > Mathf.InverseLerp(ThinAt, ThickWithin, away)) continue;

                // Bare patches here and there look more natural than a lawn.
                float patch = Mathf.PerlinNoise(spot.x * 0.13f + 50f, spot.y * 0.13f + 80f);
                if (patch < 0.24f || (spot - start).magnitude < StartGap) continue;
                if (DistanceToLine(spot, start, trailStart) < WayGap * Mathf.Lerp(0.6f, 1.4f, Mathf.PerlinNoise(spot.x * 0.45f, spot.y * 0.45f))) continue;
                float shade = Shade(spot, oaks);
                if (luck > Mathf.Lerp(0.4f, 1f, shade)) continue;
                float toItem = Nearest(spot, items);
                if (toItem < ItemGap) continue;

                if (!FindGround(spot, ground, out RaycastHit hit) || hit.normal.y < MinUp) continue;
                Vector2Int swatch = new Vector2Int(Mathf.Clamp((int)(hit.textureCoord.x * 4f), 0, 3), Mathf.Clamp((int)(hit.textureCoord.y * 4f), 0, 3));
                if (!Green.Contains(swatch)) continue;
                if (!IsClear(spot, ground)) continue;

                float size = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.24f, 0.55f, patch)) * Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(ItemGap, ItemLow, toItem)) * Mathf.Lerp(0.45f, 1f, shade);
                Color32 color = palette[swatch.y * 4 + swatch.x];
                color.a = (byte)(size * 255f);
                (int, int) key = (Mathf.FloorToInt(spot.x / CellSize), Mathf.FloorToInt(spot.y / CellSize));
                if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new List<(Vector3, Vector3, Color32)>();
                cell.Add((hit.point, hit.normal, color));
            }
        }

        GrassField field = Save(cells.Values.ToList(), player.gameObject.scene.name);
        Grass grass = Object.FindAnyObjectByType<Grass>(FindObjectsInactive.Include);
        if (grass == null)
        {
            grass = new GameObject("Grass").AddComponent<Grass>();
            Undo.RegisterCreatedObjectUndo(grass.gameObject, "Grow Grass");
        }
        grass.enabled = false;
        grass.field = field;
        grass.material = GetMaterial();
        grass.enabled = true;
        AddWind();
        EditorSceneManager.MarkSceneDirty(grass.gameObject.scene);
        Debug.Log($"[Grass] {field.positions.Length} tufts in {field.cells.Length} pieces. Save the scene to keep them.");
    }

    [MenuItem("Trailhead/Remove Grass")]
    public static void Remove()
    {
        Grass grass = Object.FindAnyObjectByType<Grass>(FindObjectsInactive.Include);
        if (EditorApplication.isPlaying || grass == null)
        {
            Debug.LogError("[Grass] Stop Play mode first, and open a scene that has grass.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(grass.gameObject.scene);
        Undo.DestroyObjectImmediate(grass.gameObject);
        Debug.Log("[Grass] The grass is gone. Save the scene to keep it that way.");
    }

    internal static void AddWind()
    {
        if (Object.FindAnyObjectByType<Wind>(FindObjectsInactive.Include) != null) return;
        Undo.RegisterCreatedObjectUndo(new GameObject("Wind").AddComponent<Wind>().gameObject, "Add Wind");
    }

    // Under a big oak the grass is short and thin, so the squirrels can be seen. 1 = normal grass.
    private static float Shade(Vector2 spot, List<Vector2> oaks) => oaks.Count == 0 ? 1f : Mathf.InverseLerp(3.5f, 8.5f, oaks.Min(o => Vector2.Distance(o, spot)));

    private static float DistanceToLine(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return Vector2.Distance(p, Vector2.Lerp(a, b, t));
    }

    // The first thing below the sky that can be seen has to be the ground. Invisible walls don't count.
    private static bool FindGround(Vector2 spot, int ground, out RaycastHit result)
    {
        result = default;
        float highest = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(spot.x, 300f, spot.y), Vector3.down, 600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.point.y < highest) continue;
            if (hit.collider.gameObject.layer != ground && hit.collider.GetComponentInChildren<Renderer>() == null) continue;
            highest = hit.point.y;
            result = hit;
        }
        return result.collider != null && result.collider.gameObject.layer == ground;
    }

    private static bool IsClear(Vector2 spot, int ground)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 side = new Vector2(i == 0 ? 1 : i == 1 ? -1 : 0, i == 2 ? 1 : i == 3 ? -1 : 0) * PropGap;
            if (!FindGround(spot + side, ground, out _)) return false;
        }
        return true;
    }

    private static GrassField Save(List<List<(Vector3 p, Vector3 n, Color32 c)>> cells, string sceneName)
    {
        KitPrefabBuilder.EnsureFolderExists(FieldFolder);
        string path = $"{FieldFolder}/Grass_{sceneName}.asset";
        GrassField field = AssetDatabase.LoadAssetAtPath<GrassField>(path);
        if (field == null)
        {
            field = ScriptableObject.CreateInstance<GrassField>();
            AssetDatabase.CreateAsset(field, path);
        }

        field.positions = cells.SelectMany(c => c.Select(t => t.p)).ToArray();
        field.normals = cells.SelectMany(c => c.Select(t => t.n)).ToArray();
        field.colors = cells.SelectMany(c => c.Select(t => t.c)).ToArray();
        field.cells = new GrassField.Cell[cells.Count];
        for (int i = 0, first = 0; i < cells.Count; first += cells[i].Count, i++)
        {
            Bounds bounds = new Bounds(cells[i][0].p, Vector3.zero);
            foreach (var tuft in cells[i]) bounds.Encapsulate(tuft.p);
            field.cells[i] = new GrassField.Cell { first = first, count = cells[i].Count, bounds = bounds };
        }
        EditorUtility.SetDirty(field);
        AssetDatabase.SaveAssetIfDirty(field);
        return field;
    }

    private static Material GetMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Trailhead/Grass"));
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    // Bottom row first, like texture coordinates.
    private static Color32[] ReadPalette()
    {
        Texture2D file = new Texture2D(2, 2);
        file.LoadImage(System.IO.File.ReadAllBytes(PalettePath));
        Color32[] colors = new Color32[16];
        for (int i = 0; i < 16; i++) colors[i] = file.GetPixel((i % 4 * 2 + 1) * file.width / 8, (i / 4 * 2 + 1) * file.height / 8);
        Object.DestroyImmediate(file);
        return colors;
    }

    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    private static float Nearest(Vector2 spot, List<Vector2> places)
    {
        float nearest = float.PositiveInfinity;
        foreach (Vector2 place in places) nearest = Mathf.Min(nearest, (place - spot).sqrMagnitude);
        return Mathf.Sqrt(nearest);
    }
}
