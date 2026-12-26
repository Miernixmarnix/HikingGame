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
    private const string ModelPath = "Assets/Models/Aruba/ParkingLot.asset", GrassPath = "Assets/Models/Aruba/ParkingLotGrass.asset";
    private const string RootName = "Parking Lot", InLot = "Trailhead/New Hikes Start In/Parking Lot", InTrail = "Trailhead/New Hikes Start In/Spooky Trail", InForest = "Trailhead/New Hikes Start In/Forest";

    // What the new scene takes over from the day scene.
    private static readonly string[] Kept = { "Directional Light", "Global Volume", "EventSystem", "Canvas", "Player", "AmbienceSystem", "SaveSystem", "InventoryUI", "PauseMenu", "Wind" };

    [MenuItem(InLot)] private static void StartInLot() => EditorPrefs.DeleteKey(StartMenu.StartKey);
    [MenuItem(InTrail)] private static void StartInTrail() => EditorPrefs.SetString(StartMenu.StartKey, ArubaTrailSetup.SceneName);
    [MenuItem(InForest)] private static void StartInForest() => EditorPrefs.SetString(StartMenu.StartKey, StartMenu.Here);

    [MenuItem(InLot, true)] private static bool ShowLot() => Tick(InLot, "");
    [MenuItem(InTrail, true)] private static bool ShowTrail() => Tick(InTrail, ArubaTrailSetup.SceneName);
    [MenuItem(InForest, true)] private static bool ShowForest() => Tick(InForest, StartMenu.Here);

    private static bool Tick(string item, string value)
    {
        Menu.SetChecked(item, EditorPrefs.GetString(StartMenu.StartKey) == value);
        return true;
    }

    [MenuItem("Trailhead/Aruba/Open Settings")]
    public static void OpenSettings()
    {
        Selection.activeObject = ArubaBuilder.Look();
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

        new Builder(ArubaBuilder.Look()).Run(isNew);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        ArubaBuilder.AddToBuild(ScenePath);
    }

    private class Builder : ArubaBuilder
    {
        private readonly ArubaLayout plan;
        private readonly ArubaGround ground;

        internal Builder(ArubaLayout plan)
        {
            this.plan = plan;
            ground = new ArubaGround(plan);
            random = new System.Random(plan.seed + 1);
        }

        protected override float WindTo => plan.windTo;
        protected override float FromWalking(Vector2 p) => ground.FromWalking(p);
        protected override float HeightAt(Vector2 p) => ground.Height(p);

        internal void Run(bool isNew)
        {
            if (isNew) MakeScene();
            MakeMaterials(plan);
            StartFile(ModelPath);

            GameObject old = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o => o.name == RootName);
            if (old != null) Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;

            BuildGround();
            BuildStripes();
            BuildCars();
            MakePlantMeshes(plan.seed, ArubaPlants.Kinds.Concat(ArubaPlants.GapKinds));
            PlacePlants();
            OpenTheBushes();
            ShowPlants();
            // At the edges and between the plants. The asphalt, the path and where the cars drive stay bare.
            GrowGrass(plan, ArubaGround.Land, GrassPath, GrassChance, p => 0.36f + 0.25f * Mathf.InverseLerp(2f, 5f, ground.FromOpen(p)));
            BuildWalls(ArubaGround.Land, ground.Limit);
            MakePassage("Bushes To The Trail", ground.trail[ground.trail.Length - 1] + ground.Inward * 0.5f, ground.Inward, ArubaTrailSetup.SceneName, ArubaTrailSetup.EntranceName);
            BuildClouds();

            Transform player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            Vector2 look = plan.spawnLooksAt - plan.spawn;
            player.SetPositionAndRotation(Drop(plan.spawn) + Vector3.up * 1.03f, Quaternion.Euler(0f, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 0f));
            Object.FindAnyObjectByType<Wind>().direction = plan.windTo;
            Object.FindAnyObjectByType<Wind>().strength = 1f; // the same breeze as in the forest

            EditorUtility.SetDirty(file);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Aruba] Built the parking lot: {plants.Count} plants and stones, in {file.pieces.Length} pieces.");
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

        private float GrassChance(Vector2 p)
        {
            float away = ground.FromOpen(p);
            if (away < -1.6f || away > 6.5f || ground.FromPassage(p) < 0.4f) return 0f;
            ArubaGround.Kind kind = ground.KindAt(p);
            if (kind == ArubaGround.Kind.Road || kind == ArubaGround.Kind.Trail) return 0f;
            if (kind == ArubaGround.Kind.Gravel) return ground.FromRoads(p) < 0.25f ? 0f : 0.22f;
            return away < 0f ? 0.4f * Mathf.InverseLerp(-1.6f, 0f, away) : Mathf.Lerp(0.75f, 1f, away / 1.5f);
        }

        // A dark gap in the thorns at the end of the trail. Behind it the spooky trail begins (see BushPassage).
        // With luck of its own, so nothing else in the lot changes place.
        private void OpenTheBushes()
        {
            System.Random usual = random;
            random = new System.Random(plan.seed + 11);
            Vector2 end = ground.trail[ground.trail.Length - 1], along = ground.Inward, across = new Vector2(-along.y, along.x);

            bool InTheWay(Placed plant)
            {
                Vector2 from = plant.at - end;
                float forward = Vector2.Dot(from, along), aside = Mathf.Abs(Vector2.Dot(from, across));
                return forward > -1.4f && forward < 6f && aside < (forward < 0.4f ? 1.05f : 2f);
            }
            plants.RemoveAll(InTheWay);

            PlantTheGap(end, along);
            random = usual;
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
