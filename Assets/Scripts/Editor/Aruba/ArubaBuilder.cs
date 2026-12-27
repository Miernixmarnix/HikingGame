using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Kind = ArubaPlants.Kind;
using Object = UnityEngine.Object;
using Paint = ArubaLayout.Paint;

// What the parking lot and the trail behind it are built with: the models, the plants, the moving grass and the
// invisible walls. ArubaSetup and ArubaTrailSetup decide what stands where.
internal abstract partial class ArubaBuilder
{
    protected struct Placed
    {
        public Kind kind;
        public int mesh;
        public Vector2 at;
        public float turn, size, fromWalking;
    }

    protected System.Random random;
    protected readonly List<Mesh> meshes = new List<Mesh>();
    protected readonly List<Placed> plants = new List<Placed>();
    protected readonly Dictionary<Kind, (int first, int count)> kinds = new Dictionary<Kind, (int, int)>();
    protected Material world, trees, small, stiff, soil;
    protected readonly Dictionary<int, Mesh> woods = new Dictionary<int, Mesh>(); // the bark and the cactus skin, for the marks of the knife
    protected readonly List<(Vector2 at, float room)> keepFree = new List<(Vector2, float)>(); // nothing grows here
    protected PlantField file;
    protected Transform root, groundParts;
    private readonly Dictionary<Vector2Int, List<(Vector2 at, float room)>> squares = new Dictionary<Vector2Int, List<(Vector2, float)>>();

    protected float R(float min, float max) => min + (max - min) * (float)random.NextDouble();

    // ---- What differs per place ----

    protected abstract float WindTo { get; }
    protected abstract float FromWalking(Vector2 p);
    protected abstract float HeightAt(Vector2 p);
    // Plants of one piece are drawn together.
    protected virtual (int, int) PieceOf(Placed plant) => (Mathf.FloorToInt(plant.at.x / 20f), Mathf.FloorToInt(plant.at.y / 20f));
    // Where nothing tall may grow.
    protected virtual bool InTheView(Vector2 at) => false;
    // Up to here from where the player walks they move in the wind.
    protected virtual float TreesSwayWithin => 13f;
    protected virtual float ShrubsSwayWithin => 6f;
    // Stones and roots lie flat on a slope. Plants stand straight up.
    protected virtual Quaternion Lean(Placed plant) => Quaternion.identity;
    protected virtual bool CanBeTouched(Placed plant) => plant.fromWalking < 4f;

    // ---- Models ----

    protected void MakeMaterials(ArubaLayout look)
    {
        Texture2D picture = LowPoly.SavePicture(look.CompleteColors());
        world = MakeMaterial("M_ArubaWorld", "M_TrailheadWorld", picture);
        trees = MakeMaterial("M_ArubaTrees", "M_TrailheadTrees", picture);
        small = MakeMaterial("M_ArubaPlants", "M_TrailheadPlants", picture);
        soil = ArubaGrain.GroundMaterial(picture);
        // The trees of Aruba are half as tall as those in the forest, and still move as far.
        trees.SetFloat("_LowTree", 1f);
        trees.EnableKeyword("_LOW_TREE");
        stiff = MakeMaterial("M_ArubaCactus", "M_TrailheadTrees", picture);
        stiff.SetFloat("_Stiff", 1f);
        stiff.EnableKeyword("_STIFF");
        foreach (Material material in new[] { trees, small, stiff })
        {
            material.SetFloat("_Merged", 1f);
            material.EnableKeyword("_MERGED");
        }
    }

    protected static Material MakeMaterial(string name, string like, Texture2D picture)
    {
        string path = $"Assets/Materials/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{like}.mat"));
        material.SetTexture("_BaseMap", picture);
        material.SetTexture("_MainTex", picture);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    protected void StartFile(string modelPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(modelPath));
        AssetDatabase.Refresh();
        file = AssetDatabase.LoadAssetAtPath<PlantField>(modelPath);
        if (file == null)
        {
            file = ScriptableObject.CreateInstance<PlantField>();
            AssetDatabase.CreateAsset(file, modelPath);
        }
        foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(modelPath)) if (part is Mesh) Object.DestroyImmediate(part, true);
    }

    protected Mesh Keep(LowPoly shape, string name)
    {
        Mesh mesh = shape.ToMesh(name);
        AssetDatabase.AddObjectToAsset(mesh, file);
        return mesh;
    }

    protected GameObject Show(LowPoly shape, string name, Transform parent, bool solid = false)
    {
        GameObject shown = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        shown.transform.SetParent(parent, false);
        shown.GetComponent<MeshFilter>().sharedMesh = Keep(shape, name);
        shown.GetComponent<MeshRenderer>().sharedMaterial = world;
        if (solid) shown.AddComponent<MeshCollider>().sharedMesh = shown.GetComponent<MeshFilter>().sharedMesh;
        return shown;
    }

    // A piece of the ground. Without 'keep' it is only there to put things on, and not in the file.
    protected GameObject ShowLand(LandMesh land, int part, string name, SurfaceType.Surface surface, bool keep)
    {
        Mesh mesh = land.Make(part, name);
        GameObject shown = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
        shown.transform.SetParent(groundParts, false);
        if (keep)
        {
            AssetDatabase.AddObjectToAsset(mesh, file);
            shown.AddComponent<MeshFilter>().sharedMesh = mesh;
            shown.AddComponent<MeshRenderer>().sharedMaterial = soil;
        }
        shown.AddComponent<MeshCollider>().sharedMesh = mesh;
        shown.AddComponent<SurfaceType>().surface = surface;
        return shown;
    }

    // Onto the ground model itself, which is a little different from the smooth height because it has flat faces.
    protected Vector3 Drop(Vector2 p, float above = 0f)
    {
        Vector3 from = new Vector3(p.x, 200f, p.y);
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 400f).OrderBy(h => h.distance)) if (hit.transform.IsChildOf(groundParts)) return hit.point + Vector3.up * above;
        return new Vector3(p.x, HeightAt(p) + above, p.y);
    }

    // ---- Plants ----

    protected void MakePlantMeshes(int seed, IEnumerable<(Kind kind, int variants)> wanted)
    {
        ArubaPlants maker = new ArubaPlants(seed);
        foreach ((Kind kind, int variants) in wanted)
        {
            kinds[kind] = (meshes.Count, variants);
            for (int i = 0; i < variants; i++)
            {
                LowPoly shape = maker.Make(kind, i);
                if (HasWood(kind)) woods[meshes.Count] = Keep(shape.Only(Wood, 3f), $"{kind} {i + 1} Wood");
                meshes.Add(Keep(shape, $"{kind} {i + 1}"));
            }
        }
    }

    protected static float Room(Kind kind)
    {
        switch (kind)
        {
            case Kind.Kwihi: return 3.3f;
            case Kind.Divi: return 4.2f;
            case Kind.Leafy: return 3.2f;
            case Kind.Bare: return 2.4f;
            case Kind.Shrub: case Kind.DryShrub: return 1.5f;
            case Kind.RoundBush: return 3f;
            case Kind.Column: return 1.5f;
            case Kind.PricklyPear: return 1.35f;
            case Kind.SmallPear: return 0.75f;
            case Kind.Boulder: return 1.5f;
            case Kind.Arch: return 3f;
            case Kind.Snag: return 1.6f;
            default: return 0.7f;
        }
    }

    protected bool Place(Kind kind, Vector2 at, float size = 0f, float turn = -1f, int variant = -1, bool force = false)
    {
        if (size <= 0f) size = R(0.82f, 1.22f);
        if (InTheView(at) && (kind <= Kind.Bare || kind == Kind.RoundBush || kind == Kind.Column)) (kind, size, variant) = (Kind.Shrub, R(0.8f, 1.15f), random.Next(1, 3));
        if (keepFree.Any(f => (f.at - at).sqrMagnitude < f.room * f.room)) return false;
        float room = Room(kind) * size;
        Vector2Int square = Vector2Int.FloorToInt(at / 5f);
        if (!force)
        {
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (squares.TryGetValue(square + new Vector2Int(x, y), out var near) && near.Any(n => (n.at - at).sqrMagnitude < (n.room + room) * (n.room + room) * 0.25f)) return false;
                }
            }
        }
        if (!squares.TryGetValue(square, out var own)) squares[square] = own = new List<(Vector2, float)>();
        own.Add((at, room));
        (int first, int count) = kinds[kind];
        if (turn < 0f) turn = kind == Kind.Divi ? WindTo + R(-12f, 12f) : R(0f, 360f);
        plants.Add(new Placed { kind = kind, mesh = first + (variant < 0 ? random.Next(count) : variant), at = at, size = size, turn = turn, fromWalking = FromWalking(at) });
        return true;
    }

    // A dark gap in the leaves at the end of a path, with trees and shrubs around it.
    protected void PlantTheGap(Vector2 end, Vector2 inward)
    {
        Vector2 across = new Vector2(-inward.y, inward.x);
        Vector2 At(float forward, float aside) => end + inward * forward + across * aside;
        Place(Kind.Gap, end, 1f, Mathf.Repeat(Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg, 360f), 0, true);
        Place(Kind.Leafy, At(2.6f, 2.7f), 1f, 100f, 2, true);
        Place(Kind.Leafy, At(2.9f, -2.7f), 1.05f, 300f, 1, true);
        Place(Kind.Leafy, At(5.6f, 0.4f), 1.15f, 60f, 2, true);
        foreach ((float forward, float aside, float size) in new[] { (0.7f, 2f, 1f), (0.6f, -2f, 0.95f), (1.6f, 2.6f, 1.1f), (1.7f, -2.7f, 1.1f) }) Place(Kind.Shrub, At(forward, aside), size, -1f, random.Next(1, 4), true);
    }

    private static readonly Paint[] Wood = { Paint.Bark, Paint.BarkGrey, Paint.BarkDark, Paint.BarkPale, Paint.CactusLight, Paint.Cactus, Paint.CactusDark, Paint.PadLight, Paint.Pad, Paint.PadDark, Paint.PadYellow };

    // What the knife can cut.
    private static bool HasWood(Kind kind) => kind <= Kind.Bare || kind == Kind.RoundBush || IsStiff(kind) || kind == Kind.Arch;
    private static bool IsStiff(Kind kind) => kind == Kind.Column || kind == Kind.PricklyPear || kind == Kind.Snag || kind == Kind.Bare;

    protected static bool Sways(Kind kind) => kind <= Kind.RoundBush && kind != Kind.Bare || kind == Kind.Arch || kind == Kind.Gap;

    protected void ShowPlants()
    {
        Transform solid = new GameObject("Solid Plants").transform;
        solid.SetParent(root, false);

        Dictionary<(int, int, int), List<PlantField.Plant>> pieces = new Dictionary<(int, int, int), List<PlantField.Plant>>();
        foreach (Placed plant in plants)
        {
            Vector3 at = Drop(plant.at);
            bool isTree = plant.kind == Kind.Kwihi || plant.kind == Kind.Divi || plant.kind == Kind.Leafy || plant.kind == Kind.RoundBush || plant.kind == Kind.Arch || plant.kind == Kind.Gap;
            Quaternion turn = Lean(plant) * Quaternion.Euler(0f, plant.turn, 0f);
            bool solidHere = CanBeTouched(plant);
            PlantField.Look moves = solidHere && IsStiff(plant.kind) ? PlantField.Look.Stiff : !Sways(plant.kind) || plant.fromWalking >= (isTree ? TreesSwayWithin : ShrubsSwayWithin) ? PlantField.Look.Still : isTree ? PlantField.Look.Tree : PlantField.Look.Shrub;
            (int x, int y) = PieceOf(plant);
            if (!pieces.TryGetValue((x, y, (int)moves), out var piece)) pieces[(x, y, (int)moves)] = piece = new List<PlantField.Plant>();
            piece.Add(new PlantField.Plant { mesh = plant.mesh, position = at, rotation = turn, size = plant.size });
            if (solidHere) MakeSolid(plant, at, turn, solid);
        }

        MeasureTops();
        file.meshes = meshes.ToArray();
        file.pieces = pieces.OrderBy(p => p.Key.Item1).ThenBy(p => p.Key.Item2).ThenBy(p => p.Key.Item3).Select(p => new PlantField.Piece { look = (PlantField.Look)p.Key.Item3, plants = p.Value.ToArray() }).ToArray();
        DrawPlants(root, -1);
    }

    // For the birds: the highest leaf in every square meter, and the ones around it.
    private void MeasureTops()
    {
        Rect land = Rect.MinMaxRect(plants.Min(p => p.at.x) - 5f, plants.Min(p => p.at.y) - 5f, plants.Max(p => p.at.x) + 5f, plants.Max(p => p.at.y) + 5f);
        int columns = Mathf.CeilToInt(land.width), rows = Mathf.CeilToInt(land.height);
        float[] tops = Enumerable.Repeat(-100f, columns * rows).ToArray();
        Vector3[][] shapes = meshes.Select(m => m.vertices).ToArray();
        foreach (Placed plant in plants)
        {
            Matrix4x4 stands = Matrix4x4.TRS(Drop(plant.at), Quaternion.Euler(0f, plant.turn, 0f), Vector3.one * plant.size);
            foreach (Vector3 corner in shapes[plant.mesh])
            {
                Vector3 p = stands.MultiplyPoint3x4(corner);
                int x = Mathf.FloorToInt(p.x - land.xMin), y = Mathf.FloorToInt(p.z - land.yMin);
                if (x >= 0 && y >= 0 && x < columns && y < rows) tops[y * columns + x] = Mathf.Max(tops[y * columns + x], p.y);
            }
        }
        file.land = land;
        file.columns = columns;
        file.tops = tops;
    }

    // Piece -1 is all of them.
    protected void DrawPlants(Transform parent, int piece)
    {
        ScatteredPlants drawn = new GameObject("Plants").AddComponent<ScatteredPlants>();
        drawn.transform.SetParent(parent, false);
        drawn.field = file;
        drawn.material = world;
        drawn.trees = trees;
        drawn.shrubs = small;
        drawn.stiff = stiff;
        drawn.only = piece;
        drawn.Build();
    }

    protected void MakeSolid(Placed plant, Vector3 at, Quaternion turn, Transform parent)
    {
        float radius, height;
        switch (plant.kind)
        {
            case Kind.Kwihi: radius = 0.4f; height = 2.6f; break;
            case Kind.Leafy: radius = 0.55f; height = 2.6f; break;
            case Kind.Divi: radius = 0.32f; height = 2.4f; break;
            case Kind.Bare: radius = 0.3f; height = 2.4f; break;
            case Kind.Column: radius = 0.5f; height = 3f; break;
            case Kind.PricklyPear: radius = 0.45f; height = 1.3f; break;
            case Kind.RoundBush: radius = 1.7f; height = 4f; break;
            case Kind.Boulder: radius = 0.6f; height = 1.2f; break;
            case Kind.Arch: radius = 0.28f; height = 2.2f; break;
            case Kind.Snag: radius = 0.26f; height = 2.4f; break;
            default: return;
        }
        GameObject body = new GameObject(plant.kind.ToString());
        body.transform.SetParent(parent, false);
        body.transform.SetPositionAndRotation(at, turn);
        body.transform.localScale = Vector3.one * plant.size;
        CapsuleCollider capsule = body.AddComponent<CapsuleCollider>();
        capsule.radius = radius;
        capsule.height = height;
        capsule.center = Vector3.up * (height * 0.5f - 0.2f);
        if (plant.kind == Kind.Boulder) body.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Rock;
        if (!woods.TryGetValue(plant.mesh, out Mesh wood)) return;
        Choppable cut = body.AddComponent<Choppable>();
        cut.isTree = true;
        cut.woodModel = wood;
        cut.stretch = 2.2f;
        if (IsStiff(plant.kind)) return;
        ArubaLayout look = Look();
        cut.leafColor = look.colors[(int)(plant.kind == Kind.Divi ? Paint.Divi : plant.kind == Kind.Leafy || plant.kind == Kind.RoundBush ? Paint.Leaf : Paint.Kwihi)];
        cut.crownHeight = 1.9f;
        cut.crownRadius = 1.3f;
    }

    // ---- Grass ----

    // The same moving grass as in the forest, and the same distance between the tufts. 'chance' says how thick it is at
    // a place and 'green' how fresh: 0 = straw, 1 = green. The patches with bare ground in between come on top of that.
    protected void GrowGrass(ArubaLayout look, Rect[] lands, string path, Func<Vector2, float> chance, Func<Vector2, float> green)
    {
        const float spacing = 0.44f, cellSize = 8f;
        System.Random luck = new System.Random(look.seed + 7);
        float Luck(float min, float max) => min + (max - min) * (float)luck.NextDouble();
        SortedDictionary<(int, int), List<(Vector3 p, Color32 c)>> cells = new SortedDictionary<(int, int), List<(Vector3, Color32)>>();
        for (int l = 0; l < lands.Length; l++)
        for (float x = lands[l].xMin; x < lands[l].xMax; x += spacing)
        {
            for (float y = lands[l].yMin; y < lands[l].yMax; y += spacing)
            {
                Vector2 p = new Vector2(x + Luck(0f, spacing), y + Luck(0f, spacing));
                if (lands.Take(l).Any(r => r.Contains(p))) continue;
                float patch = Mathf.PerlinNoise(p.x * 0.21f + 150f, p.y * 0.21f + 180f), lucky = Luck(0f, 1f);
                float grows = chance(p) * look.dryGrass;
                if (grows <= 0f || lucky > grows * Mathf.InverseLerp(0.3f, 0.52f, patch)) continue;

                float fresh = Mathf.Clamp01(green(p) + (Mathf.PerlinNoise(p.x * 0.35f + 40f, p.y * 0.35f + 90f) - 0.5f) * 0.9f + Luck(-0.15f, 0.15f));
                Color color = fresh < 0.5f ? Color.Lerp(look.grassStraw, look.grassOlive, fresh * 2f) : Color.Lerp(look.grassOlive, look.grassGreen, fresh * 2f - 1f);
                color.a = Mathf.Clamp01(Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.3f, 0.6f, patch)) * Mathf.Lerp(0.6f, 1f, grows));
                (int, int) key = (Mathf.FloorToInt(p.x / cellSize), Mathf.FloorToInt(p.y / cellSize));
                if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new List<(Vector3, Color32)>();
                cell.Add((Drop(p), color));
            }
        }

        GrassField field = AssetDatabase.LoadAssetAtPath<GrassField>(path);
        if (field == null)
        {
            field = ScriptableObject.CreateInstance<GrassField>();
            AssetDatabase.CreateAsset(field, path);
        }
        field.positions = cells.Values.SelectMany(c => c.Select(t => t.p)).ToArray();
        field.normals = Enumerable.Repeat(Vector3.up, field.positions.Length).ToArray();
        field.colors = cells.Values.SelectMany(c => c.Select(t => t.c)).ToArray();
        field.cells = new GrassField.Cell[cells.Count];
        int index = 0, first = 0;
        foreach (var cell in cells.Values)
        {
            Bounds bounds = new Bounds(cell[0].p, Vector3.zero);
            foreach (var tuft in cell) bounds.Encapsulate(tuft.p);
            field.cells[index++] = new GrassField.Cell { first = first, count = cell.Count, bounds = bounds };
            first += cell.Count;
        }
        EditorUtility.SetDirty(field);

        GameObject shown = new GameObject("Grass");
        shown.SetActive(false);
        shown.transform.SetParent(root, false);
        Grass grass = shown.AddComponent<Grass>();
        grass.field = field;
        grass.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Grass.mat");
        shown.SetActive(true);
    }

    // ---- Invisible walls ----

    // Along the line where 'limit' is zero; it is negative where the player can go.
    protected void BuildWalls(Rect land, Func<Vector2, float> limit)
    {
        Transform border = new GameObject("Invisible Walls").transform;
        border.SetParent(root, false);
        PhysicsMaterial smooth = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/PM_SlipperyProp.physicMaterial");
        const float thick = 1f, high = 16f;
        foreach ((Vector2 a, Vector2 b) in ArubaGround.Border(land, limit))
        {
            Vector2 along = b - a, outward = new Vector2(along.y, -along.x).normalized, middle = (a + b) * 0.5f + outward * thick * 0.5f;
            if (limit((a + b) * 0.5f + outward * 0.3f) < limit((a + b) * 0.5f - outward * 0.3f)) middle -= outward * thick;
            GameObject part = new GameObject("Wall") { layer = 2 }; // Ignore Raycast
            part.transform.SetParent(border, false);
            part.transform.SetPositionAndRotation(new Vector3(middle.x, HeightAt((a + b) * 0.5f) + 5f, middle.y), Quaternion.Euler(0f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 0f));
            BoxCollider box = part.AddComponent<BoxCollider>();
            box.size = new Vector3(thick, high, along.magnitude + 0.04f);
            box.sharedMaterial = smooth;
        }
    }

    // ---- Day and night ----

    [MenuItem("Trailhead/Aruba/Open Day And Night Colors")]
    private static void OpenDay()
    {
        Selection.activeObject = Load<ArubaDayLooks>(DayPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    protected const string DayPath = "Assets/Settings/ArubaDayLooks.asset";

    internal static T Load<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    protected static Material GetMaterial(string name, Func<Material> make)
    {
        string path = $"Assets/Materials/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = make(), path);
        return material;
    }

    // The clock, the sun and the moon, the sky, the clouds, the low mist and the birds. The same in both places.
    protected ArubaDay MakeDay(TrailMood trail)
    {
        Material haze = GetMaterial("M_ArubaMist", () =>
        {
            Material thin = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_NightFog.mat"));
            thin.SetFloat("_Ceiling", 1.6f);
            thin.SetFloat("_PatchSize", 17f);
            thin.SetFloat("_Reach", 48f);
            thin.SetFloat("_Bands", 0f);
            thin.SetFloat("_Steps", 14f);
            return thin;
        });
        RenderSettings.skybox = GetMaterial("M_ArubaSky", () => new Material(Shader.Find("Trailhead/Aruba Sky")));
        RenderSettings.ambientMode = AmbientMode.Custom; // ArubaDay fills it in
        // The same as in the forest: a low sun makes long shadows.
        Object.FindAnyObjectByType<DayMood>().shadowDistance = 90f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        Object.FindAnyObjectByType<CameraRenderDistance>().renderDistance = 900f;

        GameObject made = new GameObject("Aruba Day", typeof(MeshFilter), typeof(MeshRenderer));
        made.SetActive(false);
        made.transform.SetParent(root, false);
        made.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ScreenTriangle.asset");
        MeshRenderer renderer = made.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = haze;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        ArubaDay day = made.AddComponent<ArubaDay>();
        day.looks = Load<ArubaDayLooks>(DayPath);
        day.sun = RenderSettings.sun;
        day.volume = Object.FindObjectsByType<Volume>().First(v => v.isGlobal);
        // The same filters as in the forest. ArubaDay sets them for every hour.
        VolumeProfile look = day.volume.sharedProfile;
        DayMoodSetup.Effect<Tonemapping>(look).mode.Override(TonemappingMode.Neutral);
        DayMoodSetup.Effect<ColorAdjustments>(look);
        DayMoodSetup.Effect<SplitToning>(look).balance.Override(0f);
        DayMoodSetup.Effect<Vignette>(look).smoothness.Override(0.45f);
        Bloom shine = DayMoodSetup.Effect<Bloom>(look);
        shine.threshold.Override(0.95f);
        shine.scatter.Override(0.68f);
        EditorUtility.SetDirty(look);
        day.sky = RenderSettings.skybox;
        day.haze = haze;
        day.hazeShown = renderer;
        day.trail = trail;
        day.beams = MakeBeams(made.transform);

        TrailSounds sounds = made.AddComponent<TrailSounds>();
        sounds.mood = trail;
        sounds.day = day;
        sounds.player = Object.FindAnyObjectByType<PlayerMovement>().transform;
        sounds.ambience = Object.FindAnyObjectByType<AmbienceDirector>();
        sounds.birds.clips = LoadSounds("Bird");
        sounds.creaks.clips = LoadSounds("Creak");
        sounds.rustles.clips = LoadSounds("Rustle");
        made.SetActive(true);
        MakeClouds(made.transform);
        if (trail != null) made.GetComponentInChildren<CloudDrift>().around = trail.player;
        return day;
    }

    // The rays of the sun between the trees, like in the forest. Here they turn along with the sun (see LightShaft.shader).
    private MeshRenderer MakeBeams(Transform parent)
    {
        System.Random usual = random;
        random = new System.Random(23);
        List<Vector2> trees = plants.Where(p => p.kind == Kind.Kwihi || p.kind == Kind.Divi || p.kind == Kind.Leafy || p.kind == Kind.Arch || p.kind == Kind.Snag || p.kind == Kind.Column).Select(p => p.at).ToList();
        List<Vector2> places = new List<Vector2>();
        foreach (Vector2 tree in trees.OrderBy(_ => random.Next()))
        {
            Vector2 p = tree + new Vector2(R(-2.2f, 2.2f), R(-2.2f, 2.2f));
            float away = FromWalking(p);
            if (away < -1f || away > 7f || places.Any(o => (o - p).sqrMagnitude < 14f) || trees.Count(t => (t - p).sqrMagnitude < 25f) < 3) continue;
            places.Add(p);
        }

        List<Vector3> points = new List<Vector3>(), lengths = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>(), extras = new List<Vector2>();
        List<int> triangles = new List<int>();
        foreach (Vector2 place in places)
        {
            for (int beams = random.Next(2, 4); beams > 0; beams--)
            {
                Vector3 foot = Drop(place + new Vector2(R(-1.4f, 1.4f), R(-1.4f, 1.4f)), -0.5f);
                Vector3 length = new Vector3(R(9f, 14f), 0f, 0f);
                Vector2 extra = new Vector2(R(0.18f, 0.6f), R(0f, 1f));
                int first = points.Count;
                for (int i = 0; i < 4; i++)
                {
                    points.Add(foot);
                    lengths.Add(length);
                    uvs.Add(new Vector2(i % 2, i / 2));
                    extras.Add(extra);
                }
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
        }
        random = usual;

        Mesh mesh = new Mesh { name = "Beams", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(points);
        mesh.SetNormals(lengths);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, extras);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        Bounds bounds = mesh.bounds;
        bounds.Expand(34f); // the shader makes them longer
        mesh.bounds = bounds;
        AssetDatabase.AddObjectToAsset(mesh, file);

        GameObject shown = new GameObject("Beams", typeof(MeshFilter), typeof(MeshRenderer));
        shown.transform.SetParent(parent, false);
        shown.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = shown.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_LightShaft.mat");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private void MakeClouds(Transform parent)
    {
        Material white = GetMaterial("M_ArubaCloud", () => new Material(Shader.Find("Trailhead/Aruba Cloud")));
        Transform clouds = new GameObject("Clouds").AddComponent<CloudDrift>().transform;
        clouds.SetParent(parent, false);
        System.Random usual = random;
        random = new System.Random(41); // the same sky in both places
        for (int i = 0; i < 11; i++)
        {
            LowPoly shape = new LowPoly();
            int puffs = random.Next(4, 8);
            float size = R(24f, 46f);
            for (int k = 0; k < puffs; k++)
            {
                float along = (k - (puffs - 1) * 0.5f) * size * 0.42f, big = size * Mathf.Lerp(1f, 0.55f, Mathf.Abs(k - (puffs - 1) * 0.5f) / (puffs * 0.5f)) * R(0.85f, 1.15f);
                shape.Blob(new Vector3(along, big * 0.16f, R(-0.2f, 0.2f) * size), new Vector3(big, big * 0.5f, big * 0.8f), 1, 0.08f, random, Paint.RoadLine, Paint.RoadLine, Paint.RoadLine, 0f, -0.3f);
            }
            float around = i * 360f / 11f + R(-11f, 11f), away = R(330f, 560f);
            GameObject cloud = Show(shape, $"Cloud {i + 1}", clouds);
            cloud.GetComponent<MeshRenderer>().sharedMaterial = white;
            cloud.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Vector3 way = new Vector3(Mathf.Sin(around * Mathf.Deg2Rad), 0f, Mathf.Cos(around * Mathf.Deg2Rad));
            cloud.transform.localPosition = way * away + Vector3.up * R(95f, 210f);
            cloud.transform.localRotation = Quaternion.Euler(0f, around + R(-25f, 25f), 0f);
            cloud.transform.localScale = Vector3.one * (away / 330f);
        }
        random = usual;
    }

    // ---- For saves from before a change ----

    // Everywhere the player can stand, so SaveSystem can put them back on a free spot.
    protected void MakeWalkable(Rect land, Func<Vector2, float> limit)
    {
        Physics.SyncTransforms();
        int others = ~LayerMask.GetMask("Ground");
        List<Vector3> places = new List<Vector3>();
        for (float x = land.xMin; x < land.xMax; x += 1.1f)
        {
            for (float y = land.yMin; y < land.yMax; y += 1.1f)
            {
                Vector2 p = new Vector2(x, y);
                if (limit(p) > -0.6f) continue;
                Vector3 at = Drop(p);
                if (!Physics.OverlapCapsule(at + Vector3.up * 0.65f, at + Vector3.up * 1.5f, 0.5f, others).Any(c => c.transform.IsChildOf(root))) places.Add(at);
            }
        }
        WalkableArea area = new GameObject("Walkable Area").AddComponent<WalkableArea>();
        area.transform.SetParent(root, false);
        area.places = places.ToArray();
        area.room = Enumerable.Repeat(0.85f, places.Count).ToArray();
    }

    // ---- Through the bushes to another scene ----

    // 'mouth' is where the leaves begin, and 'inward' points into them.
    protected BushPassage MakePassage(string name, Vector2 mouth, Vector2 inward, string nextScene, string nextEntrance)
    {
        BushPassage passage = new GameObject(name).AddComponent<BushPassage>();
        passage.transform.SetParent(root, false);
        passage.transform.SetPositionAndRotation(Drop(mouth), Quaternion.LookRotation(new Vector3(inward.x, 0f, inward.y)));
        passage.nextScene = nextScene;
        passage.nextEntrance = nextEntrance;
        passage.player = Object.FindAnyObjectByType<PlayerMovement>();
        passage.cameraController = Object.FindAnyObjectByType<CameraController>();
        passage.saveSystem = Object.FindAnyObjectByType<SaveSystem>();
        passage.fade = Object.FindAnyObjectByType<ArrivalFade>(FindObjectsInactive.Include);
        passage.material = world;
        System.Random leaves = new System.Random(5);
        passage.twigs = Enumerable.Range(0, 3).Select(i => Keep(ArubaPlants.Twig(leaves), $"Twig {i + 1}")).ToArray();
        passage.rustles = LoadSounds("Rustle");
        return passage;
    }

    protected static AudioClip[] LoadSounds(string word) => AssetDatabase.FindAssets(word + " t:AudioClip", new[] { "Assets/Audio/Aruba" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
        .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();

    // Adds a scene to the build list by its id, because a scene that was made anew under the same name has another one.
    internal static void AddToBuild(string scenePath)
    {
        GUID id = AssetDatabase.GUIDFromAssetPath(scenePath);
        if (EditorBuildSettings.scenes.Any(s => s.guid == id)) return;
        // First without it: Unity keeps the old id when a scene of the same name is replaced in one go.
        EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != scenePath).ToArray();
        EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(id, true)).ToArray();
    }

    internal static ArubaLayout Look()
    {
        const string path = "Assets/Settings/ArubaLayout.asset";
        ArubaLayout layout = AssetDatabase.LoadAssetAtPath<ArubaLayout>(path);
        if (layout != null) return layout;
        layout = ScriptableObject.CreateInstance<ArubaLayout>();
        AssetDatabase.CreateAsset(layout, path);
        return layout;
    }
}
