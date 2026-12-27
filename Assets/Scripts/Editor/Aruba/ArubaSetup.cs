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
    private const string RootName = "Parking Lot", InLot = "Trailhead/New Hikes Start In/Parking Lot", InTrail = "Trailhead/New Hikes Start In/Spooky Trail", InClimb = "Trailhead/New Hikes Start In/Climb", InForest = "Trailhead/New Hikes Start In/Forest";

    // What the new scene takes over from the day scene.
    private static readonly string[] Kept = { "Directional Light", "Global Volume", "EventSystem", "Canvas", "Player", "AmbienceSystem", "SaveSystem", "InventoryUI", "PauseMenu", "Wind" };

    [MenuItem(InLot)] private static void StartInLot() => EditorPrefs.DeleteKey(StartMenu.StartKey);
    [MenuItem(InTrail)] private static void StartInTrail() => EditorPrefs.SetString(StartMenu.StartKey, ArubaTrailSetup.SceneName);
    [MenuItem(InClimb)] private static void StartInClimb() => EditorPrefs.SetString(StartMenu.StartKey, TestStart.Climb);
    [MenuItem(InForest)] private static void StartInForest() => EditorPrefs.SetString(StartMenu.StartKey, StartMenu.Here);

    [MenuItem(InLot, true)] private static bool ShowLot() => Tick(InLot, "");
    [MenuItem(InTrail, true)] private static bool ShowTrail() => Tick(InTrail, ArubaTrailSetup.SceneName);
    [MenuItem(InClimb, true)] private static bool ShowClimb() => Tick(InClimb, TestStart.Climb);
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
        private static readonly string[] Gear = { "Backpack_A", "WalkingStick_A", "PocketKnife_A" };
        private readonly Dictionary<string, (Vector3, Quaternion)> gear = new Dictionary<string, (Vector3, Quaternion)>(); // where it was on the jeep

        internal Builder(ArubaLayout plan)
        {
            this.plan = plan;
            ground = new ArubaGround(plan);
            random = new System.Random(plan.seed + 1);
        }

        protected override float WindTo => plan.windTo;
        protected override float FromWalking(Vector2 p) => ground.Limit(p);
        protected override bool CanBeTouched(Placed plant) => plant.fromWalking < 1.8f;
        protected override float HeightAt(Vector2 p) => ground.Height(p);

        // From where a hike begins, the sun comes up above low shrubs.
        // Nor does anything tall grow into the crown of the big tree.
        protected override bool InTheView(Vector2 at)
        {
            float lean = plan.bigTreeLeans * Mathf.Deg2Rad;
            if ((at - plan.bigTree - new Vector2(Mathf.Sin(lean), Mathf.Cos(lean)) * 2.2f).magnitude < 6.2f * plan.bigTreeSize) return true;
            float to = Load<ArubaDayLooks>(DayPath).sunriseFrom * Mathf.Deg2Rad;
            Vector2 way = new Vector2(Mathf.Sin(to), Mathf.Cos(to)), from = at - plan.start;
            float forward = Vector2.Dot(from, way);
            return forward > 9f && Mathf.Abs(from.x * way.y - from.y * way.x) < 2.5f + forward * 0.13f;
        }

        internal void Run(bool isNew)
        {
            if (isNew) MakeScene();
            MakeMaterials(plan);
            StartFile(ModelPath);

            GameObject old = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o => o.name == RootName);
            Transform oldJeep = old != null ? old.transform.Find("Blue Jeep") : null;
            if (oldJeep != null)
            {
                foreach (GameObject one in SceneManager.GetActiveScene().GetRootGameObjects().Where(o => Gear.Contains(o.name)))
                    gear[one.name] = (oldJeep.InverseTransformPoint(one.transform.position), Quaternion.Inverse(oldJeep.rotation) * one.transform.rotation);
            }
            if (old != null) Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;

            BuildGround();
            BuildStripes();
            BuildJeep();
            PlaceEntrance();
            MakePlantMeshes(plan.seed, ArubaPlants.Kinds.Concat(ArubaPlants.GapKinds));
            PlacePlants();
            OpenTheBushes();
            ShowPlants();
            // At the edges and between the plants. The asphalt, the path and where people drive stay bare.
            GrowGrass(plan, new[] { ArubaGround.Land }, GrassPath, GrassChance, p => 0.36f + 0.25f * Mathf.InverseLerp(2f, 5f, ground.FromOpen(p)));
            BuildWalls(ArubaGround.Land, ground.Limit);
            PlaceThoughts();
            BushPassage passage = MakePassage("Bushes To The Trail", ground.trail[ground.trail.Length - 1] + ground.Inward * 0.5f, ground.Inward, ArubaTrailSetup.SceneName, ArubaTrailSetup.EntranceName);
            passage.firstTime = ThoughtBorderSetup.Line("Alright, let's hike this trail.", "AlrightLetsHikeThisTrail");
            passage.onceAs = "said-lets-hike";
            CloseWithoutGear(passage);
            MakeWalkable(ArubaGround.Land, ground.Limit);
            ArubaDay day = MakeDay(null);
            day.lamp = ArubaJeep.MakeLamp(root.Find("Blue Jeep"));
            MakeAnimals(day);
            FindLandings(p => ground.FromRoads(p) > 1.2f && ArubaGround.DistanceToArea(plan.lot, p) < -1.3f && (p - plan.jeep).magnitude > 4.5f && (p - plan.start).magnitude > 6f);
            MakeFlock(new Vector2(8.5f, -6.3f), 4);
            MakeLizards(new[] { new Vector2(17.5f, -4.6f), new Vector2(-6f, 10f), new Vector2(28f, -3f) }, p => ground.FromWalking(p) < 0.4f && ground.FromRoads(p) > 0.4f);

            Transform player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            Vector2 look = plan.startLooksAt - plan.start;
            player.SetPositionAndRotation(Drop(plan.start) + Vector3.up * 1.03f, Quaternion.Euler(0f, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 0f));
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
            sun.useColorTemperature = false;
            RenderSettings.sun = sun;
            // The ribs of the cacti are thin: with the normal bias their shadows get holes.
            sun.GetUniversalAdditionalLightData().usePipelineSettings = false;
            sun.shadowBias = 0.6f;
            sun.shadowNormalBias = 0.25f;

            const string look = "Assets/Settings/ArubaProfile.asset";
            AssetDatabase.CopyAsset("Assets/Settings/DayCycleMiddayProfile.asset", look);
            Object.FindObjectsByType<Volume>().First(v => v.isGlobal).sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(look);
            new GameObject("DayMood").AddComponent<DayMood>();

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
            LandMesh land = ground.Build();
            foreach (ArubaGround.Kind kind in Enum.GetValues(typeof(ArubaGround.Kind)))
            {
                GameObject shown = ShowLand(land, (int)kind, kind.ToString(), kind == ArubaGround.Kind.Road ? SurfaceType.Surface.Rock : SurfaceType.Surface.Soil, true);
                shown.GetComponent<MeshRenderer>().shadowCastingMode = kind == ArubaGround.Kind.Scrub ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            Physics.SyncTransforms();
        }

        // Paint on the road: thin strips just above the ground.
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
            // So low that its shadow is only a row of teeth along the edge.
            painted.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            painted.layer = LayerMask.NameToLayer("Ground");
            painted.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Rock;
        }

        private void BuildJeep()
        {
            Vector2 nose = new Vector2(Mathf.Sin(plan.jeepTurn * Mathf.Deg2Rad), Mathf.Cos(plan.jeepTurn * Mathf.Deg2Rad)), right = new Vector2(nose.y, -nose.x);
            Vector3 Wheel(float forward, float aside) => Drop(plan.jeep + nose * forward + right * aside);
            Vector3 front = (Wheel(ArubaJeep.FrontAxle, ArubaJeep.HalfTrack) + Wheel(ArubaJeep.FrontAxle, -ArubaJeep.HalfTrack)) * 0.5f, back = (Wheel(ArubaJeep.RearAxle, ArubaJeep.HalfTrack) + Wheel(ArubaJeep.RearAxle, -ArubaJeep.HalfTrack)) * 0.5f;
            GameObject jeep = ArubaJeep.Make(file, root, world);
            jeep.transform.SetPositionAndRotation(Vector3.LerpUnclamped(back, front, -ArubaJeep.RearAxle / (ArubaJeep.FrontAxle - ArubaJeep.RearAxle)) + Vector3.down * 0.02f, Quaternion.LookRotation(front - back));
            Physics.SyncTransforms();
            ArubaJeep.PlaceGear(jeep.transform, gear, p => Drop(p));

            Objectives objectives = Object.FindAnyObjectByType<Objectives>(FindObjectsInactive.Include);
            if (objectives.list.Count > 0) return;
            objectives.list.Add(new Objectives.Objective { id = "find-backpack", text = "Find your backpack", goal = Objectives.Goal.HasBackpack });
            objectives.list.Add(new Objectives.Objective { id = "pick-up-knife", text = "Pick up your knife", goal = Objectives.Goal.CarriesItem, item = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gear/PocketKnife_A.prefab").GetComponent<ThrowableItem>() });
            EditorUtility.SetDirty(objectives);
        }

        // Where the player doesn't want to go on along a road. The texts are in the prefab.
        private void PlaceThoughts()
        {
            Transform all = new GameObject("Road Ends").transform;
            all.SetParent(root, false);
            foreach ((Vector2 at, Vector2 onward) in ground.ends)
            {
                GameObject border = (GameObject)PrefabUtility.InstantiatePrefab(ThoughtBorderSetup.Prefab(), all);
                border.name = "Thought Border " + (Mathf.Abs(onward.x) < 0.5f && onward.y > 0f ? "North" : at.x < plan.jeep.x ? "West" : "East");
                border.transform.SetPositionAndRotation(Drop(at), Quaternion.LookRotation(new Vector3(onward.x, 0f, onward.y)));
            }

            // What the player says on the way to the trail, in Marnix's own voice.
            ThoughtBorderSetup.MakeVoice();
            Transform voices = new GameObject("Voice").transform;
            voices.SetParent(root, false);
            voices.gameObject.AddComponent<HikeStart>();
            SignLook look = new GameObject("Look At The Sign").AddComponent<SignLook>();
            look.transform.SetParent(voices, false);
            look.transform.SetPositionAndRotation(Drop(plan.trailSign, 1.42f), Quaternion.Euler(0f, plan.trailSignTurn, 0f));
            look.line = ThoughtBorderSetup.Line("A trail called HIXZ Trail.", "ATrailCalledHIXZTrail");
        }

        // Without the backpack the player stops in front of the bushes, and a line on the ground shows where it is.
        private void CloseWithoutGear(BushPassage passage)
        {
            const float stop = 0.35f, wide = 7f; // meters
            passage.needsBackpack = true;
            HikeStartSetup.MakeSettings();

            GearGate gate = new GameObject("Gear Gate").AddComponent<GearGate>();
            gate.transform.SetParent(root, false);
            gate.transform.SetPositionAndRotation(passage.transform.TransformPoint(0f, 0f, stop), passage.transform.rotation);
            gate.lines = new[] { ThoughtBorderSetup.Line("I should really grab my gear first.", "GrabMyGearFirst 1"), ThoughtBorderSetup.Line("I should grab my gear first.", "GrabMyGearFirst 2") };
            gate.width = wide;
            gate.slowDown = 2f;
            gate.quiet = 12f;

            // Half the player behind where they stop.
            BoxCollider wall = new GameObject("Wall") { layer = 2 }.AddComponent<BoxCollider>(); // Ignore Raycast
            wall.transform.SetParent(gate.transform, false);
            wall.transform.localPosition = new Vector3(0f, 5f, 0.8f);
            wall.size = new Vector3(wide, 16f, 0.5f);
            wall.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/PM_SlipperyProp.physicMaterial");
            gate.wall = wall;

            gate.line = new GameObject("Line To The Gear", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<GearLine>();
            gate.line.transform.SetParent(root, false);
            MeshRenderer shown = gate.line.GetComponent<MeshRenderer>();
            shown.sharedMaterial = GetMaterial("M_GearLine", () => new Material(Shader.Find("Trailhead/Gear Line")));
            shown.shadowCastingMode = ShadowCastingMode.Off;
            // Along the path, up to where the open lot begins. From there it finds its own way.
            gate.line.path = ground.trail.Reverse().SkipWhile(p => (p - ground.trail[ground.trail.Length - 1]).magnitude < 0.3f).Select(p => Drop(p)).ToArray();
        }

        // The big tree (the round green spot of the satellite picture) and the sign on the other side of the path.
        private void PlaceEntrance()
        {
            Transform Stand(string path, Vector2 at, float turn, float size, float free)
            {
                GameObject one = (GameObject)PrefabUtility.InstantiatePrefab(ArubaEntrance.Prefab(path), root);
                one.transform.SetPositionAndRotation(Drop(at), Quaternion.Euler(0f, turn, 0f));
                one.transform.localScale = Vector3.one * size;
                keepFree.Add((at, free));
                return one.transform;
            }
            Stand(ArubaEntrance.TreePath, plan.bigTree, plan.bigTreeLeans, plan.bigTreeSize, 1.9f);
            Stand(ArubaEntrance.SignPath, plan.trailSign, plan.trailSignTurn, 1f, 1.5f).rotation *= Quaternion.Euler(1f, 0f, -1.5f);
            // Nothing grows between the sign and who reads it.
            Vector2 toReader = -new Vector2(Mathf.Sin(plan.trailSignTurn * Mathf.Deg2Rad), Mathf.Cos(plan.trailSignTurn * Mathf.Deg2Rad));
            for (int i = 1; i <= 3; i++) keepFree.Add((plan.trailSign + toReader * i * 1.2f, 1.2f));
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
                if (IsHard(kind))
                {
                    // Between everything hard there is room to walk, so nobody gets stuck in the bushes. The bank is thick.
                    float limit = ground.Limit(p);
                    if (limit < 0.2f && plants.Any(o => IsHard(o.kind) && (o.at - p).sqrMagnitude < 5.3f)) continue;
                }
                Place(kind, p);
            }
        }

        private static bool IsHard(Kind kind) => kind <= Kind.Bare || kind == Kind.RoundBush || kind == Kind.Column || kind == Kind.PricklyPear || kind == Kind.Boulder;

        private void PlacePlants()
        {
            // Pale boulders and a cactus at the foot of the big tree, on the side of the road.
            var free = keepFree.ToArray();
            keepFree.Clear();
            foreach ((Kind kind, float x, float y, float size, float turn, int variant) in new[] { (Kind.Boulder, 1.5f, -0.75f, 0.72f, 40f, 1), (Kind.Boulder, -1.25f, -1f, 0.5f, 150f, 3), (Kind.Boulder, 0.45f, -1.55f, 0.42f, 260f, 2), (Kind.Column, 2.7f, 0.05f, 0.62f, 90f, 3), (Kind.PricklyPear, 2.4f, -1.6f, 0.8f, 10f, 2) })
                Place(kind, plan.bigTree + new Vector2(x, y) * plan.bigTreeSize, size, turn, variant, true);
            keepFree.AddRange(free);

            // The dense corner between the side road and the lot.
            foreach (Vector2 p in new[] { new Vector2(-19f, 16.5f), new Vector2(-14.5f, 14.5f), new Vector2(-14f, 19.5f), new Vector2(-8.5f, 14.6f), new Vector2(-9f, 20f), new Vector2(-3f, 13.6f) }) Place(random.Next(3) == 0 ? Kind.Kwihi : Kind.Leafy, p, 1.1f);
            // Divi-divi trees where everybody sees them: beside the lot, over the start of the trail, and across the roads.
            Place(Kind.Divi, new Vector2(10.5f, 1.4f), 1.12f, plan.windTo, 2);
            Place(Kind.Divi, new Vector2(26.4f, 0.4f), 1.05f, plan.windTo - 6f, 1);
            Place(Kind.Divi, new Vector2(-40f, 1.5f), 1.1f, plan.windTo + 5f, 3);
            Place(Kind.Divi, new Vector2(-9f, -17.5f), 1.1f, plan.windTo + 4f, 3);
            Place(Kind.Column, new Vector2(15.5f, -1.5f), 1.05f, -1f, 3);
            Place(Kind.Column, new Vector2(3f, -16.8f), 1.1f, -1f, 4);
            DeadEnd();

            float Patch(Vector2 p, float size, float offset) => Mathf.PerlinNoise((p.x + 500f) / size + offset, (p.y + 500f + plan.seed % 50) / size + offset);
            bool ByTrail(Vector2 p) => p.x > 19f && ground.FromTrail(p) < 6f;
            bool TrailStart(Vector2 p) => p.x > 14f && p.x < 24f && ground.FromTrail(p) < 2.6f;

            // The bank where the bushes end: rocks, cacti and thorns in front, and behind them it is dense down to the
            // ground, so nobody can look through to where the land ends.
            float In(Vector2 p) => ground.Limit(p);
            Scatter(8f, Kind.RoundBush, (p, away) => In(p) < 2.6f ? 0f : 1f);
            Scatter(8f, Kind.Leafy, (p, away) => In(p) < 2f ? 0f : 0.9f * plan.trees);
            Scatter(3f, Kind.Boulder, (p, away) => In(p) < 0.25f || In(p) > 1.8f ? 0f : 0.35f);
            Scatter(3f, Kind.Column, (p, away) => In(p) < 0.5f || In(p) > 2.4f ? 0f : 0.35f);
            Thorns();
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
            for (int i = 0; i < 1500; i++)
            {
                Vector2 p = new Vector2(R(-26f, 35f), R(-12f, 15f));
                ArubaGround.Kind kind = ground.KindAt(p);
                float edge = Mathf.Abs(ground.FromTrail(p)), often = kind == ArubaGround.Kind.Gravel ? 0.7f : edge < 0.5f ? 0.9f : kind == ArubaGround.Kind.Sand ? 0.22f : 0f;
                if (random.NextDouble() < often * Mathf.InverseLerp(0.25f, 0.6f, Patch(p, 4f, 17f)) && ground.FromRoads(p) > 0.45f) Place(Kind.Pebbles, p, R(0.7f, 1.35f));
            }
            Scatter(0.6f, Kind.Stone, (p, away) => away > 7f || ground.KindAt(p) == ArubaGround.Kind.Trail && random.Next(5) > 0 ? 0f : away > -0.7f ? 0.3f : 0.02f);
        }

        // Thorns and cacti all along the bank, under and between what is taller, so close together that it is clearly the end.
        private void Thorns()
        {
            Rect land = ArubaGround.Land;
            Vector2[] tall = plants.Where(p => IsHard(p.kind)).Select(p => p.at).ToArray();
            Dictionary<Vector2Int, List<Vector2>> near = new Dictionary<Vector2Int, List<Vector2>>();
            for (int i = 0; i < 9f * land.width * land.height; i++)
            {
                Vector2 p = new Vector2(R(land.xMin, land.xMax), R(land.yMin, land.yMax));
                float away = ground.FromOpen(p), limit = away < 0.5f || away > plan.plantDepth ? -1f : ground.Limit(p);
                if (limit < 0.15f || limit > 2.8f || ground.FromPassage(p) < 2.2f) continue;
                Vector2Int square = Vector2Int.FloorToInt(p);
                bool free = true;
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (near.TryGetValue(square + new Vector2Int(x, y), out List<Vector2> others) && others.Any(o => (o - p).sqrMagnitude < 0.95f)) free = false;
                if (!free || tall.Any(t => (t - p).sqrMagnitude < 0.9f)) continue;
                if (!near.TryGetValue(square, out List<Vector2> own)) near[square] = own = new List<Vector2>();
                own.Add(p);
                int luck = random.Next(20);
                Kind kind = luck < 9 ? Kind.PricklyPear : luck < 14 ? Kind.Shrub : luck < 18 ? Kind.DryShrub : luck < 19 || limit < 0.6f ? Kind.SmallPear : Kind.Column;
                Place(kind, p, R(0.8f, 1.2f), -1f, -1, true);
            }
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
    }
}
