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
//   Trailhead > Aruba > Open Trail Darkness  - how dark and scary the shady part gets: the slider Darkness.
//
// Whatever the player can never see from the path is left out: see SeenFromPath.
public static class ArubaTrailSetup
{
    internal const string SceneName = "ArubaTrailScene", EntranceName = "Bushes To The Lot";
    private const string ScenePath = "Assets/Scenes/" + SceneName + ".unity", LotPath = "Assets/Scenes/ArubaStartScene.unity";
    private const string LayoutPath = "Assets/Settings/ArubaTrailLayout.asset", MoodPath = "Assets/Settings/ArubaTrailMood.asset", ProfilePath = "Assets/Settings/ArubaTrailProfile.asset";
    private const string ModelPath = "Assets/Models/Aruba/SpookyTrail.asset", GrassPath = "Assets/Models/Aruba/SpookyTrailGrass.asset";
    private const string RootName = "Spooky Trail", LotRoot = "Parking Lot";

    [MenuItem("Trailhead/Aruba/Open Trail Settings")]
    public static void OpenSettings()
    {
        Selection.activeObject = Load<ArubaTrailLayout>(LayoutPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    [MenuItem("Trailhead/Aruba/Open Trail Darkness")]
    public static void OpenMood()
    {
        Selection.activeObject = Load<ArubaTrailMood>(MoodPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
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
        ArubaLayout look = ArubaBuilder.Look();
        look.CompleteColors();
        new Builder(Load<ArubaTrailLayout>(LayoutPath), look).Run(isNew);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        ArubaBuilder.AddToBuild(ScenePath);
    }

    private static T Load<T>(string path) where T : ScriptableObject => ArubaBuilder.Load<T>(path);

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
            ground = new ArubaTrailGround(plan, look);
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

            LandMesh land = ground.Build();
            ShowGround(land, false);
            MakePlantMeshes(plan.seed, ArubaPlants.Kinds.Concat(ArubaPlants.GapKinds).Concat(ArubaPlants.SpookyKinds));
            PlacePlants();
            int plantsBefore = plants.Count, landBefore = land.triangles.Count;
            LeaveOutTheUnseen(land);
            Object.DestroyImmediate(groundParts.gameObject);
            ShowGround(land, true);

            ShowPlants();
            GrowGrass(look, ground.land, GrassPath, GrassChance, p => { ground.FromPath(p, out int i); float s = ground.along[i]; return ground.Along(s, e => e.green) * 0.75f + ground.Along(s, e => e.shade) * 0.2f; });
            BuildWalls(ground.land, ground.Limit);
            MakePassage(EntranceName, ground.path[0] + ground.Inward * 0.5f, ground.Inward, "ArubaStartScene", "Bushes To The Trail");
            MakeWalkable(ground.land, ground.Limit);
            PlaceAnimals(MakeMood());
            SortIntoSections();

            Transform player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            Vector2 way = ground.Direction(2);
            groundParts = root;
            player.SetPositionAndRotation(Drop(ground.path[0]) + Vector3.up * 1.03f, Quaternion.Euler(0f, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f));
            Object.FindAnyObjectByType<Wind>().direction = plan.windTo;
            Object.FindAnyObjectByType<Wind>().strength = 1f; // the same breeze as in the forest

            EditorUtility.SetDirty(file);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Aruba] Built the spooky trail: {ground.Length:F0} m long and {ground.Height(ground.path[ground.path.Length - 1]) - ground.Height(ground.path[0]):F1} m up. {plants.Count} plants and stones; {plantsBefore - plants.Count} that nobody could see were left out, and {landBefore - land.triangles.Count} of {landBefore} pieces of ground.");
        }

        // ---- The scene, only the first time ----

        private void MakeScene()
        {
            Object.FindAnyObjectByType<DayMood>().shadowDistance = 45f;
            AssetDatabase.CopyAsset("Assets/Settings/ArubaProfile.asset", ProfilePath);
            Object.FindObjectsByType<Volume>().First(v => v.isGlobal).sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            WindGustPlayer gusts = Object.FindAnyObjectByType<WindGustPlayer>();
            gusts.volumeAtCalm = 0.08f;
            gusts.volumeAtExposed = 0.28f;
        }

        // ---- Ground ----

        private void ShowGround(LandMesh land, bool keep)
        {
            groundParts = new GameObject("Ground").transform;
            groundParts.SetParent(root, false);
            for (int k = 0; k < ground.Sections; k++) ShowLand(land, k, $"Ground {k + 1}", SurfaceType.Surface.Soil, keep);
            Physics.SyncTransforms();
        }

        // ---- Plants ----

        private void PlacePlants()
        {
            PlantTheGap(ground.path[0], ground.Inward);
            TheEnd();
            KeepFree();
            LeaningTrees();
            Every(10f / plan.deadTrees, 0.75f, (s, side) => 0.3f + ground.Along(s, e => e.shade), (s, side) => Place(Kind.Snag, Outside(s, side, R(0.45f, 1.3f)), R(0.7f, 1.25f)));
            Every(9f / plan.trees, 0.6f, (s, side) => 1.6f * ground.Along(s, e => e.trees) * (1f - ground.Along(s, e => e.shade)), (s, side) => Place(random.Next(2) == 0 ? Kind.Divi : Kind.Kwihi, Outside(s, side, R(-0.4f, 1.8f)), R(0.75f, 1.25f)));
            Every(26f / plan.trees, 0.6f, (s, side) => 1f - ground.Along(s, e => e.cacti) - ground.Along(s, e => e.shade), (s, side) => Place(Kind.Divi, Outside(s, side, R(0.8f, 1.8f)), R(0.8f, 1.15f)));
            InTheOpen();
            for (int k = 0; k < ground.steps.Count; k++) Across(k % 3 == 1 ? Kind.Step : Kind.Root, ground.steps[k]);
            Every(9f, 0.6f, (s, side) => side > 0f ? 0f : Mathf.Max(ground.Along(s, e => e.trees), ground.Along(s, e => e.shade)), (s, side) => Across(Kind.Root, s));
            Hedge();
            SmallThings();
            Gravel();
            OutOfTheEyes();
        }

        // Where the shocos live, and the view from the path to it.
        private void KeepFree()
        {
            Vector2 burrow = ground.BurrowPlace(out int near);
            keepFree.Add((burrow, 2.6f));
            foreach (float t in new[] { 0.25f, 0.4f, 0.55f, 0.7f, 0.85f }) keepFree.Add((Vector2.Lerp(ground.path[near], burrow, t), 1.5f));
            Vector2 cactus = LonelyCactus();
            Place(Kind.Column, cactus, 1.02f, 0f, 1, true);
            keepFree.Add((cactus, 3.1f));
            foreach (float t in new[] { 0.3f, 0.6f }) keepFree.Add((Vector2.Lerp(ground.path[ground.IndexAt(ground.FromPlan(plan.treeShocoAt))], cactus, t), 1.3f));
        }

        // The tall cactus with the lonely shoco on top, and the view to it.
        private Vector2 LonelyCactus()
        {
            int i = ground.IndexAt(ground.FromPlan(plan.treeShocoAt));
            return ground.Beside(i, plan.treeShocoSide * (ground.Half(i) + ground.RoomAt(i, plan.treeShocoSide) - 0.6f));
        }

        private void PlaceAnimals(ArubaDay day)
        {
            MakeAnimals(day);
            Vector2 burrow = ground.BurrowPlace(out int near);
            MakeBurrow(burrow, ground.path[near], look);
            MakeTreeShoco(LonelyCactus(), ground.path[ground.IndexAt(ground.FromPlan(plan.treeShocoAt))]);
            // On the bare path: in the grass beside it nobody would see them.
            FindLandings(p => ground.FromBare(p) < -0.35f && ground.Limit(p) < -0.9f && (p - burrow).magnitude > 5f && ground.FromPassage(p) > 5f);
            Vector2 On(float s) => ground.path[ground.IndexAt(ground.FromPlan(s))];
            foreach ((float at, int count) in new[] { (41f, 3), (163f, 4), (219f, 2) }) MakeFlock(On(at), count);
            MakeLizards(new[] { 17f, 53f, 66f, 98f, 156f, 186f, 207f }.Select(On), p => ground.Limit(p) < -0.25f && ground.FromPassage(p) > 1f);
        }

        // Things that stand by themselves between the path and the thick plants: what there is depends on the stretch.
        private void InTheOpen()
        {
            for (int k = 0; k < ground.Length * 5f; k++)
            {
                int i = random.Next(ground.path.Length);
                float side = random.Next(2) * 2 - 1, room = ground.RoomAt(i, side), s = ground.along[i];
                if (room < 1.7f || s < 4f || s > ground.Length - 5f) continue;
                Vector2 p = ground.Beside(i, side * (ground.Half(i) + R(0.95f, room + 0.4f)));
                float away = ground.FromBare(p), cacti = ground.Along(s, e => e.cacti) * plan.cacti, rocks = ground.Along(s, e => e.rocks), shrubs = ground.Along(s, e => e.shrubs) * plan.shrubs, trees = ground.Along(s, e => e.trees);
                if (away < 0.9f || ground.FromPassage(p) < 1.2f) continue;
                float pick = R(0f, 2.6f);
                if ((pick -= cacti) < 0f)
                {
                    float which = R(0f, 1f);
                    if (which < 0.34f) Place(Kind.Column, p, R(0.45f, 1.35f));
                    else if (which < 0.7f) Place(Kind.PricklyPear, p, R(0.6f, 1.45f));
                    else Place(Kind.Melon, p, R(0.9f, 1.5f));
                }
                else if ((pick -= rocks * 0.7f) < 0f) Place(Kind.Boulder, p, R(0.3f, 0.85f));
                else if ((pick -= shrubs * 0.6f) < 0f) Place(random.NextDouble() < ground.Along(s, e => e.green) ? Kind.Shrub : Kind.DryShrub, p, R(0.45f, 1.15f));
                else if ((pick -= trees * 0.35f) < 0f && away > 1.6f) Place(random.Next(3) == 0 ? Kind.Bare : Kind.Kwihi, p, R(0.7f, 1f));
            }
        }

        // Loose stones: most of them along the edges of the path, and in heaps where the rain left them.
        private void Gravel()
        {
            for (int k = 0; k < ground.Length * 5f; k++)
            {
                int i = random.Next(ground.path.Length);
                float s = ground.along[i], half = ground.Half(i), aside = R(0f, 1f) < 0.72f ? half + R(-0.35f, 0.35f) : R(-half, half);
                Vector2 p = ground.Beside(i, (random.Next(2) * 2 - 1) * aside);
                if (s < 1f || random.NextDouble() > Mathf.InverseLerp(0.25f, 0.62f, Mathf.PerlinNoise(p.x / 3f + 90f, p.y / 3f + 60f)) * (1f - 0.6f * ground.Along(s, e => e.shade))) continue;
                Place(Kind.Pebbles, p, R(0.6f, 1.4f), -1f, -1, true);
            }
        }

        // Leaves may hang close to the path, but not so close that the player looks out from inside them.
        private void OutOfTheEyes()
        {
            const float room = 0.35f;
            Vector3[][] shapes = meshes.Select(m => m.vertices).ToArray();
            for (int k = 0; k < plants.Count; k++)
            {
                Placed plant = plants[k];
                if (plant.kind == Kind.Gap || plant.kind == Kind.Arch || plant.kind == Kind.Root || plant.kind == Kind.Step || plant.kind == Kind.Fallen || plant.kind == Kind.Pebbles) continue;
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
            float away = ground.Half(i) + ground.RoomAt(i, side) + behind;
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
            for (float s = 5f; s < ground.Length - 4f; s += R(0.7f, 1.3f) * Mathf.Lerp(12f, 2.6f, Mathf.Pow(ground.Along(s, e => e.trees), 0.6f)) / plan.trees)
            {
                side = -side;
                int i = ground.IndexAt(s);
                if (ground.Along(s, e => e.trees) < 0.2f || ArubaGround.DistanceToArea(ground.open, ground.path[i]) < 1.5f) continue;
                // Never further away than its crown reaches.
                Vector2 foot = ground.Beside(i, side * Mathf.Min(ground.Half(i) + ground.RoomAt(i, side) + R(0.2f, 0.5f), R(2.1f, 2.7f))), to = ground.path[i] - foot;
                if (ground.FromBare(foot) < 0.45f) continue;
                float turn = Mathf.Repeat(Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg + R(-24f, 24f), 360f);
                bool dead = random.NextDouble() < 0.27f * plan.deadTrees;
                Place(Kind.Arch, foot, Mathf.Clamp(to.magnitude / 2.5f, 0.9f, 1.15f) * R(0.94f, 1.12f), turn, dead ? 4 : random.Next(4), true);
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
                        float s = ground.along[i], green = ground.Along(s, e => e.green), cacti = ground.Along(s, e => e.cacti), rocks = ground.Along(s, e => e.rocks), chance = R(0f, 1f), which = R(0f, 1f);
                        // Here and there a gap, so the row is never a wall.
                        if (chance > 1f - (row == 0 ? 0.12f : 0.25f) * Mathf.Max(cacti, rocks)) continue;
                        if (which < cacti * 0.85f)
                        {
                            Kind kind = chance < (row == 0 ? 0.36f : 0.6f) ? Kind.Column : chance < 0.8f ? Kind.PricklyPear : row == 2 ? Kind.Kwihi : Kind.DryShrub;
                            Place(kind, p, R(0.75f, 1.45f), -1f, kind == Kind.PricklyPear ? random.Next(2, 6) : kind == Kind.DryShrub ? 2 : -1, true);
                        }
                        else if (which < cacti * 0.85f + rocks * 0.5f) Place(Kind.Boulder, p, R(0.5f, 1.05f) + 0.25f * row, -1f, -1, true);
                        else if (row == 0) Thorns(p, green, chance);
                        else if (row == 1)
                        {
                            Kind kind = chance < 0.25f + 0.5f * green ? Kind.Leafy : chance < 0.9f ? Kind.Kwihi : Kind.DryShrub;
                            Place(kind, p, R(0.62f, 1.15f), -1f, kind == Kind.DryShrub ? 2 : -1, true);
                        }
                        else Place(chance < 0.3f ? Kind.Kwihi : Kind.Leafy, p, R(0.85f, 1.4f), -1f, -1, true);
                    }
                    left -= length;
                }
            }
        }

        private void Thorns(Vector2 p, float green, float chance)
        {
            float pears = 0.24f * plan.cacti * (1.3f - green), leaves = 0.2f * green;
            if (chance < pears) Place(Kind.PricklyPear, p, R(1f, 1.35f), -1f, random.Next(2, 6), true);
            else if (chance < pears + leaves) Place(Kind.Leafy, p, R(0.45f, 0.8f), -1f, -1, true);
            else if (random.NextDouble() < green + 0.15f) Place(Kind.Shrub, p, R(0.75f, 1.45f) * plan.shrubs, -1f, random.Next(1, 4), true);
            else Place(Kind.DryShrub, p, R(0.75f, 1.5f) * plan.shrubs, -1f, random.Next(1, 3), true);
        }

        // Between the path and the wall: low enough to look over, and nothing to walk into.
        private void SmallThings()
        {
            for (int k = 0; k < ground.Length * 7f; k++)
            {
                int i = random.Next(ground.path.Length);
                float side = random.Next(2) * 2 - 1, room = ground.RoomAt(i, side), s = ground.along[i];
                if (R(0f, 4.5f) > room + 0.8f) continue; // as many per square meter
                Vector2 p = ground.Beside(i, side * (ground.Half(i) + R(0.05f, room + 0.2f)));
                float away = ground.FromBare(p), green = ground.Along(s, e => e.green), cacti = ground.Along(s, e => e.cacti) * plan.cacti, rocks = ground.Along(s, e => e.rocks), shrubs = ground.Along(s, e => e.shrubs) * plan.shrubs;
                if (away < 0.12f || ground.FromPassage(p) < 0.3f || s < 1.5f) continue;
                float pick = R(0f, 1f + 0.8f * (cacti + rocks + shrubs));
                if ((pick -= 0.18f + rocks * 0.8f) < 0f) Place(Kind.Stone, p, R(0.5f, 1f + rocks * 1.2f));
                else if ((pick -= 0.08f) < 0f) Place(Kind.Branch, p, R(0.6f, 1f));
                else if (away < 0.35f) continue;
                else if ((pick -= cacti * 0.8f) < 0f) Place(random.Next(3) == 0 ? Kind.Melon : Kind.SmallPear, p, R(0.6f, 1.25f));
                else if ((pick -= 0.2f) < 0f) Place(Kind.Aloe, p, R(0.6f, 1.25f));
                else if ((pick -= shrubs * 0.8f) < 0f) Place(random.NextDouble() < green ? Kind.Shrub : Kind.DryShrub, p, R(0.32f, 0.62f), -1f, 0);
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
            if (away < -0.25f || away > 11f || ground.FromPassage(p) < 0.4f || ground.Limit(p) > 3f || (ground.BurrowPlace(out _) - p).sqrMagnitude < 4f) return 0f;
            ground.FromPath(p, out int i);
            if (away < 0f && ground.SoilAt(ground.along[i]) != Soil.Overgrown || !Physics.Raycast(new Vector3(p.x, 60f, p.y), Vector3.down, 120f, LayerMask.GetMask("Ground"))) return 0f;
            float green = ground.Along(ground.along[i], e => e.green);
            return (away < 0f ? 0.35f : Mathf.Lerp(0.6f, 1f, away / 0.8f)) * Mathf.Lerp(0.75f, 1.1f, green) * ground.Along(ground.along[i], e => e.grass) * plan.grass;
        }

        // ---- Only what can be seen ----

        private void LeaveOutTheUnseen(LandMesh land)
        {
            using SeenFromPath view = new SeenFromPath();
            int[] three = { 0, 1, 2 };
            List<int> section = new List<int> { 0 };
            foreach (LandMesh.Triangle t in land.triangles)
            {
                view.Add(new[] { land.corners[t.a].at, land.corners[t.b].at, land.corners[t.c].at }, three, Matrix4x4.identity);
                section.Add(t.part);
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
                Eye(ground.path[i]);
                foreach (float side in new[] { -1f, 1f })
                {
                    float edge = ground.Half(i) + ground.RoomAt(i, side) - 0.45f;
                    Eye(ground.Beside(i, side * edge));
                    if (edge > 3f) Eye(ground.Beside(i, side * edge * 0.55f));
                }
            }
            Rect more = Rect.MinMaxRect(ground.open.Concat(ground.side).Min(p => p.x) - 2f, ground.open.Concat(ground.side).Min(p => p.y) - 2f, ground.open.Max(p => p.x) + 5f, ground.open.Max(p => p.y) + 2f);
            for (float x = more.xMin; x < more.xMax; x += 1.3f) for (float y = more.yMin; y < more.yMax; y += 1.3f) Eye(new Vector2(x, y));
            Eye(ground.path[0] + ground.Inward * 0.8f);
            int[] eyeSection = eyes.Select(e => ground.SectionAt(new Vector2(e.x, e.z))).ToArray();

            seenFrom = new bool[ground.Sections, ground.Sections];
            int[] most = view.Look(eyes, (eye, thing) => seenFrom[eyeSection[eye], section[thing]] = true);

            // The ground also keeps the pieces next to one that is seen, so there is never a gap.
            HashSet<int> corners = new HashSet<int>();
            for (int k = 0; k < land.triangles.Count; k++) if (most[k + 1] > 0) corners.UnionWith(new[] { land.triangles[k].a, land.triangles[k].b, land.triangles[k].c });
            int first = land.triangles.Count + 1;
            List<Placed> kept = plants.Where((p, k) => most[first + k] >= 3).ToList();
            plants.Clear();
            plants.AddRange(kept);
            land.triangles = land.triangles.Where(t => t.away < 1f || corners.Contains(t.a) || corners.Contains(t.b) || corners.Contains(t.c)).ToList();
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

        private ArubaDay MakeMood()
        {
            TrailMood mood = new GameObject("Trail Mood").AddComponent<TrailMood>();
            mood.transform.SetParent(root, false);
            mood.mood = Load<ArubaTrailMood>(MoodPath);
            mood.player = Object.FindAnyObjectByType<PlayerMovement>().transform;
            mood.placeDistance = 2f;
            float[] every = Enumerable.Range(0, Mathf.CeilToInt(ground.Length / mood.placeDistance)).Select(k => k * mood.placeDistance).ToArray();
            mood.places = every.Select(s => Drop(ground.path[ground.IndexAt(s)], 1f)).ToArray();
            mood.shades = every.Select(s => ground.Along(s, e => e.shade)).ToArray();
            return MakeDay(mood);
        }
    }
}
