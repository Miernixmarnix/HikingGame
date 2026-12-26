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
using Kind = ArubaPlants.Kind;
using Object = UnityEngine.Object;
using Soil = ArubaTrailLayout.Soil;

// The spooky trail behind the bushes at the end of the parking lot's path.
//   Trailhead > Aruba > Build Spooky Trail   - builds everything again from ArubaTrailLayout.asset. The first time it
//                     also makes the scene: the player and the menus come from the parking lot. Only the object
//                     "Spooky Trail" is replaced; your own objects stay.
//   Trailhead > Aruba > Open Trail Settings  - where it goes, how wide and high, and what grows there.
//   Trailhead > Aruba > Trail Look           - daytime or night. Everything in between is in ArubaTrailMood.asset.
//
// Whatever the player can never see from the path is left out: see SeenFromPath.
public static class ArubaTrailSetup
{
    internal const string SceneName = "ArubaTrailScene", EntranceName = "Bushes To The Lot";
    private const string ScenePath = "Assets/Scenes/" + SceneName + ".unity", LotPath = "Assets/Scenes/ArubaStartScene.unity";
    private const string LayoutPath = "Assets/Settings/ArubaTrailLayout.asset", MoodPath = "Assets/Settings/ArubaTrailMood.asset", ProfilePath = "Assets/Settings/ArubaTrailProfile.asset";
    private const string ModelPath = "Assets/Models/Aruba/SpookyTrail.asset", GrassPath = "Assets/Models/Aruba/SpookyTrailGrass.asset";
    private const string RootName = "Spooky Trail", LotRoot = "Parking Lot", Day = "Trailhead/Aruba/Trail Look/Daytime", Night = "Trailhead/Aruba/Trail Look/Night";

    [MenuItem("Trailhead/Aruba/Open Trail Settings")]
    public static void OpenSettings()
    {
        Selection.activeObject = Load<ArubaTrailLayout>(LayoutPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    [MenuItem(Day)] public static void LookDay() => SetDarkness(0f);
    [MenuItem(Night)] public static void LookNight() => SetDarkness(1f);
    [MenuItem(Day, true)] private static bool ShowDay() { Menu.SetChecked(Day, Load<ArubaTrailMood>(MoodPath).darkness <= 0f); return true; }
    [MenuItem(Night, true)] private static bool ShowNight() { Menu.SetChecked(Night, Load<ArubaTrailMood>(MoodPath).darkness >= 1f); return true; }

    private static void SetDarkness(float darkness)
    {
        ArubaTrailMood mood = Load<ArubaTrailMood>(MoodPath);
        Undo.RecordObject(mood, "Trail Look");
        mood.darkness = darkness;
        EditorUtility.SetDirty(mood);
        AssetDatabase.SaveAssetIfDirty(mood);
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();
    }

    [MenuItem("Trailhead/Aruba/Build Spooky Trail")]
    public static void Build()
    {
        Scene open = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || open.isDirty && open.path != ScenePath)
        {
            Debug.LogError("[Aruba] Stop Play mode and save the open scene first.");
            return;
        }

        bool isNew = !File.Exists(ScenePath);
        if (isNew && !AssetDatabase.CopyAsset(LotPath, ScenePath)) return;
        if (open.path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
        new Builder(Load<ArubaTrailLayout>(LayoutPath), ArubaBuilder.Look()).Run(isNew);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        ArubaBuilder.AddToBuild(ScenePath);
    }

    private static T Load<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private class Builder : ArubaBuilder
    {
        private readonly ArubaTrailLayout plan;
        private readonly ArubaLayout look;
        private readonly ArubaTrailGround ground;
        private bool[,] seenFrom;

        internal Builder(ArubaTrailLayout plan, ArubaLayout look)
        {
            this.plan = plan;
            this.look = look;
            ground = new ArubaTrailGround(plan);
            random = new System.Random(plan.seed + 1);
        }

        protected override float WindTo => plan.windTo;
        protected override float FromWalking(Vector2 p) => ground.FromBare(p);
        protected override float HeightAt(Vector2 p) => ground.Height(p);
        protected override (int, int) PieceOf(Placed plant) 
        {
            // Small enough that what is behind the player is not drawn.
            ground.FromPath(plant.at, out int i);
            return (ground.SectionAt(plant.at), (int)(ground.along[i] / (ArubaTrailGround.SectionLength / 2f)));
        }
        protected override bool CanBeTouched(Placed plant) => ground.Limit(plant.at) < 0.5f;

        internal void Run(bool isNew)
        {
            if (isNew) MakeScene();
            MakeMaterials(look);
            StartFile(ModelPath);
            foreach (GameObject old in SceneManager.GetActiveScene().GetRootGameObjects().Where(o => o.name == RootName || o.name == LotRoot).ToArray()) Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;

            List<ArubaTrailGround.Triangle> land = ground.Build();
            ShowGround(land, false);
            MakePlantMeshes(plan.seed, ArubaPlants.Kinds.Concat(ArubaPlants.GapKinds).Concat(ArubaPlants.SpookyKinds));
            PlacePlants();
            int plantsBefore = plants.Count, landBefore = land.Count;
            land = LeaveOutTheUnseen(land);
            Object.DestroyImmediate(groundParts.gameObject);
            ShowGround(land, true);

            ShowPlants();
            GrowGrass(look, ground.land, GrassPath, GrassChance, p => { ground.FromPath(p, out int i); float s = ground.along[i]; return ground.Along(s, e => e.green) * 0.75f + ground.Along(s, e => e.shade) * 0.2f; });
            BuildWalls(ground.land, ground.Limit);
            MakePassage(EntranceName, ground.path[0] + ground.Inward * 0.5f, ground.Inward, "ArubaStartScene", "Bushes To The Trail");
            MakeMood();
            SortIntoSections();

            Transform player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            Vector2 way = ground.Direction(2);
            groundParts = root;
            player.SetPositionAndRotation(Drop(ground.path[0]) + Vector3.up * 1.03f, Quaternion.Euler(0f, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f));
            Object.FindAnyObjectByType<Wind>().direction = plan.windTo;
            Object.FindAnyObjectByType<Wind>().strength = 1f; // the same breeze as in the forest

            EditorUtility.SetDirty(file);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Aruba] Built the spooky trail: {ground.Length:F0} m long and {ground.Height(ground.path[ground.path.Length - 1]) - ground.Height(ground.path[0]):F1} m up. {plants.Count} plants and stones; {plantsBefore - plants.Count} that nobody could see were left out, and {landBefore - land.Count} of {landBefore} pieces of ground.");
        }

        // ---- The scene, only the first time ----

        private void MakeScene()
        {
            Object.FindAnyObjectByType<DayMood>().shadowDistance = 45f;
            Object.FindAnyObjectByType<CameraRenderDistance>().renderDistance = 400f;
            AssetDatabase.CopyAsset("Assets/Settings/ArubaProfile.asset", ProfilePath);
            Object.FindObjectsByType<Volume>().First(v => v.isGlobal).sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            AssetDatabase.CopyAsset("Assets/Materials/SkyAruba.mat", "Assets/Materials/SkyArubaTrail.mat");
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SkyArubaTrail.mat");
            WindGustPlayer gusts = Object.FindAnyObjectByType<WindGustPlayer>();
            gusts.volumeAtCalm = 0.08f;
            gusts.volumeAtExposed = 0.28f;
        }

        // ---- Ground ----

        private void ShowGround(List<ArubaTrailGround.Triangle> land, bool keep)
        {
            groundParts = new GameObject("Ground").transform;
            groundParts.SetParent(root, false);
            foreach (var part in land.GroupBy(t => t.section).OrderBy(g => g.Key))
            {
                LowPoly shape = new LowPoly();
                foreach (ArubaTrailGround.Triangle t in part) shape.Facing(t.a, t.b, t.c, t.Middle + Vector3.down * 500f, t.paint);
                GameObject shown;
                if (keep) shown = Show(shape, $"Ground {part.Key + 1}", groundParts, true);
                else
                {
                    shown = new GameObject("Ground");
                    shown.transform.SetParent(groundParts, false);
                    shown.AddComponent<MeshCollider>().sharedMesh = shape.ToMesh("Ground");
                }
                shown.layer = LayerMask.NameToLayer("Ground");
                shown.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Soil;
            }
            Physics.SyncTransforms();
        }

        // ---- Plants ----

        private void PlacePlants()
        {
            PlantTheGap(ground.path[0], ground.Inward);
            TheEnd();
            LeaningTrees();
            Every(9.5f / plan.deadTrees, 0.75f, (s, side) => 1f, (s, side) => Place(Kind.Snag, Outside(s, side, R(0.45f, 1.3f)), R(0.85f, 1.15f)));
            Every(17f / plan.trees, 0.6f, (s, side) => 1f - ground.Along(s, e => e.trees), (s, side) => Place(Kind.Divi, Outside(s, side, R(0.8f, 1.6f)), R(0.85f, 1.05f)));
            Every(6f / plan.cacti, 0.6f, (s, side) => 1.1f - ground.Along(s, e => e.green), (s, side) => Place(Kind.Column, Outside(s, side, R(0.5f, 1.2f)), R(0.85f, 1.15f)));
            Every(11f, 0.5f, (s, side) => 1f, (s, side) => Place(Kind.Boulder, Outside(s, side, R(0.4f, 0.7f)), R(0.7f, 1f)));
            for (int k = 0; k < ground.steps.Count; k++) Across(k % 3 == 1 ? Kind.Step : Kind.Root, ground.steps[k]);
            Every(8f, 0.5f, (s, side) => side > 0f ? 0f : ground.Along(s, e => e.shade), (s, side) => Across(Kind.Root, s));
            Hedge();
            SmallThings();
            OutOfTheEyes();
        }

        // Leaves may hang close to the path, but not so close that the player looks out from inside them.
        private void OutOfTheEyes()
        {
            const float room = 0.35f;
            Vector3[][] shapes = meshes.Select(m => m.vertices).ToArray();
            for (int k = 0; k < plants.Count; k++)
            {
                Placed plant = plants[k];
                if (plant.kind == Kind.Gap || plant.kind == Kind.Arch || plant.kind == Kind.Root || plant.kind == Kind.Step || plant.kind == Kind.Fallen) continue;
                if (ground.FromPath(plant.at, out int near) > 4f) continue;
                Matrix4x4 stands = Matrix4x4.TRS(Drop(plant.at), Quaternion.Euler(0f, plant.turn, 0f), Vector3.one * plant.size);
                float feet = Drop(ground.path[near]).y, closest = room;
                foreach (Vector3 corner in shapes[plant.mesh])
                {
                    Vector3 p = stands.MultiplyPoint3x4(corner);
                    if (p.y > feet + 0.8f && p.y < feet + 2.3f) closest = Mathf.Min(closest, ground.FromPath(new Vector2(p.x, p.z), out _));
                }
                if (closest >= room) continue;
                plant.at += (plant.at - ground.path[near]).normalized * (room - closest);
                plant.fromWalking = FromWalking(plant.at);
                plants[k] = plant;
            }
        }

        private delegate float Chance(float s, float side);

        // On both sides, about every so many meters.
        private void Every(float distance, float uneven, Chance chance, Action<float, float> place)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                for (float s = R(3f, 3f + distance); s < ground.Length - 3f; s += distance * R(1f - uneven, 1f + uneven)) if (random.NextDouble() < chance(s, side)) place(s, side);
            }
        }

        // This far behind the invisible wall, beside the path.
        private Vector2 Outside(float s, float side, float behind)
        {
            int i = ground.IndexAt(s);
            float away = ground.Half(i) + plan.border + behind;
            Vector2 p = ground.Beside(i, side * away);
            for (int k = 0; k < 40 && ground.Limit(p) < behind; k++) p = ground.Beside(i, side * (away += 0.25f));
            return p;
        }

        private void Across(Kind kind, float s)
        {
            Vector2 way = ground.Direction(ground.IndexAt(s));
            Place(kind, ground.path[ground.IndexAt(s)], ground.Half(ground.IndexAt(s)) / 0.62f * R(0.95f, 1.1f), Mathf.Repeat(Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg + R(-14f, 14f), 360f), -1, true);
        }

        // From both sides over the path, close together where it is dark.
        private void LeaningTrees()
        {
            float side = 1f;
            for (float s = 5f; s < ground.Length - 4f; s += R(0.8f, 1.2f) * Mathf.Lerp(19f, 2.7f, Mathf.Pow(ground.Along(s, e => e.trees), 0.6f)) / plan.trees)
            {
                side = -side;
                int i = ground.IndexAt(s);
                if (ArubaGround.DistanceToArea(ground.open, ground.path[i]) < 1.5f) continue;
                Vector2 foot = Outside(s, side, R(0.2f, 0.5f)), to = ground.path[i] - foot;
                float turn = Mathf.Repeat(Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg + R(-24f, 24f), 360f);
                bool dead = random.NextDouble() < 0.27f * plan.deadTrees;
                Place(Kind.Arch, foot, Mathf.Clamp(to.magnitude / 2.5f, 0.95f, 1.2f) * R(0.96f, 1.08f), turn, dead ? 4 : random.Next(4), true);
            }
        }

        // Right behind the invisible wall, all around: so dense that nobody looks for a way through. Behind that only two
        // simple rows.
        private void Hedge()
        {
            foreach ((float behind, float every, int row) in new[] { (0.55f, 0.78f, 0), (1.7f, 1.25f, 1), (3.5f, 1.9f, 2) })
            {
                float left = 0f;
                foreach ((Vector2 a, Vector2 b) in ArubaGround.Border(ground.land, p => ground.Limit(p) - behind))
                {
                    float length = Vector2.Distance(a, b);
                    for (; left < length; left += every * R(0.8f, 1.2f))
                    {
                        Vector2 p = Vector2.Lerp(a, b, left / length) + new Vector2(R(-0.25f, 0.25f), R(-0.25f, 0.25f)) * (1f + row);
                        if (ground.FromPassage(p) < 0.5f || ground.Limit(p) < behind * 0.55f) continue;
                        ground.FromPath(p, out int i);
                        float green = ground.Along(ground.along[i], e => e.green), chance = (float)random.NextDouble();
                        // To the north-west of the first part it is drier.
                        if (ground.along[i] < 45f && Vector2.Dot(p - ground.path[i], new Vector2(-1f, 0.4f)) < 0f == false) green *= 0.35f;
                        if (row == 0) Thorns(p, green, chance);
                        else if (row == 1)
                        {
                            Kind kind = chance < 0.25f + 0.5f * green ? Kind.Leafy : chance < 0.9f ? Kind.Kwihi : Kind.DryShrub;
                            Place(kind, p, R(0.75f, 1f), -1f, kind == Kind.DryShrub ? 2 : -1, true);
                        }
                        else Place(chance < 0.45f ? Kind.RoundBush : Kind.Leafy, p, chance < 0.45f ? R(0.75f, 0.95f) : R(0.95f, 1.25f), -1f, -1, true);
                    }
                    left -= length;
                }
            }
        }

        private void Thorns(Vector2 p, float green, float chance)
        {
            float pears = 0.24f * plan.cacti * (1.3f - green), leaves = 0.2f * green;
            if (chance < pears) Place(Kind.PricklyPear, p, R(1f, 1.35f), -1f, random.Next(2, 6), true);
            else if (chance < pears + leaves) Place(Kind.Leafy, p, R(0.5f, 0.68f), -1f, -1, true);
            else if (random.NextDouble() < green + 0.15f) Place(Kind.Shrub, p, R(0.95f, 1.3f) * plan.shrubs, -1f, random.Next(1, 4), true);
            else Place(Kind.DryShrub, p, R(1f, 1.4f) * plan.shrubs, -1f, random.Next(1, 3), true);
        }

        // Between the path and the wall: low enough to look over, and nothing to walk into.
        private void SmallThings()
        {
            for (int k = 0; k < ground.Length * 3.4f; k++)
            {
                int i = random.Next(ground.path.Length);
                Vector2 p = ground.Beside(i, (random.Next(2) * 2 - 1) * (ground.Half(i) + R(0.05f, plan.border + 0.2f)));
                float away = ground.FromBare(p), green = ground.Along(ground.along[i], e => e.green), chance = (float)random.NextDouble();
                if (away < 0.12f || ground.FromPassage(p) < 0.3f || ground.along[i] < 1.5f) continue;
                if (chance < 0.2f) Place(Kind.Stone, p);
                else if (chance < 0.27f) Place(Kind.Branch, p, R(0.6f, 1f));
                else if (away < 0.35f) continue;
                else if (chance < 0.27f + 0.3f * (1f - green) * plan.cacti) Place(random.Next(5) == 0 ? Kind.Melon : Kind.SmallPear, p, R(0.7f, 1.05f));
                else if (chance < 0.6f) Place(Kind.Aloe, p, R(0.7f, 1.1f));
                else Place(random.NextDouble() < green ? Kind.Shrub : Kind.DryShrub, p, R(0.38f, 0.55f) * plan.shrubs, -1f, 0);
            }
        }

        // A dead tree fell across the path, and the thorns grew around it. The path only gets narrower and stops, so it
        // can go on later.
        private void TheEnd()
        {
            int last = ground.path.Length - 1;
            Vector2 way = ground.Direction(last), across = new Vector2(-way.y, way.x);
            Vector2 At(float forward, float aside) => ground.path[last] + way * forward + across * aside;
            float turn = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
            Place(Kind.Fallen, At(1.35f, 0.2f), 1f, Mathf.Repeat(turn + 12f, 360f), 1, true);
            Place(Kind.Snag, At(2.2f, -1.7f), 1.1f, -1f, 3, true);
            Place(Kind.Boulder, At(1.9f, 1.3f), 0.8f, 40f, 3, true);
            Place(Kind.Boulder, At(2.4f, -0.4f), 0.75f, 160f, 2, true);
            Place(Kind.Arch, At(2.3f, 1.9f), 1.1f, Mathf.Repeat(turn + 200f, 360f), 4, true);
            Place(Kind.PricklyPear, At(2.9f, 0.7f), 1.3f, -1f, 5, true);
            Place(Kind.PricklyPear, At(2.7f, -1.1f), 1.2f, -1f, 4, true);
        }

        private float GrassChance(Vector2 p)
        {
            float away = ground.FromBare(p);
            if (away < -0.25f || away > 4.5f || ground.FromPassage(p) < 0.4f) return 0f;
            ground.FromPath(p, out int i);
            if (away < 0f && ground.SoilAt(ground.along[i]) != Soil.Overgrown || !Physics.Raycast(new Vector3(p.x, 60f, p.y), Vector3.down, 120f, LayerMask.GetMask("Ground"))) return 0f;
            float green = ground.Along(ground.along[i], e => e.green);
            return (away < 0f ? 0.35f : Mathf.Lerp(0.6f, 1f, away / 0.8f)) * Mathf.Lerp(0.75f, 1.1f, green) * plan.grass;
        }

        // ---- Only what can be seen ----

        private List<ArubaTrailGround.Triangle> LeaveOutTheUnseen(List<ArubaTrailGround.Triangle> land)
        {
            using SeenFromPath view = new SeenFromPath();
            int[] three = { 0, 1, 2 };
            List<int> section = new List<int> { 0 };
            foreach (ArubaTrailGround.Triangle t in land)
            {
                view.Add(new[] { t.a, t.b, t.c }, three, Matrix4x4.identity);
                section.Add(t.section);
            }
            var shapes = meshes.Select(m => (m.vertices, m.triangles)).ToArray();
            foreach (Placed plant in plants)
            {
                view.Add(shapes[plant.mesh].vertices, shapes[plant.mesh].triangles, Matrix4x4.TRS(Drop(plant.at), Quaternion.Euler(0f, plant.turn, 0f), Vector3.one * plant.size));
                section.Add(ground.SectionAt(plant.at));
            }

            // Everywhere the player can stand, and at the top of a jump.
            List<Vector3> eyes = new List<Vector3>();
            void Eye(Vector2 p)
            {
                if (ground.Limit(p) > -0.4f) return;
                Vector3 feet = Drop(p);
                eyes.Add(feet + Vector3.up * 1.45f);
                eyes.Add(feet + Vector3.up * 2.75f);
            }
            for (float s = 0f; s < ground.Length; s += 1.4f)
            {
                int i = ground.IndexAt(s);
                foreach (float side in new[] { -1f, 0f, 1f }) Eye(ground.Beside(i, side * (ground.Half(i) + plan.border - 0.5f)));
            }
            Rect more = Rect.MinMaxRect(ground.open.Concat(ground.side).Min(p => p.x) - 2f, ground.open.Concat(ground.side).Min(p => p.y) - 2f, ground.open.Max(p => p.x) + 5f, ground.open.Max(p => p.y) + 2f);
            for (float x = more.xMin; x < more.xMax; x += 1.3f) for (float y = more.yMin; y < more.yMax; y += 1.3f) Eye(new Vector2(x, y));
            Eye(ground.path[0] + ground.Inward * 0.8f);
            int[] eyeSection = eyes.Select(e => ground.SectionAt(new Vector2(e.x, e.z))).ToArray();

            seenFrom = new bool[ground.Sections, ground.Sections];
            int[] most = view.Look(eyes, (eye, thing) => seenFrom[eyeSection[eye], section[thing]] = true);

            // The ground also keeps the pieces next to one that is seen, so there is never a gap.
            HashSet<Vector3> corners = new HashSet<Vector3>();
            for (int k = 0; k < land.Count; k++) if (most[k + 1] > 0) corners.UnionWith(new[] { land[k].a, land[k].b, land[k].c });
            int first = land.Count + 1;
            List<Placed> kept = plants.Where((p, k) => most[first + k] >= 3).ToList();
            plants.Clear();
            plants.AddRange(kept);
            return land.Where(t => t.away < plan.borderAtOpenPlace + 0.5f || corners.Contains(t.a) || corners.Contains(t.b) || corners.Contains(t.c)).ToList();
        }

        // Every section of the trail in one object, so TrailMood can hide those that can't be seen.
        private void SortIntoSections()
        {
            Transform[] sections = Enumerable.Range(0, ground.Sections).Select(i => new GameObject($"Section {i + 1}").transform).ToArray();
            foreach (Transform section in sections) section.SetParent(root, false);

            foreach (Transform part in groundParts.Cast<Transform>().ToArray()) part.SetParent(sections[int.Parse(part.name.Split(' ')[1]) - 1], true);
            Object.DestroyImmediate(groundParts.gameObject);
            // The plants of a section are a few pieces in the file.
            Object.DestroyImmediate(root.Find("Plants").gameObject);
            for (int k = 0; k < file.pieces.Length; k++)
            {
                Vector3 at = file.pieces[k].plants[0].position;
                DrawPlants(sections[ground.SectionAt(new Vector2(at.x, at.z))], k);
            }

            TrailMood mood = root.GetComponentInChildren<TrailMood>();
            mood.sections = sections;
            mood.sectionLength = ArubaTrailGround.SectionLength;
            // The neighbors always stay, for their shadows.
            mood.visible = sections.Select((_, from) => new string(sections.Select((_, to) => Mathf.Abs(from - to) <= 1 || seenFrom[from, to] ? '1' : '0').ToArray())).ToArray();
        }

        // ---- Light, haze and sounds ----

        private void MakeMood()
        {
            const string hazePath = "Assets/Materials/M_TrailHaze.mat";
            Material haze = AssetDatabase.LoadAssetAtPath<Material>(hazePath);
            if (haze == null)
            {
                haze = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_NightFog.mat"));
                haze.SetFloat("_Ceiling", 1.6f);
                haze.SetFloat("_PatchSize", 17f);
                haze.SetFloat("_Reach", 45f);
                haze.SetFloat("_Bands", 0f);
                AssetDatabase.CreateAsset(haze, hazePath);
            }
            haze.SetFloat("_Steps", 8f); // it is so thin that this looks the same as the 18 of the night

            GameObject made = new GameObject("Trail Mood", typeof(MeshFilter), typeof(MeshRenderer));
            made.SetActive(false);
            made.transform.SetParent(root, false);
            made.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ScreenTriangle.asset");
            MeshRenderer renderer = made.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = haze;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            TrailMood mood = made.AddComponent<TrailMood>();
            mood.mood = Load<ArubaTrailMood>(MoodPath);
            mood.player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            mood.sun = RenderSettings.sun;
            mood.volume = Object.FindObjectsByType<Volume>().First(v => v.isGlobal);
            DayMoodSetup.Effect<ColorAdjustments>(mood.volume.sharedProfile);
            DayMoodSetup.Effect<Vignette>(mood.volume.sharedProfile);
            mood.sky = RenderSettings.skybox;
            mood.haze = haze;
            mood.placeDistance = 2f;
            float[] every = Enumerable.Range(0, Mathf.CeilToInt(ground.Length / mood.placeDistance)).Select(k => k * mood.placeDistance).ToArray();
            mood.places = every.Select(s => Drop(ground.path[ground.IndexAt(s)], 1f)).ToArray();
            mood.shades = every.Select(s => ground.Along(s, e => e.shade)).ToArray();

            TrailSounds sounds = made.AddComponent<TrailSounds>();
            sounds.mood = mood;
            sounds.player = mood.player;
            sounds.ambience = Object.FindAnyObjectByType<AmbienceDirector>();
            sounds.birds.clips = LoadSounds("Bird");
            sounds.creaks.clips = LoadSounds("Creak");
            sounds.rustles.clips = LoadSounds("Rustle");
            made.SetActive(true);
        }
    }
}
