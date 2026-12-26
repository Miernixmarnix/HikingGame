using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Kind = ArubaPlants.Kind;
using Object = UnityEngine.Object;
using Paint = ArubaLayout.Paint;

// The parking lot in Aruba, where a new hike begins.
//   Trailhead > Aruba > Build Parking Lot  - builds everything again from ArubaLayout.asset. The first time it
//                     also makes the scene: the player and the menus come from the day scene, the rest is new.
//                     Only the object "Parking Lot" is replaced; the light, the sound and your own objects stay.
//   Trailhead > Aruba > Open Settings      - where everything is, and how big, high and colorful.
//   Trailhead > New Hikes Start In         - for pressing Play in the Editor, and only on this computer.
public static class ArubaSetup
{
    private const string ScenePath = "Assets/Scenes/ArubaStartScene.unity", DayScenePath = "Assets/Scenes/MainHikingScene.unity";
    private const string LayoutPath = "Assets/Settings/ArubaLayout.asset", ModelPath = "Assets/Models/Aruba/ParkingLot.asset", GrassPath = "Assets/Models/Aruba/ParkingLotGrass.asset";
    private const string RootName = "Parking Lot", InLot = "Trailhead/New Hikes Start In/Parking Lot", InForest = "Trailhead/New Hikes Start In/Forest";

    // What the new scene takes over from the day scene.
    private static readonly string[] Kept = { "Directional Light", "Global Volume", "EventSystem", "Canvas", "Player", "AmbienceSystem", "SaveSystem", "InventoryUI", "PauseMenu", "Wind" };

    [MenuItem(InLot)] private static void StartInLot() => EditorPrefs.SetBool(StartMenu.ForestKey, false);
    [MenuItem(InForest)] private static void StartInForest() => EditorPrefs.SetBool(StartMenu.ForestKey, true);

    [MenuItem(InLot, true)]
    private static bool ShowLot() { Menu.SetChecked(InLot, !EditorPrefs.GetBool(StartMenu.ForestKey)); return true; }

    [MenuItem(InForest, true)]
    private static bool ShowForest() { Menu.SetChecked(InForest, EditorPrefs.GetBool(StartMenu.ForestKey)); return true; }

    [MenuItem("Trailhead/Aruba/Open Settings")]
    public static void OpenSettings()
    {
        Selection.activeObject = Layout();
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    [MenuItem("Trailhead/Aruba/Build Parking Lot")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty && SceneManager.GetActiveScene().path != ScenePath)
        {
            Debug.LogError("[Aruba] Stop Play mode and save the open scene first.");
            return;
        }

        bool isNew = !File.Exists(ScenePath);
        if (isNew && !AssetDatabase.CopyAsset(DayScenePath, ScenePath)) return;
        if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);

        new Builder(Layout()).Run(isNew);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        // By its id, because a scene that was made anew under the same name has another one.
        GUID id = AssetDatabase.GUIDFromAssetPath(ScenePath);
        if (!EditorBuildSettings.scenes.Any(s => s.guid == id))
        {
            // First without it: Unity keeps the old id when a scene of the same name is replaced in one go.
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToArray();
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(id, true)).ToArray();
        }
    }

    private static ArubaLayout Layout()
    {
        ArubaLayout layout = AssetDatabase.LoadAssetAtPath<ArubaLayout>(LayoutPath);
        if (layout != null) return layout;
        layout = ScriptableObject.CreateInstance<ArubaLayout>();
        AssetDatabase.CreateAsset(layout, LayoutPath);
        return layout;
    }

    private struct Placed
    {
        public Kind kind;
        public int mesh;
        public Vector2 at;
        public float turn, size, fromWalking;
    }

    private class Builder
    {
        private readonly ArubaLayout plan;
        private readonly ArubaGround ground;
        private readonly System.Random random;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Placed> plants = new List<Placed>();
        private readonly Dictionary<Vector2Int, List<(Vector2 at, float room)>> squares = new Dictionary<Vector2Int, List<(Vector2, float)>>();
        private readonly Dictionary<Kind, (int first, int count)> kinds = new Dictionary<Kind, (int, int)>();
        private Material world, trees, small;
        private PlantField file;
        private Transform root;

        internal Builder(ArubaLayout plan)
        {
            this.plan = plan;
            ground = new ArubaGround(plan);
            random = new System.Random(plan.seed + 1);
        }

        private float R(float min, float max) => min + (max - min) * (float)random.NextDouble();

        internal void Run(bool isNew)
        {
            if (isNew) MakeScene();
            Texture2D picture = LowPoly.SavePicture(plan.colors);
            world = MakeMaterial("M_ArubaWorld", "M_TrailheadWorld", picture);
            trees = MakeMaterial("M_ArubaTrees", "M_TrailheadTrees", picture);
            small = MakeMaterial("M_ArubaPlants", "M_TrailheadPlants", picture);
            StartFile();

            GameObject old = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o => o.name == RootName);
            if (old != null) Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;

            BuildGround();
            BuildStripes();
            BuildCars();
            MakePlantMeshes();
            PlacePlants();
            ShowPlants();
            GrowGrass();
            BuildBorder();
            BuildClouds();

            Transform player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            Vector2 look = plan.spawnLooksAt - plan.spawn;
            player.SetPositionAndRotation(Drop(plan.spawn) + Vector3.up * 1.03f, Quaternion.Euler(0f, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 0f));
            Object.FindAnyObjectByType<Wind>().direction = plan.windTo;

            EditorUtility.SetDirty(file);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Aruba] Built the parking lot: {plants.Count} plants and stones, {file.pieces.Length} pieces, {root.Find("Plants").childCount} that sway.");
        }

        // ---- The scene, only the first time ----

        private void MakeScene()
        {
            foreach (GameObject one in SceneManager.GetActiveScene().GetRootGameObjects()) if (!Kept.Contains(one.name)) Object.DestroyImmediate(one);

            Light sun = Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
            sun.transform.rotation = Quaternion.Euler(50f, 38f, 0f);
            sun.useColorTemperature = false;
            sun.color = new Color(1f, 0.94f, 0.82f);
            sun.intensity = 1.7f;
            RenderSettings.sun = sun;
            // The ribs of the cacti are thin: with the normal bias their shadows get holes.
            sun.GetUniversalAdditionalLightData().usePipelineSettings = false;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.25f;

            Material sky = new Material(Shader.Find("Trailhead/Mountain Sky"));
            sky.SetColor("_SkyTop", new Color(0.09f, 0.4f, 0.78f));
            sky.SetColor("_SkyHorizon", new Color(0.66f, 0.86f, 0.95f));
            sky.SetFloat("_SkyBlend", 0.3f);
            sky.SetColor("_SunColor", new Color(1f, 0.93f, 0.78f));
            sky.SetColor("_FogColor", new Color(0.68f, 0.78f, 0.8f));
            sky.SetColor("_MountainColor", new Color(0.45f, 0.54f, 0.5f));
            sky.SetFloat("_MountainHeight", 0.05f);
            sky.SetFloat("_Seed", 12f);
            sky.SetFloat("_Stars", 0f);
            AssetDatabase.CreateAsset(sky, "Assets/Materials/SkyAruba.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.63f, 0.57f);
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.48f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.8f);
            RenderSettings.fogDensity = 0.0035f;

            const string look = "Assets/Settings/ArubaProfile.asset";
            AssetDatabase.CopyAsset("Assets/Settings/DayCycleMiddayProfile.asset", look);
            Object.FindObjectsByType<Volume>().First(v => v.isGlobal).sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(look);
            new GameObject("DayMood").AddComponent<DayMood>().shadowDistance = 60f;

            Object.FindAnyObjectByType<CameraRenderDistance>().renderDistance = 900f;
            Object.FindAnyObjectByType<Wind>().strength = 1.15f;
            Object.FindAnyObjectByType<SaveSystem>().onlyItsOwnSaves = true;
            Objectives objectives = Object.FindAnyObjectByType<Objectives>(FindObjectsInactive.Include);
            objectives.list.Clear();

            // Open land: half birds and leaves, half wind, wherever the player is.
            AmbienceDirector ambience = Object.FindAnyObjectByType<AmbienceDirector>();
            ambience.valleyY = -8f;
            ambience.ridgeY = 14f;

            Canvas canvas = UIBuilder.MakeCanvas("Arrival", 80);
            ArrivalFade arrival = canvas.gameObject.AddComponent<ArrivalFade>();
            arrival.black = UIBuilder.MakeImage("Black", canvas.transform, Color.black);
            arrival.black.raycastTarget = false;
            UIBuilder.Stretch(arrival.black.rectTransform);
        }

        private static Material MakeMaterial(string name, string like, Texture2D picture)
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

        // ---- Models ----

        private void StartFile()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ModelPath));
            AssetDatabase.Refresh();
            file = AssetDatabase.LoadAssetAtPath<PlantField>(ModelPath);
            if (file == null)
            {
                file = ScriptableObject.CreateInstance<PlantField>();
                AssetDatabase.CreateAsset(file, ModelPath);
            }
            foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(ModelPath)) if (part is Mesh) Object.DestroyImmediate(part, true);
        }

        private Mesh Keep(LowPoly shape, string name)
        {
            Mesh mesh = shape.ToMesh(name);
            AssetDatabase.AddObjectToAsset(mesh, file);
            return mesh;
        }

        private GameObject Show(LowPoly shape, string name, Transform parent, bool solid = false)
        {
            GameObject shown = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shown.transform.SetParent(parent, false);
            shown.GetComponent<MeshFilter>().sharedMesh = Keep(shape, name);
            shown.GetComponent<MeshRenderer>().sharedMaterial = world;
            if (solid) shown.AddComponent<MeshCollider>().sharedMesh = shown.GetComponent<MeshFilter>().sharedMesh;
            return shown;
        }

        // Onto the ground model itself, which is a little different from the smooth height because it has flat faces.
        private Vector3 Drop(Vector2 p, float above = 0f)
        {
            Vector3 from = new Vector3(p.x, 60f, p.y);
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 120f).OrderBy(h => h.distance)) if (hit.transform.parent == groundParts) return hit.point + Vector3.up * above;
            return ground.At(p, above);
        }

        private Transform groundParts;

        private void BuildGround()
        {
            groundParts = new GameObject("Ground").transform;
            groundParts.SetParent(root, false);
            foreach (var part in ground.Build().OrderBy(p => p.Key))
            {
                GameObject shown = Show(part.Value, part.Key.ToString(), groundParts, true);
                shown.layer = LayerMask.NameToLayer("Ground");
                shown.AddComponent<SurfaceType>().surface = part.Key == ArubaGround.Kind.Road ? SurfaceType.Surface.Rock : SurfaceType.Surface.Soil;
            }
            Physics.SyncTransforms();
        }

        // Paint on the road and wheel tracks in the sand: thin strips just above the ground.
        private void BuildStripes()
        {
            LowPoly paint = new LowPoly();
            void Strip(Vector2[] line, float width, Paint color, float above, Func<int, bool> skip)
            {
                for (int i = 1; i < line.Length; i++)
                {
                    if (skip(i)) continue;
                    Vector2 Across(int k) { Vector2 d = ArubaGround.Direction(line, k); return new Vector2(-d.y, d.x) * width * 0.5f; }
                    Vector3 a = Drop(line[i - 1] - Across(i - 1), above), b = Drop(line[i - 1] + Across(i - 1), above), c = Drop(line[i] + Across(i), above), d = Drop(line[i] - Across(i), above);
                    paint.Quad(a, b, c, d, a + Vector3.down * 50f, color);
                }
            }
            Vector2[] Aside(Vector2[] line, float away) => line.Select((p, i) => { Vector2 d = ArubaGround.Direction(line, i); return p + new Vector2(-d.y, d.x) * away; }).ToArray();

            // The dashes in the middle are half worn away, and the lines along the sides even more.
            Vector2[] middle = ArubaGround.Smooth(plan.mainRoad, 0.7f);
            Strip(middle, 0.13f, Paint.RoadLine, 0.012f, i => i % 12 >= 4 || random.Next(9) == 0);
            foreach (int side in new[] { -1, 1 })
            {
                Vector2[] line = Aside(middle, side * (plan.mainRoadWidth * 0.5f - 0.22f));
                Strip(line, 0.1f, Paint.AsphaltLight, 0.012f, i => ArubaGround.DistanceToArea(plan.junction, line[i]) < 0.3f || random.Next(6) == 0);
            }

            Vector2[][] tracks =
            {
                new[] { new Vector2(-15.5f, -6.8f), new Vector2(-12f, -4.6f), new Vector2(-7.5f, -4.4f), new Vector2(-2.6f, -4.9f), new Vector2(0.4f, -3.6f), new Vector2(0.1f, -0.5f) },
                new[] { new Vector2(-23.5f, 4.5f), new Vector2(-18f, 5.6f), new Vector2(-11f, 4.4f), new Vector2(-6f, 0.4f), new Vector2(-4.6f, -4f), new Vector2(-6.4f, -7f) },
                new[] { new Vector2(-17.5f, -5.4f), new Vector2(-16f, 0f), new Vector2(-14.5f, 5f), new Vector2(-10f, 8.4f), new Vector2(-5.5f, 7.6f), new Vector2(-3f, 3.4f), new Vector2(-2.3f, 0f) },
            };
            foreach (Vector2[] track in tracks)
            {
                Vector2[] line = ArubaGround.Smooth(track, 0.6f);
                foreach (int side in new[] { -1, 1 }) Strip(Aside(line, side * 0.72f), 0.19f, Paint.Track, 0.01f, i => ground.KindAt(line[i]) != ArubaGround.Kind.Sand);
            }
            Show(paint, "Stripes", root).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            LowPoly curbs = new LowPoly();
            foreach (ArubaLayout.Line plannedCurb in plan.orangeCurbs)
            {
                Vector2[] line = ArubaGround.Smooth(plannedCurb.points, 0.8f);
                Vector3[] left = new Vector3[line.Length], right = new Vector3[line.Length];
                for (int i = 0; i < line.Length; i++)
                {
                    Vector2 d = ArubaGround.Direction(line, i), across = new Vector2(-d.y, d.x) * plannedCurb.width * 0.5f * Mathf.Min(1f, 0.55f + Mathf.Min(i, line.Length - 1 - i) * 0.25f);
                    left[i] = Drop(line[i] - across, plan.curbHeight);
                    right[i] = Drop(line[i] + across, plan.curbHeight);
                }
                Vector3 down = Vector3.down * (plan.curbHeight + 0.15f);
                for (int i = 1; i < line.Length; i++)
                {
                    Vector3 inside = (left[i] + right[i - 1]) * 0.5f + Vector3.down * 0.05f;
                    Vector3 l0 = Vector3.Lerp(left[i - 1], right[i - 1], 0.13f), l1 = Vector3.Lerp(left[i], right[i], 0.13f), r0 = Vector3.Lerp(right[i - 1], left[i - 1], 0.13f), r1 = Vector3.Lerp(right[i], left[i], 0.13f);
                    Vector3 below = inside + Vector3.down * 20f;
                    curbs.Quad(l0, r0, r1, l1, below, random.Next(6) == 0 ? Paint.OrangeWorn : Paint.Orange);
                    curbs.Quad(left[i - 1], l0, l1, left[i], below, Paint.OrangeWorn);
                    curbs.Quad(right[i - 1], r0, r1, right[i], below, Paint.OrangeWorn);
                    curbs.Quad(left[i - 1], left[i], left[i] + down, left[i - 1] + down, inside, Paint.OrangeWorn);
                    curbs.Quad(right[i - 1], right[i], right[i] + down, right[i - 1] + down, inside, Paint.OrangeWorn);
                }
                foreach (int end in new[] { 0, line.Length - 1 }) curbs.Quad(left[end], right[end], right[end] + down, left[end] + down, (left[line.Length / 2] + right[line.Length / 2]) * 0.5f, Paint.OrangeWorn);
            }
            GameObject painted = Show(curbs, "Orange Curbs", root, true);
            painted.layer = LayerMask.NameToLayer("Ground");
            painted.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Rock;
        }

        private void BuildCars()
        {
            foreach (ArubaLayout.Car parked in plan.cars)
            {
                GameObject car = Show(ArubaCars.Make(parked.model), $"Car {parked.model}", root);
                Quaternion turn = Quaternion.Euler(0f, parked.turn, 0f);
                Vector2 nose = new Vector2(Mathf.Sin(parked.turn * Mathf.Deg2Rad), Mathf.Cos(parked.turn * Mathf.Deg2Rad)) * 1.35f;
                Vector3 front = Drop(parked.place + nose), back = Drop(parked.place - nose);
                car.transform.SetPositionAndRotation((front + back) * 0.5f + Vector3.down * 0.015f, Quaternion.LookRotation(front - back));

                Bounds size = car.GetComponent<MeshFilter>().sharedMesh.bounds;
                bool pickup = parked.model == ArubaLayout.CarModel.PickupRed;
                float hood = parked.model == ArubaLayout.CarModel.HatchbackLight ? 0.92f : 1.05f;
                void Solid(float low, float high, float from, float to, float half)
                {
                    BoxCollider box = car.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, (low + high) * 0.5f, (from + to) * 0.5f);
                    box.size = new Vector3(half * 2f, high - low, to - from);
                }
                Solid(0.15f, hood, size.min.z, size.max.z, 0.88f);
                if (pickup) Solid(hood, 1.7f, -0.55f, 0.85f, 0.76f);
                else Solid(hood, size.max.y - 0.04f, size.min.z + 0.3f, 0.65f, 0.74f);
            }
        }

        // ---- Plants ----

        private void MakePlantMeshes()
        {
            ArubaPlants maker = new ArubaPlants(plan.seed);
            foreach ((Kind kind, int variants) in ArubaPlants.Kinds)
            {
                kinds[kind] = (meshes.Count, variants);
                for (int i = 0; i < variants; i++) meshes.Add(Keep(maker.Make(kind, i), $"{kind} {i + 1}"));
            }
        }

        private static float Room(Kind kind)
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
                default: return 0.7f;
            }
        }

        private bool Place(Kind kind, Vector2 at, float size = 0f, float turn = -1f, int variant = -1, bool force = false)
        {
            if (size <= 0f) size = R(0.82f, 1.22f);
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
            if (turn < 0f) turn = kind == Kind.Divi ? plan.windTo + R(-12f, 12f) : R(0f, 360f);
            plants.Add(new Placed { kind = kind, mesh = first + (variant < 0 ? random.Next(count) : variant), at = at, size = size, turn = turn, fromWalking = ground.FromWalking(at) });
            return true;
        }

        // Tries per square meter. The chance gets the place and how far it is from the lot, the trail and the roads.
        private void Scatter(float tries, Kind kind, Func<Vector2, float, float> chance)
        {
            Rect land = ArubaGround.Land;
            for (int i = 0; i < tries * land.width * land.height; i++)
            {
                Vector2 p = new Vector2(R(land.xMin, land.xMax), R(land.yMin, land.yMax));
                float away = ground.FromOpen(p);
                if (away < -1f || away > plan.plantDepth || random.NextDouble() >= chance(p, away) || ground.FromRoads(p) < 0.6f) continue;
                Place(kind, p);
            }
        }

        private void PlacePlants()
        {
            // The round bush of the satellite picture, and the dense corner between the side road and the lot.
            Place(Kind.RoundBush, new Vector2(22.6f, -9.2f), 0.85f, 0f);
            foreach (Vector2 p in new[] { new Vector2(-19f, 16.5f), new Vector2(-14.5f, 14.5f), new Vector2(-14f, 19.5f), new Vector2(-8.5f, 14.6f), new Vector2(-9f, 20f), new Vector2(-3f, 13.6f) }) Place(random.Next(3) == 0 ? Kind.Kwihi : Kind.Leafy, p, 1.1f);
            // Divi-divi trees where everybody sees them: beside the lot, over the start of the trail, and across the roads.
            Place(Kind.Divi, new Vector2(10.5f, 1.4f), 1.12f, plan.windTo, 2);
            Place(Kind.Divi, new Vector2(22.8f, -1f), 1.05f, plan.windTo - 6f, 1);
            Place(Kind.Divi, new Vector2(-40f, 1.5f), 1.1f, plan.windTo + 5f, 3);
            Place(Kind.Divi, new Vector2(-9f, -17.5f), 1.1f, plan.windTo + 4f, 3);
            Place(Kind.Column, new Vector2(15.5f, -1.5f), 1.05f, -1f, 3);
            Place(Kind.Column, new Vector2(3f, -16.8f), 1.1f, -1f, 4);
            DeadEnd();

            float Patch(Vector2 p, float size, float offset) => Mathf.PerlinNoise((p.x + 500f) / size + offset, (p.y + 500f + plan.seed % 50) / size + offset);
            bool ByTrail(Vector2 p) => p.x > 19f && ground.FromTrail(p) < 6f;
            bool TrailStart(Vector2 p) => p.x > 14f && p.x < 24f && ground.FromTrail(p) < 2.6f;

            // The last row is dense down to the ground, so nobody can look through to where the land ends.
            Scatter(8f, Kind.RoundBush, (p, away) => away < plan.plantDepth * 0.78f ? 0f : 1f);
            Scatter(8f, Kind.Leafy, (p, away) => away < plan.plantDepth * 0.5f ? 0f : 0.9f * plan.trees);
            Scatter(0.4f, Kind.Leafy, (p, away) => away < 1.8f || TrailStart(p) || Patch(p, 24f, 3f) < (ByTrail(p) ? 0.36f : 0.5f) ? 0f : 0.9f * plan.trees);
            Scatter(1.5f, Kind.Kwihi, (p, away) => away < 1.8f || TrailStart(p) ? 0f : 0.8f * plan.trees);
            Scatter(0.05f, Kind.Divi, (p, away) => away < 2.2f || TrailStart(p) ? 0f : 0.7f * plan.trees);
            Scatter(0.05f, Kind.Bare, (p, away) => away < 1.4f ? 0f : 0.7f * plan.trees);
            Scatter(0.2f, Kind.Column, (p, away) => away < 0.9f ? 0f : (Patch(p, 18f, 9f) > 0.5f ? 0.9f : 0.2f) * plan.trees);
            Scatter(2.5f, Kind.PricklyPear, (p, away) => away < 0.75f ? 0f : (ByTrail(p) ? 0.85f : Patch(p, 11f, 5f) > 0.5f ? 0.5f : 0.08f) * plan.pricklyPears);
            Scatter(1.6f, Kind.Shrub, (p, away) => away < 0.9f ? 0f : 0.6f * plan.shrubs);
            Scatter(1.1f, Kind.DryShrub, (p, away) => away < 0.8f ? 0f : 0.6f * plan.shrubs);
            Scatter(2.5f, Kind.SmallPear, (p, away) => away < 0.3f || away > 8f ? 0f : (ByTrail(p) ? 0.9f : 0.2f) * plan.pricklyPears);
            Scatter(0.15f, Kind.Aloe, (p, away) => away < 0.35f || away > 8f ? 0f : 0.45f * plan.shrubs);
            Scatter(0.15f, Kind.Melon, (p, away) => away < 0.2f || away > 6f ? 0f : 0.45f * plan.shrubs);
            Scatter(0.12f, Kind.Branch, (p, away) => away < 0.5f || away > 9f ? 0f : 0.7f);
            Scatter(0.08f, Kind.Boulder, (p, away) => away < 0.8f ? 0f : 0.35f);
            Scatter(0.6f, Kind.Stone, (p, away) => away > 7f || ground.KindAt(p) == ArubaGround.Kind.Trail && random.Next(5) > 0 ? 0f : away > -0.7f ? 0.3f : 0.02f);
        }

        // Boulders, thorns and cacti close the trail. The path only gets narrower and stops, so it can go on later.
        private void DeadEnd()
        {
            Vector2[] trail = ground.trail;
            Vector2 end = trail[trail.Length - 1], along = ArubaGround.Direction(trail, trail.Length - 1), across = new Vector2(-along.y, along.x);
            Vector2 At(float forward, float aside) => end + along * forward + across * aside;
            Place(Kind.Boulder, At(1.6f, -0.5f), 0.85f, 40f, 3);
            Place(Kind.Boulder, At(2.1f, 1.1f), 0.8f, 160f, 2);
            Place(Kind.Boulder, At(0.6f, 2f), 0.9f, 250f, 1);
            Place(Kind.Boulder, At(0.9f, -2.2f), 1f, 300f, 2);
            Place(Kind.Column, At(3.6f, -0.6f), 1.15f, 0f, 4, true);
            Place(Kind.Column, At(2.6f, -2.6f), 1f, 90f, 3, true);
            Place(Kind.Divi, At(6f, 1.8f), 1.1f, plan.windTo, 1, true);
            Place(Kind.Bare, At(1.7f, 2.9f), 0.95f, 200f, 1, true);
            // So dense that nobody looks for a way through.
            List<Vector2> thorns = new List<Vector2>();
            for (int i = 0; i < 900 && thorns.Count < 75; i++)
            {
                Vector2 p = At(R(-2.5f, 8f), R(-6f, 6f));
                if (ground.FromWalking(p) < 0.6f || thorns.Any(t => (t - p).sqrMagnitude < 0.8f)) continue;
                thorns.Add(p);
                Kind kind = thorns.Count % 5 < 2 ? Kind.PricklyPear : thorns.Count % 5 == 2 ? Kind.DryShrub : Kind.Shrub;
                Place(kind, p, R(0.95f, 1.3f), -1f, kind == Kind.PricklyPear ? random.Next(3, 6) : random.Next(1, 3), true);
            }
            Place(Kind.Branch, At(0.5f, 0.6f), 1.2f, 60f, -1, true);
            Place(Kind.Branch, At(0.9f, -0.9f), 1.1f, 140f, -1, true);
        }

        private static bool Sways(Kind kind) => kind <= Kind.RoundBush && kind != Kind.Bare;

        private void ShowPlants()
        {
            Transform swaying = new GameObject("Plants").transform, solid = new GameObject("Solid Plants").transform;
            swaying.SetParent(root, false);
            solid.SetParent(root, false);

            Dictionary<Vector2Int, List<PlantField.Plant>> pieces = new Dictionary<Vector2Int, List<PlantField.Plant>>();
            foreach (Placed plant in plants)
            {
                Vector3 at = Drop(plant.at);
                bool isTree = plant.kind == Kind.Kwihi || plant.kind == Kind.Divi || plant.kind == Kind.Leafy || plant.kind == Kind.RoundBush;
                Quaternion turn = Quaternion.Euler(0f, plant.turn, 0f);
                if (Sways(plant.kind) && plant.fromWalking < (isTree ? 13f : 6f))
                {
                    GameObject shown = new GameObject(plant.kind.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
                    shown.transform.SetParent(swaying, false);
                    shown.transform.SetPositionAndRotation(at, turn);
                    shown.transform.localScale = Vector3.one * plant.size;
                    shown.GetComponent<MeshFilter>().sharedMesh = meshes[plant.mesh];
                    shown.GetComponent<MeshRenderer>().sharedMaterial = isTree ? trees : small;
                }
                else
                {
                    Vector2Int key = new Vector2Int(Mathf.FloorToInt(plant.at.x / 20f), Mathf.FloorToInt(plant.at.y / 20f));
                    if (!pieces.TryGetValue(key, out var piece)) pieces[key] = piece = new List<PlantField.Plant>();
                    piece.Add(new PlantField.Plant { mesh = plant.mesh, position = at, rotation = turn, size = plant.size });
                }
                if (plant.fromWalking < 4f) MakeSolid(plant, at, turn, solid);
            }

            file.meshes = meshes.ToArray();
            file.pieces = pieces.OrderBy(p => p.Key.x).ThenBy(p => p.Key.y).Select(p => new PlantField.Piece { plants = p.Value.ToArray() }).ToArray();
            ScatteredPlants still = new GameObject("Still Plants").AddComponent<ScatteredPlants>();
            still.transform.SetParent(root, false);
            still.field = file;
            still.material = world;
            still.Build();
        }

        private static void MakeSolid(Placed plant, Vector3 at, Quaternion turn, Transform parent)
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
        }

        // Dry yellow grass, in patches along the edges.
        private void GrowGrass()
        {
            SortedDictionary<(int, int), List<(Vector3 p, Color32 c)>> cells = new SortedDictionary<(int, int), List<(Vector3, Color32)>>();
            Color dry = plan.colors[(int)Paint.DryGrass], olive = plan.colors[(int)Paint.Shrub];
            int count = Mathf.RoundToInt(26000 * plan.dryGrass);
            for (int i = 0; i < count; i++)
            {
                Vector2 p = new Vector2(R(ArubaGround.Land.xMin, ArubaGround.Land.xMax), R(ArubaGround.Land.yMin, ArubaGround.Land.yMax));
                float away = ground.FromOpen(p);
                if (away < -1.3f || away > 9f) continue;
                ArubaGround.Kind kind = ground.KindAt(p);
                if (kind == ArubaGround.Kind.Road || kind == ArubaGround.Kind.Trail) continue;
                float patch = Mathf.PerlinNoise((p.x + 900f) / 4.5f, (p.y + 900f) / 4.5f);
                float chance = away < 0f ? (patch - 0.5f) * 0.9f : (patch - 0.33f) * 1.8f;
                if (random.NextDouble() > chance) continue;
                float height = Mathf.Clamp01(R(0.35f, 0.75f) + (patch - 0.5f) + (away > 0.5f ? 0.2f : -0.22f));
                Color color = Color.Lerp(dry, olive, R(0f, 0.55f)) * R(0.88f, 1.06f);
                color.a = height;
                (int, int) key = (Mathf.FloorToInt(p.x / 12f), Mathf.FloorToInt(p.y / 12f));
                if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new List<(Vector3, Color32)>();
                cell.Add((Drop(p), color));
            }

            GrassField field = AssetDatabase.LoadAssetAtPath<GrassField>(GrassPath);
            if (field == null)
            {
                field = ScriptableObject.CreateInstance<GrassField>();
                AssetDatabase.CreateAsset(field, GrassPath);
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

            GameObject shown = new GameObject("Dry Grass");
            shown.SetActive(false);
            shown.transform.SetParent(root, false);
            Grass grass = shown.AddComponent<Grass>();
            grass.field = field;
            grass.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Grass.mat");
            shown.SetActive(true);
        }

        // ---- The rest ----

        // Invisible walls just inside the plants, and one step onto the roads.
        private void BuildBorder()
        {
            Transform border = new GameObject("Invisible Walls").transform;
            border.SetParent(root, false);
            PhysicsMaterial smooth = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/PM_SlipperyProp.physicMaterial");
            const float thick = 1f, high = 16f;
            foreach ((Vector2 a, Vector2 b) in ground.Border())
            {
                Vector2 along = b - a, outward = new Vector2(along.y, -along.x).normalized, middle = (a + b) * 0.5f + outward * thick * 0.5f;
                if (ground.Limit((a + b) * 0.5f + outward * 0.3f) < ground.Limit((a + b) * 0.5f - outward * 0.3f)) middle -= outward * thick;
                GameObject part = new GameObject("Wall") { layer = 2 }; // Ignore Raycast
                part.transform.SetParent(border, false);
                part.transform.SetPositionAndRotation(new Vector3(middle.x, 5f, middle.y), Quaternion.Euler(0f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 0f));
                BoxCollider box = part.AddComponent<BoxCollider>();
                box.size = new Vector3(thick, high, along.magnitude + 0.04f);
                box.sharedMaterial = smooth;
            }
        }

        private void BuildClouds()
        {
            const string path = "Assets/Materials/M_ArubaCloud.mat";
            Material white = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (white == null)
            {
                white = new Material(Shader.Find("Trailhead/Aruba Cloud"));
                AssetDatabase.CreateAsset(white, path);
            }
            Transform clouds = new GameObject("Clouds").AddComponent<CloudDrift>().transform;
            clouds.SetParent(root, false);
            for (int i = 0; i < 9; i++)
            {
                LowPoly shape = new LowPoly();
                int puffs = random.Next(4, 8);
                float size = R(26f, 48f);
                for (int k = 0; k < puffs; k++)
                {
                    float along = (k - (puffs - 1) * 0.5f) * size * 0.42f, big = size * Mathf.Lerp(1f, 0.55f, Mathf.Abs(k - (puffs - 1) * 0.5f) / (puffs * 0.5f)) * R(0.85f, 1.15f);
                    shape.Blob(new Vector3(along, big * 0.16f, R(-0.2f, 0.2f) * size), new Vector3(big, big * 0.52f, big * 0.8f), 1, 0.08f, random, Paint.RoadLine, Paint.RoadLine, Paint.RoadLine, 0f, -0.3f);
                }
                float around = i * 40f + R(-13f, 13f), away = R(330f, 560f);
                GameObject cloud = Show(shape, $"Cloud {i + 1}", clouds);
                cloud.GetComponent<MeshRenderer>().sharedMaterial = white;
                cloud.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Vector3 way = new Vector3(Mathf.Sin(around * Mathf.Deg2Rad), 0f, Mathf.Cos(around * Mathf.Deg2Rad));
                cloud.transform.SetPositionAndRotation(way * away + Vector3.up * R(105f, 190f), Quaternion.Euler(0f, around + R(-25f, 25f), 0f));
                cloud.transform.localScale = Vector3.one * (away / 330f);
            }
        }
    }
}
