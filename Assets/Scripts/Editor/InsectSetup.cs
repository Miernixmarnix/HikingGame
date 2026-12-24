using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the insects to the open scene and measures what they can walk on. Safe to run again: it keeps
// the amounts you chose. Run it again after moving rocks, logs, trees or things to pick up.
//
// In a scene with the night look (NightMood) it starts with fewer: ants, beetles and a few moths.
public static class InsectSetup
{
    private const string Folder = "Assets/Models/Insects";
    private const string MaterialPath = "Assets/Materials/M_Insects.mat";
    private const string PathName = "Path";

    private const float Reach = 30f;        // meters from a path; insects never live farther away
    private const float PathPiece = 5f;     // the paths are cut into squares this big
    private const float TrunkHeight = 2.6f; // only this much of a trunk is measured
    private const float ItemGap = 1.1f, StartGap = 2.5f, SummitGap = 45f;

    private static readonly string[] Rocks = { "SM_Boulder_", "SM_Rock_", "SM_Cairn_" }, Logs = { "SM_Log_", "SM_Stump_" };

    [MenuItem("Trailhead/Setup Insects")]
    public static void Setup()
    {
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        if (EditorApplication.isPlaying || trail == null || trail.route.Count == 0 || player == null)
        {
            Debug.LogError("[Insects] Stop Play mode first, and open a scene with a trail and a player.");
            return;
        }

        Insects insects = Object.FindAnyObjectByType<Insects>(FindObjectsInactive.Include);
        if (insects == null)
        {
            insects = new GameObject("Insects").AddComponent<Insects>();
            Undo.RegisterCreatedObjectUndo(insects.gameObject, "Setup Insects");
            if (Object.FindAnyObjectByType<NightMood>() != null)
            {
                (insects.ladybugs, insects.beetles, insects.antLines, insects.butterflies, insects.moths, insects.gnatClouds) = (0, 5, 2, 0, 3, 0);
            }
        }

        List<Vector3> route = trail.route.ToList();
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        if (forest != null) route.AddRange(forest.backPath);
        insects.spots = Measure(route, player.gameObject.scene.name);
        insects.material = GetMaterial(MaterialPath, "Trailhead/Insects");

        Splats splats = insects.GetComponent<Splats>();
        if (splats == null) splats = Undo.AddComponent<Splats>(insects.gameObject);
        splats.material = GetMaterial("Assets/Materials/M_Splat.mat", "Trailhead/Splat");
        EditorUtility.SetDirty(splats);

        IEnumerable<Vector3> items = Object.FindObjectsByType<ThrowableItem>().Select(i => i.transform.position).Concat(Object.FindObjectsByType<Pickup>().Select(p => p.transform.position));
        insects.quietPlaces = items.Select(p => Quiet(p, ItemGap)).Append(Quiet(player.transform.position, StartGap)).Append(Quiet(trail.route[trail.route.Count - 1], SummitGap)).ToArray();

        EditorUtility.SetDirty(insects);
        EditorSceneManager.MarkSceneDirty(insects.gameObject.scene);
        Debug.Log($"[Insects] {insects.spots.props.Length} things to walk on. Save the scene to keep them.");
    }

    [MenuItem("Trailhead/Remove Insects")]
    public static void Remove()
    {
        Insects insects = Object.FindAnyObjectByType<Insects>(FindObjectsInactive.Include);
        if (EditorApplication.isPlaying || insects == null)
        {
            Debug.LogError("[Insects] Stop Play mode first, and open a scene that has insects.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(insects.gameObject.scene);
        Undo.DestroyObjectImmediate(insects.gameObject);
        Debug.Log("[Insects] The insects are gone. Save the scene to keep it that way.");
    }

    private static Vector4 Quiet(Vector3 p, float distance) => new Vector4(p.x, p.y, p.z, distance);

    private static InsectSpots Measure(List<Vector3> route, string sceneName)
    {
        List<InsectSpots.Shape> shapes = new List<InsectSpots.Shape>();
        List<InsectSpots.Prop> props = new List<InsectSpots.Prop>();
        Dictionary<(Mesh, bool), (int shape, float top)> known = new Dictionary<(Mesh, bool), (int, float)>();
        int ground = LayerMask.NameToLayer("Ground");

        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            // Only solid things that stay in place. The land itself is measured while playing.
            if (filter == null || filter.sharedMesh == null || renderer.gameObject.layer == ground || renderer.GetComponentInParent<Rigidbody>() != null) continue;
            if (renderer.GetComponentInParent<Collider>() == null || !route.Any(p => renderer.bounds.SqrDistance(p) < Reach * Reach)) continue;

            Mesh mesh = filter.sharedMesh;
            if (renderer.name == PathName)
            {
                AddPath(mesh, renderer.transform.localToWorldMatrix, shapes, props);
                continue;
            }
            InsectSpots.Kind kind = Rocks.Any(renderer.name.StartsWith) ? InsectSpots.Kind.Rock : Logs.Any(renderer.name.StartsWith) ? InsectSpots.Kind.Log
                : WindSetup.IsTree(renderer.name) ? InsectSpots.Kind.Trunk : InsectSpots.Kind.Other;
            bool trunk = kind == InsectSpots.Kind.Trunk;
            if (BigOakSetup.IsHollow(renderer.name)) continue; // the squirrels live there, not the ants
            if (!trunk && mesh.triangles.Length > 1200) continue;

            if (!known.TryGetValue((mesh, trunk), out var shape))
            {
                Vector3[] corners = trunk ? TrunkOf(mesh, out float top) : CornersOf(mesh, out top);
                shapes.Add(new InsectSpots.Shape { corners = corners });
                known[(mesh, trunk)] = shape = (shapes.Count - 1, top);
            }
            if (shapes[shape.shape].corners.Length == 0) continue;
            Matrix4x4 place = renderer.transform.localToWorldMatrix;
            props.Add(new InsectSpots.Prop { kind = kind, shape = shape.shape, place = place, bounds = BoundsOf(shapes[shape.shape].corners, place), top = place.MultiplyPoint3x4(Vector3.up * shape.top).y });
        }

        KitPrefabBuilder.EnsureFolderExists(Folder);
        string path = $"{Folder}/InsectSpots_{sceneName}.asset";
        InsectSpots spots = AssetDatabase.LoadAssetAtPath<InsectSpots>(path);
        if (spots == null)
        {
            spots = ScriptableObject.CreateInstance<InsectSpots>();
            AssetDatabase.CreateAsset(spots, path);
        }
        spots.shapes = shapes.ToArray();
        spots.props = props.ToArray();
        EditorUtility.SetDirty(spots);
        AssetDatabase.SaveAssetIfDirty(spots);
        return spots;
    }

    private static void AddPath(Mesh mesh, Matrix4x4 place, List<InsectSpots.Shape> shapes, List<InsectSpots.Prop> props)
    {
        Vector3[] all = CornersOf(mesh, out _).Select(place.MultiplyPoint3x4).ToArray();
        var pieces = Enumerable.Range(0, all.Length / 3).GroupBy(i =>
        {
            Vector3 middle = (all[i * 3] + all[i * 3 + 1] + all[i * 3 + 2]) / 3f;
            return (Mathf.FloorToInt(middle.x / PathPiece), Mathf.FloorToInt(middle.z / PathPiece));
        });
        foreach (var piece in pieces)
        {
            Vector3[] corners = piece.SelectMany(i => new[] { all[i * 3], all[i * 3 + 1], all[i * 3 + 2] }).ToArray();
            shapes.Add(new InsectSpots.Shape { corners = corners });
            props.Add(new InsectSpots.Prop { kind = InsectSpots.Kind.Path, shape = shapes.Count - 1, place = Matrix4x4.identity, bounds = BoundsOf(corners, Matrix4x4.identity) });
        }
    }

    private static Vector3[] CornersOf(Mesh mesh, out float top)
    {
        top = mesh.bounds.max.y;
        Vector3[] vertices = mesh.vertices;
        return mesh.triangles.Select(i => vertices[i]).ToArray();
    }

    // The bark is told apart from the leaves by its color in the palette texture. 'top' is just below
    // the lowest leaves.
    private static Vector3[] TrunkOf(Mesh mesh, out float top)
    {
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.triangles;
        List<Vector3> corners = new List<Vector3>();
        top = TrunkHeight;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector2 at = uv[triangles[i]];
            Vector2Int swatch = new Vector2Int((int)(at.x * 4f), (int)(at.y * 4f));
            bool bark = swatch == new Vector2Int(3, 2) || swatch == new Vector2Int(2, 1) || swatch == new Vector2Int(3, 1);
            Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
            float low = Mathf.Min(a.y, b.y, c.y);
            if (!bark) top = Mathf.Min(top, low - 0.1f);
            else if (low < TrunkHeight) corners.AddRange(new[] { a, b, c });
        }
        return corners.ToArray();
    }

    private static Bounds BoundsOf(Vector3[] corners, Matrix4x4 place)
    {
        Bounds bounds = new Bounds(place.MultiplyPoint3x4(corners[0]), Vector3.zero);
        foreach (Vector3 corner in corners) bounds.Encapsulate(place.MultiplyPoint3x4(corner));
        return bounds;
    }

    private static Material GetMaterial(string path, string shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(shader)) { enableInstancing = true };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
