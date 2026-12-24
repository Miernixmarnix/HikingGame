using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Breaks the big flat faces of the mountain into smaller ones, about as large as those of the trees
// and rocks, but only where the player walks past: beside the middle and upper trail, around the
// hanging bridge and at the summit. The ground under the path, the bridge, signs and props keeps its
// exact height, and so does the shape of the mountain as a whole. A few rocks lie beside the trail too.
//
// The mesh from Mountain.fbx is never changed: this makes a new one, and Trailhead > Use Original
// Mountain switches back. Safe to run again, always with the same result. Run it in both scenes, and
// afterwards Fix Clipping Props, Grow Grass and Setup Insects.
public static class MountainDetail
{
    private const string MountainName = "Mountain", RocksName = "MountainRocks", ModelPath = "Assets/Models/Mountain.fbx", Folder = "Assets/Models/Terrain";
    private const int Seed = 77;

    // --- Where. Counted in points of the trail, which are about 0.8 m apart ---
    private const int FromPoint = 70, FullFromPoint = 115; // the lower trail stays as it is
    private const float FullWithin = 9f, EndsAt = 34f;     // meters from the trail

    // --- How ---
    private const float SmallestFace = 1.8f, LargestFace = 4.2f; // length of the edges, close to the trail and at the border
    private const float Relief = 0.65f;                    // meters up or down at most
    private const float PathFlat = 1.9f, PathFull = 4.2f;   // meters from the middle of the path: untouched, and full relief
    private const float PropFlat = 0.35f, PropFull = 1.8f; // the same around everything that stands on the ground

    private const int RockCount = 34;

    [MenuItem("Trailhead/Add Mountain Detail")]
    public static void Add()
    {
        MeshFilter filter = FindMountain();
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        Mesh original = LoadOriginal();
        if (EditorApplication.isPlaying || filter == null || trail == null || original == null)
        {
            Debug.LogError($"[Mountain] Stop Play mode first, and open a scene with '{MountainName}' and the trail. Also needs {ModelPath}.");
            return;
        }

        RemoveRocks();
        Mesh detailed = new Detailer(original, filter.transform, trail.route, PropAreas(filter)).Build();
        detailed.name = "Mountain_" + filter.gameObject.scene.name;
        detailed = Save(detailed);
        Use(filter, detailed);
        int rocks = PlaceRocks(trail.route, filter);
        EditorSceneManager.MarkSceneDirty(filter.gameObject.scene);
        Debug.Log($"[Mountain] {original.triangles.Length / 3} faces became {detailed.triangles.Length / 3}, with {rocks} rocks beside the trail. Now run Trailhead > Fix Clipping Props, Grow Grass and Setup Insects, and save the scene.");
    }

    [MenuItem("Trailhead/Use Original Mountain")]
    public static void UseOriginal()
    {
        MeshFilter filter = FindMountain();
        Mesh original = LoadOriginal();
        if (EditorApplication.isPlaying || filter == null || original == null)
        {
            Debug.LogError($"[Mountain] Stop Play mode first, and open a scene with '{MountainName}'.");
            return;
        }
        RemoveRocks();
        Use(filter, original);
        EditorSceneManager.MarkSceneDirty(filter.gameObject.scene);
        Debug.Log("[Mountain] This is the original mountain again. Run Trailhead > Grow Grass and Setup Insects, and save the scene.");
    }

    private static MeshFilter FindMountain()
    {
        GameObject go = GameObject.Find(MountainName);
        return go != null ? go.GetComponent<MeshFilter>() : null;
    }

    private static Mesh LoadOriginal() => AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().OrderByDescending(m => m.vertexCount).FirstOrDefault();

    private static void Use(MeshFilter filter, Mesh mesh)
    {
        Undo.RecordObject(filter, "Change Mountain");
        filter.sharedMesh = mesh;
        MeshCollider collider = filter.GetComponent<MeshCollider>();
        Undo.RecordObject(collider, "Change Mountain");
        collider.sharedMesh = null;
        collider.sharedMesh = mesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        Physics.SyncTransforms();
    }

    // Overwrites the old mesh in place, so nothing that uses it loses it.
    private static Mesh Save(Mesh mesh)
    {
        string path = $"{Folder}/{mesh.name}.asset";
        MeshFile file = AssetDatabase.LoadAssetAtPath<MeshFile>(path);
        if (file == null || file.mesh == null)
        {
            file = ScriptableObject.CreateInstance<MeshFile>();
            AssetDatabase.CreateAsset(file, path);
            file.mesh = mesh;
            AssetDatabase.AddObjectToAsset(mesh, file);
        }
        else
        {
            EditorUtility.CopySerialized(mesh, file.mesh);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(file.mesh);
        }
        EditorUtility.SetDirty(file);
        AssetDatabase.SaveAssetIfDirty(file);
        return file.mesh;
    }

    // The ground around everything that stands on the mountain, seen from above.
    private static List<Bounds> PropAreas(MeshFilter mountain)
    {
        int ground = LayerMask.NameToLayer("Ground");
        return Object.FindObjectsByType<MeshRenderer>()
            .Where(r => r.gameObject.layer != ground && r.name != "Path" && r.GetComponent<DistantScenery>() == null && r.bounds.size.x < 25f && r.bounds.size.z < 25f)
            .Where(r => !r.transform.root.name.StartsWith("Bridge") || r.bounds.size.x < 3f)
            .Select(r => r.bounds).Concat(Object.FindObjectsByType<Rigidbody>().Select(b => new Bounds(b.position, Vector3.one))).ToList();
    }

    // ------------------------------------------------------------------
    // Rocks
    // ------------------------------------------------------------------
    private static void RemoveRocks()
    {
        GameObject old = GameObject.Find(RocksName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        Physics.SyncTransforms();
    }

    private static int PlaceRocks(List<Vector3> route, MeshFilter mountain)
    {
        System.Random random = new System.Random(Seed);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        (string name, float min, float max)[] models = { ("SM_Rock_A", 0.7f, 1.5f), ("SM_Rock_B", 0.7f, 1.5f), ("SM_Rock_A", 0.5f, 1f), ("SM_Boulder_A", 0.45f, 0.95f), ("SM_Boulder_B", 0.45f, 0.85f), ("SM_Boulder_C", 0.45f, 0.9f) };
        List<Bounds> taken = PropAreas(mountain);
        Transform group = new GameObject(RocksName).transform;
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Add Mountain Detail");
        Collider ground = mountain.GetComponent<Collider>();

        int placed = 0;
        for (int tries = 0; tries < 4000 && placed < RockCount; tries++)
        {
            // Spread evenly along the way, a bit closer together the higher it gets.
            Vector3 beside = route[(int)Mathf.Lerp(FullFromPoint, route.Count - 14, Mathf.Sqrt((placed + (float)random.NextDouble()) / RockCount))];
            var model = models[random.Next(models.Length)];
            float angle = Range(0f, 360f), away = Range(3.2f, 10f), size = Range(model.min, model.max);
            Vector3 p = beside + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * away;
            if (!ground.Raycast(new Ray(new Vector3(p.x, 400f, p.z), Vector3.down), out RaycastHit hit, 800f)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > 42f || Mathf.Abs(hit.point.y - beside.y) > 6f) continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(model.name));
            Vector3 extents = prefab.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.extents * size;
            float reach = new Vector2(extents.x, extents.z).magnitude;
            if (route.Any(r => Flat(r - hit.point).magnitude < reach + 1.9f)) continue;
            Bounds room = new Bounds(hit.point, new Vector3(reach * 2f + 0.8f, 6f, reach * 2f + 0.8f));
            if (taken.Any(room.Intersects)) continue;

            GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            rock.transform.localScale = Vector3.one * size;
            rock.transform.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, hit.normal), 0.8f) * Quaternion.Euler(0f, Range(0f, 360f), 0f);
            // Deep enough that no side hangs in the air on a slope.
            rock.transform.position = hit.point - hit.normal * (0.12f + extents.y * 0.22f);
            GameObjectUtility.SetStaticEditorFlags(rock, StaticEditorFlags.BatchingStatic);
            taken.Add(room);
            placed++;
        }
        Physics.SyncTransforms();
        return placed;
    }

    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    // ------------------------------------------------------------------
    // The mesh
    // ------------------------------------------------------------------
    private class Detailer
    {
        private struct Face
        {
            public int a, b, c;       // corners in 'points'
            public Vector2 uv;        // one color of the palette
            public int source;        // the face of the original mesh, or -1 once it was cut
        }

        private readonly Mesh original;
        private readonly Transform place;
        private readonly List<Vector3> route;
        private readonly List<Bounds> props;
        private readonly List<Vector3> points = new List<Vector3>(); // in world space
        private int originalPoints;
        private List<Face> faces = new List<Face>();

        public Detailer(Mesh original, Transform place, List<Vector3> route, List<Bounds> props)
        {
            this.original = original;
            this.place = place;
            this.route = route;
            this.props = props;
        }

        public Mesh Build()
        {
            Read();
            for (int pass = 0; pass < 4; pass++) if (!Cut(pass)) break;
            Roughen();
            return Write();
        }

        // Corners at the same place become one, so an edge is the same edge for both of its faces.
        private void Read()
        {
            Vector3[] vertices = original.vertices;
            Vector2[] uv = original.uv;
            int[] triangles = original.triangles;
            Dictionary<Vector3Int, int> known = new Dictionary<Vector3Int, int>();
            int[] index = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 2000f);
                if (!known.TryGetValue(key, out index[i]))
                {
                    known[key] = index[i] = points.Count;
                    points.Add(place.TransformPoint(vertices[i]));
                }
            }
            originalPoints = points.Count;
            for (int i = 0; i < triangles.Length; i += 3) faces.Add(new Face { a = index[triangles[i]], b = index[triangles[i + 1]], c = index[triangles[i + 2]], uv = uv[triangles[i]], source = i / 3 });
        }

        // Cuts every edge that is too long for its distance from the trail. Whether an edge is cut
        // depends on that edge alone, so the faces on both sides agree and no cracks can appear.
        private bool Cut(int pass)
        {
            Dictionary<(int, int), int> middles = new Dictionary<(int, int), int>(); // -1 = not cut
            int Middle(int a, int b)
            {
                (int, int) key = a < b ? (a, b) : (b, a);
                if (middles.TryGetValue(key, out int known)) return known;
                Vector3 p = points[key.Item1], q = points[key.Item2], m = (p + q) / 2f;
                float luck = Luck(m, pass), close = Closeness(m);
                float longest = Mathf.Lerp(LargestFace, SmallestFace, close) * Mathf.Lerp(0.95f, 1.6f, luck);
                if (close <= 0f || (q - p).magnitude < longest) return middles[key] = -1;
                points.Add(Vector3.Lerp(p, q, Mathf.Lerp(0.38f, 0.62f, Luck(m, pass + 10))));
                return middles[key] = points.Count - 1;
            }

            List<Face> result = new List<Face>();
            void Add(Face from, int a, int b, int c) => result.Add(new Face { a = a, b = b, c = c, uv = from.uv, source = -1 });
            foreach (Face face in faces)
            {
                int a = face.a, b = face.b, c = face.c, ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                int cuts = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                if (cuts == 0) result.Add(face);
                else if (cuts == 3)
                {
                    Add(face, a, ab, ca);
                    Add(face, ab, b, bc);
                    Add(face, ca, bc, c);
                    Add(face, ab, bc, ca);
                }
                else
                {
                    // Turned so that ab is cut, and with two cuts bc is the other one.
                    for (int turn = 0; turn < 3 && !(ab >= 0 && (cuts == 1 || bc >= 0)); turn++) (a, b, c, ab, bc, ca) = (b, c, a, bc, ca, ab);
                    if (cuts == 1)
                    {
                        Add(face, a, ab, c);
                        Add(face, ab, b, c);
                    }
                    else
                    {
                        Add(face, ab, b, bc);
                        if ((points[ab] - points[c]).sqrMagnitude < (points[bc] - points[a]).sqrMagnitude)
                        {
                            Add(face, a, ab, c);
                            Add(face, ab, bc, c);
                        }
                        else
                        {
                            Add(face, a, ab, bc);
                            Add(face, a, bc, c);
                        }
                    }
                }
            }
            bool changed = result.Count > faces.Count;
            faces = result;
            return changed;
        }

        // Moves the new corners a little up, down and sideways. The original corners stay, so the
        // mountain keeps its shape.
        private void Roughen()
        {
            Vector3[] normals = new Vector3[points.Count];
            float[] shortest = Enumerable.Repeat(float.PositiveInfinity, points.Count).ToArray();
            foreach (Face f in faces)
            {
                Vector3 normal = Vector3.Cross(points[f.b] - points[f.a], points[f.c] - points[f.a]);
                foreach ((int p, int q) in new[] { (f.a, f.b), (f.b, f.c), (f.c, f.a) })
                {
                    normals[p] += normal;
                    float length = (points[p] - points[q]).magnitude;
                    shortest[p] = Mathf.Min(shortest[p], length);
                    shortest[q] = Mathf.Min(shortest[q], length);
                }
            }

            for (int i = originalPoints; i < points.Count; i++)
            {
                Vector3 p = points[i], normal = normals[i].normalized;
                float room = Room(p) * Mathf.Clamp01(Closeness(p) * 3f);
                if (room <= 0f) continue;
                // Slow waves for ledges and dents, and luck for loose corners. Gentler on level ground.
                float wave = (Mathf.PerlinNoise(p.x * 0.23f + p.y * 0.31f + 40f, p.z * 0.23f - p.y * 0.17f + 90f) - 0.5f) * 2f;
                float height = (wave * 0.7f + (Luck(p, 20) - 0.5f) * 1.1f) * Relief * Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.95f, 0.75f, normal.y));
                height = Mathf.Clamp(height, -shortest[i] * 0.4f, shortest[i] * 0.4f);
                Vector3 sideways = Vector3.ProjectOnPlane(new Vector3(Luck(p, 21) - 0.5f, Luck(p, 22) - 0.5f, Luck(p, 23) - 0.5f), normal) * (shortest[i] * 0.35f);
                points[i] = p + (normal * height + sideways) * room;
            }
        }

        private Mesh Write()
        {
            Vector3[] oldVertices = original.vertices, oldNormals = original.normals;
            Vector2[] oldUv = original.uv;
            int[] oldTriangles = original.triangles;
            List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> triangles = new List<int>();
            Dictionary<int, int> kept = new Dictionary<int, int>();

            foreach (Face face in faces)
            {
                if (face.source >= 0)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int old = oldTriangles[face.source * 3 + k];
                        if (!kept.TryGetValue(old, out int index))
                        {
                            kept[old] = index = vertices.Count;
                            vertices.Add(oldVertices[old]);
                            normals.Add(oldNormals[old]);
                            uv.Add(oldUv[old]);
                        }
                        triangles.Add(index);
                    }
                    continue;
                }

                Vector3 a = place.InverseTransformPoint(points[face.a]), b = place.InverseTransformPoint(points[face.b]), c = place.InverseTransformPoint(points[face.c]);
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                Vector2 color = Shade(face.uv, (points[face.a] + points[face.b] + points[face.c]) / 3f);
                foreach (Vector3 corner in new[] { a, b, c })
                {
                    triangles.Add(vertices.Count);
                    vertices.Add(corner);
                    normals.Add(normal);
                    uv.Add(color);
                }
            }

            Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Here and there a patch of small faces gets the other shade of the same rock or the same green.
        private Vector2 Shade(Vector2 uv, Vector3 middle)
        {
            float patch = Mathf.PerlinNoise(middle.x * 0.11f + middle.y * 0.16f + 7f, middle.z * 0.11f + middle.y * 0.09f + 3f);
            if (patch < 0.66f || Luck(middle, 30) > 0.7f || Closeness(middle) < 0.2f || Room(middle) < 0.5f) return uv;
            Vector2Int swatch = new Vector2Int((int)(uv.x * 4f), (int)(uv.y * 4f));
            if (swatch == new Vector2Int(0, 1)) return uv + new Vector2(0.25f, 0f);  // light rock to dark rock
            if (swatch == new Vector2Int(1, 1)) return uv - new Vector2(0.25f, 0f);
            if (swatch == new Vector2Int(0, 0)) return uv + new Vector2(0.75f, 0f);  // the two light greens
            if (swatch == new Vector2Int(3, 0)) return uv - new Vector2(0.75f, 0f);
            return uv;
        }

        // 1 = right beside the trail, 0 = too far away to change anything.
        private float Closeness(Vector3 p)
        {
            float best = 0f;
            for (int i = FromPoint; i < route.Count; i++)
            {
                float x = route[i].x - p.x, z = route[i].z - p.z, square = x * x + z * z;
                if (square > EndsAt * EndsAt) continue;
                float near = Mathf.InverseLerp(EndsAt, FullWithin, Mathf.Sqrt(square)) * Mathf.InverseLerp(FromPoint, FullFromPoint, i);
                if (near > best) best = near;
            }
            return best;
        }

        // 0 = on the path or at the foot of something, 1 = free to change.
        private float Room(Vector3 p)
        {
            float path = float.PositiveInfinity;
            foreach (Vector3 r in route)
            {
                // Rock high above or far below the path is out of reach of the player's feet.
                float x = r.x - p.x, z = r.z - p.z, high = Mathf.Max(Mathf.Abs(p.y - r.y) - 1.5f, 0f);
                path = Mathf.Min(path, x * x + z * z + high * high);
            }
            float room = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathFlat, PathFull, Mathf.Sqrt(path)));
            if (room <= 0f) return 0f;
            foreach (Bounds b in props)
            {
                float x = Mathf.Max(Mathf.Abs(p.x - b.center.x) - b.extents.x, 0f), z = Mathf.Max(Mathf.Abs(p.z - b.center.z) - b.extents.z, 0f);
                if (x > PropFull || z > PropFull || p.y < b.min.y - 4f || p.y > b.max.y + 4f) continue;
                room = Mathf.Min(room, Mathf.InverseLerp(PropFlat, PropFull, Mathf.Sqrt(x * x + z * z)));
            }
            return room;
        }

        // A number from 0 to 1 that is always the same at the same place.
        private static float Luck(Vector3 p, int salt)
        {
            unchecked
            {
                uint h = (uint)(Mathf.RoundToInt(p.x * 50f) * 73856093 ^ Mathf.RoundToInt(p.y * 50f) * 19349663 ^ Mathf.RoundToInt(p.z * 50f) * 83492791 ^ (salt + 1) * 374761393);
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
