using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Paint = ArubaLayout.Paint;

// The loose rocks where the hike begins, just for fun: the player can pick them up and throw them. Every rock has a shape and
// a size of its own, and is a prefab: Rock_... in Assets/Prefabs/Gear. How far each one flies is on the prefab.
//   Trailhead > Aruba > Place Throwable Rocks - puts them on the trail and in the lot again. Move them by hand afterwards if
//   you like: building the lot again doesn't touch them, only this menu does.
internal static class ArubaRocks
{
    private const string MeshPath = "Assets/Models/Aruba/ThrowableRocks.asset", PrefabFolder = "Assets/Prefabs/Gear", SoundFolder = "Assets/Audio/Items", ParentName = "Throwable Rocks";
    private const int Seed = 41;
    private const float Largest = 0.28f;     // meters, for how large they are on the bag

    private enum Shape { Smooth, Rough, Block }

    private class Rock
    {
        internal string name, id;
        internal Shape shape;
        internal Vector3 size;              // meters
        internal float mass, farthest;      // the speed of a full throw, in meters per second
        internal Paint light, normal, dark;
        internal Vector2 near;              // x and z in the lot
    }

    // The ids are never to be changed, because saves refer to them.
    private static readonly Rock[] Rocks =
    {
        Make("Rock_Skipping", "c1d0a6be51f24a0d9c5b3e8f7a120001", Shape.Smooth, 0.182f, 0.051f, 0.151f, 0.14f, 25f, 0, 20.3f, -5f),
        Make("Rock_Pebble", "c1d0a6be51f24a0d9c5b3e8f7a120002", Shape.Smooth, 0.121f, 0.1f, 0.111f, 0.12f, 24f, 1, 22.8f, -6.2f),
        Make("Rock_Sharp", "c1d0a6be51f24a0d9c5b3e8f7a120003", Shape.Rough, 0.189f, 0.155f, 0.169f, 0.35f, 20f, 0, 17.9f, -5.05f),
        Make("Rock_Long", "c1d0a6be51f24a0d9c5b3e8f7a120004", Shape.Smooth, 0.25f, 0.108f, 0.121f, 0.38f, 19.5f, 2, 25.4f, -5.7f),
        Make("Rock_Round", "c1d0a6be51f24a0d9c5b3e8f7a120005", Shape.Smooth, 0.169f, 0.146f, 0.159f, 0.4f, 19f, 1, 10.6f, -7.6f),
        Make("Rock_Block", "c1d0a6be51f24a0d9c5b3e8f7a120006", Shape.Block, 0.243f, 0.176f, 0.203f, 0.9f, 15f, 0, 27.6f, -2.6f),
        Make("Rock_Slab", "c1d0a6be51f24a0d9c5b3e8f7a120007", Shape.Block, 0.27f, 0.068f, 0.216f, 0.75f, 15.5f, 2, 16.4f, -3.9f),
        Make("Rock_Big", "c1d0a6be51f24a0d9c5b3e8f7a120008", Shape.Rough, 0.284f, 0.236f, 0.257f, 1.1f, 14f, 1, 7.4f, 1.6f),
    };

    private static Rock Make(string name, string id, Shape shape, float x, float y, float z, float mass, float farthest, int color, float nearX, float nearZ)
    {
        // Lighter than the boulders and the gravel, so they are easy to see on the path.
        (Paint light, Paint normal, Paint dark) = color == 0 ? (Paint.CarLight, Paint.Gravel, Paint.GravelDark) : color == 1 ? (Paint.PathPaleLight, Paint.Gravel, Paint.RockLight) : (Paint.CarLight, Paint.GravelDark, Paint.Rock);
        return new Rock { name = name, id = id, shape = shape, size = new Vector3(x, y, z), mass = mass, farthest = farthest, light = light, normal = normal, dark = dark, near = new Vector2(nearX, nearZ) };
    }

    [MenuItem("Trailhead/Aruba/Place Throwable Rocks")]
    public static void Place()
    {
        if (EditorApplication.isPlaying || !SceneManager.GetActiveScene().name.StartsWith("ArubaStart"))
        {
            Debug.LogError("[Rocks] Stop Play mode and open ArubaStartScene first.");
            return;
        }
        GameObject[] prefabs = MakePrefabs();
        GiveThemAPlace();

        GameObject old = GameObject.Find(ParentName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        Physics.SyncTransforms();
        Transform parent = new GameObject(ParentName).transform;
        Undo.RegisterCreatedObjectUndo(parent.gameObject, "Place Throwable Rocks");

        System.Random random = new System.Random(Seed);
        float R(float most) => ((float)random.NextDouble() * 2f - 1f) * most;
        GearLine line = Object.FindAnyObjectByType<GearLine>(FindObjectsInactive.Include);
        WalkableArea area = Object.FindAnyObjectByType<WalkableArea>();
        List<Vector3> taken = new List<Vector3>();
        for (int i = 0; i < Rocks.Length; i++)
        {
            Rock rock = Rocks[i];
            bool found = false;
            for (int t = 0; t < 400 && !found; t++)
            {
                float around = 0.15f + t * 0.006f;
                Vector2 spot = rock.near + new Vector2(R(around), R(around));
                if (!Physics.Raycast(new Vector3(spot.x, 60f, spot.y), Vector3.down, out RaycastHit ground, 120f, LayerMask.GetMask("Ground")) || ground.normal.y < 0.94f) continue;
                Vector3 at = ground.point;
                if (Flat(at, line.path) < 0.62f || taken.Any(o => (o - at).sqrMagnitude < 2.2f)) continue; // meters, squared
                if (!IsWalkable(area, at) || Physics.OverlapSphere(at + Vector3.up * 0.5f, 0.42f, Physics.DefaultRaycastLayers | 1 << 2, QueryTriggerInteraction.Ignore).Any(c => c.gameObject.layer != 8)) continue;

                GameObject one = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], parent);
                // A little in the sand.
                one.transform.SetPositionAndRotation(at + ground.normal * (rock.size.y * 0.45f), Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                taken.Add(at);
                found = true;
            }
            if (!found) Debug.LogWarning($"[Rocks] No room for {rock.name}.");
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[Rocks] {taken.Count} rocks to pick up are on the trail and in the lot. Save the scene to keep them.");
    }

    private static float Flat(Vector3 at, IEnumerable<Vector3> line)
    {
        float nearest = float.MaxValue;
        Vector3? last = null;
        foreach (Vector3 point in line)
        {
            Vector3 from = last ?? point, onLine = HeldShape.Closest(new Vector3(from.x, 0f, from.z), new Vector3(point.x, 0f, point.z), new Vector3(at.x, 0f, at.z));
            nearest = Mathf.Min(nearest, new Vector2(onLine.x - at.x, onLine.z - at.z).magnitude);
            last = point;
        }
        return nearest;
    }

    private static bool IsWalkable(WalkableArea area, Vector3 at)
    {
        for (int i = 0; i < area.places.Length; i++)
        {
            Vector3 way = area.places[i] - at;
            way.y = 0f;
            if (way.magnitude < area.room[i]) return true;
        }
        return false;
    }

    // ---- The rocks themselves ----

    private static GameObject[] MakePrefabs()
    {
        Mesh[] meshes = MakeMeshes();
        Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_ArubaWorld.mat");
        return Rocks.Select((rock, i) => MakePrefab(rock, meshes[i], material)).ToArray();
    }

    // Prefabs that are there already keep what was changed on them.
    private static GameObject MakePrefab(Rock rock, Mesh mesh, Material material)
    {
        string path = $"{PrefabFolder}/{rock.name}.prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;

        GameObject root = new GameObject(rock.name, typeof(MeshFilter), typeof(MeshRenderer));
        root.GetComponent<MeshFilter>().sharedMesh = mesh;
        root.GetComponent<MeshRenderer>().sharedMaterial = material;
        MeshCollider hull = root.AddComponent<MeshCollider>();
        hull.sharedMesh = mesh;
        hull.convex = true;

        float heavy = Mathf.InverseLerp(0.1f, 1f, rock.mass);
        hull.sharedMaterial = heavy < 0.2f ? GearSetup.BounceMaterial("PM_RockSmall", 0.28f, 0.6f) : heavy < 0.6f ? GearSetup.BounceMaterial("PM_RockMiddle", 0.16f, 0.7f) : GearSetup.BounceMaterial("PM_RockBig", 0.05f, 0.8f);

        ThrowableItem item = GearSetup.AddThrowable(root, rock.mass, 0.1f);
        item.itemName = "rock";
        item.saveId = rock.id;
        item.stackable = true;
        item.returnsToItsPlace = false;
        item.startsStuck = true; // until someone takes it, so it doesn't roll away from the path
        item.sizeOnBag = Mathf.Lerp(0.66f, 1f, Mathf.InverseLerp(0.12f, Largest, rock.size.x));
        item.throwSpeed = new Vector2(Mathf.Lerp(6f, 4f, heavy), rock.farthest);
        item.spin = Mathf.Lerp(700f, 260f, heavy);
        item.landingDrag = Mathf.Lerp(0.7f, 1.8f, heavy);
        item.landingSpinDrag = Mathf.Lerp(2f, 5f, heavy);
        item.landingSpinLoss = Mathf.Lerp(0.25f, 0.6f, heavy);
        item.landingSoftness = Mathf.Lerp(0.15f, 0.7f, heavy);
        item.impactClips = Sounds("Rock Soft");
        item.hardImpactClips = Sounds("Rock Hard");
        item.hollowImpactClips = Sounds("Rock Dull");
        item.impactVolume = Mathf.Lerp(0.3f, 0.5f, heavy);
        item.impactPitch = Mathf.Lerp(1.4f, 0.72f, heavy);
        item.impactPause = 0.3f;

        // In the palm, which is below and behind it.
        ItemGrip grip = root.AddComponent<ItemGrip>();
        grip.Fit();
        grip.grip = mesh.bounds.center;
        grip.along = Vector3.right;
        grip.palm = new Vector3(0f, -1f, -0.45f);
        grip.thickness = Mathf.Max(Outside(mesh, grip.grip, grip.palm.normalized) - 0.012f, 0.012f); // it lies deep in the hand
        grip.size = 1f;
        item.holdPosition = new Vector3(0.21f, -0.2f, 0.42f);
        item.holdAngles = new Vector3(-12f, 20f, rock.size.y < 0.08f ? -24f : -8f);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return GearSetup.WithIcon(AssetDatabase.LoadAssetAtPath<GameObject>(path), new Vector3(rock.size.y < 0.08f ? -38f : -18f, 32f, 12f), 1.35f);
    }

    // From a point inside to the outside, in this direction.
    private static float Outside(Mesh mesh, Vector3 from, Vector3 way)
    {
        Vector3[] corners = mesh.vertices;
        int[] order = mesh.triangles;
        for (int i = 0; i < order.Length; i += 3)
        {
            Vector3 a = corners[order[i]], ab = corners[order[i + 1]] - a, ac = corners[order[i + 2]] - a, p = Vector3.Cross(way, ac);
            float d = Vector3.Dot(ab, p);
            if (Mathf.Abs(d) < 1e-9f) continue;
            float u = Vector3.Dot(from - a, p) / d, v = Vector3.Dot(way, Vector3.Cross(from - a, ab)) / d, far = Vector3.Dot(ac, Vector3.Cross(from - a, ab)) / d;
            if (u >= -0.001f && v >= -0.001f && u + v <= 1.001f && far > 0f) return far;
        }
        return mesh.bounds.extents.y;
    }

    private static AudioClip[] Sounds(string name) => AssetDatabase.FindAssets($"t:AudioClip {name}", new[] { SoundFolder })
        .Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).OrderBy(clip => clip.name).ToArray();

    // Made again every time, in the same file, so the prefabs keep them.
    private static Mesh[] MakeMeshes()
    {
        Mesh[] kept = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().ToArray();
        Mesh[] all = new Mesh[Rocks.Length];
        for (int i = 0; i < Rocks.Length; i++)
        {
            Mesh fresh = MakeShape(Rocks[i], new System.Random(Seed + i * 7)).ToMesh(Rocks[i].name);
            Mesh old = kept.FirstOrDefault(m => m.name == fresh.name);
            if (old != null)
            {
                EditorUtility.CopySerialized(fresh, old);
                Object.DestroyImmediate(fresh);
                all[i] = old;
            }
            else
            {
                all[i] = fresh;
                if (File.Exists(MeshPath)) AssetDatabase.AddObjectToAsset(fresh, MeshPath);
                else AssetDatabase.CreateAsset(fresh, MeshPath);
            }
        }
        AssetDatabase.SaveAssets();
        return all;
    }

    private static LowPoly MakeShape(Rock rock, System.Random random)
    {
        LowPoly shape = new LowPoly();
        if (rock.shape != Shape.Block)
        {
            // The middle lies in the origin, so it tumbles around itself.
            shape.Blob(Vector3.zero, rock.size, rock.shape == Shape.Smooth ? 1 : 0, rock.shape == Shape.Smooth ? 0.05f : 0.2f, random, rock.light, rock.normal, rock.dark);
            return shape;
        }

        // A block with crooked corners that are broken off, narrower at the top.
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
        Vector3[] low = new Vector3[8], high = new Vector3[8];
        Vector2[] corners = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
        for (int i = 0; i < 4; i++)
        {
            Vector2 first = Vector2.Lerp(corners[i], corners[(i + 3) % 4], R(0.1f, 0.3f)), second = Vector2.Lerp(corners[i], corners[(i + 1) % 4], R(0.1f, 0.3f));
            float narrow = R(0.62f, 0.86f), rises = R(0.75f, 1f);
            low[i * 2] = Put(first, -R(0.8f, 1f));
            low[i * 2 + 1] = Put(second, -R(0.8f, 1f));
            high[i * 2] = Put(first * narrow, rises);
            high[i * 2 + 1] = Put(second * narrow, rises * R(0.9f, 1f));
        }
        Vector3 Put(Vector2 flat, float up) => Vector3.Scale(new Vector3(flat.x, up, flat.y), rock.size * 0.5f);
        Vector3 top = high.Aggregate((a, b) => a + b) / 8f, bottom = low.Aggregate((a, b) => a + b) / 8f;
        for (int i = 0; i < 8; i++)
        {
            int n = (i + 1) % 8;
            shape.Quad(low[i], low[n], high[n], high[i], Vector3.zero, i % 3 == 0 ? rock.light : i % 3 == 1 ? rock.normal : rock.dark);
            shape.Facing(top, high[i], high[n], Vector3.zero, rock.light);
            shape.Facing(bottom, low[i], low[n], Vector3.zero, rock.dark);
        }
        return shape;
    }

    // ---- On the backpack ----

    // In the open pocket on the front, five of them. The number is Maximum on the prefab BackpackOpen.
    internal static void GiveThemAPlace()
    {
        if (!File.Exists($"{PrefabFolder}/{Rocks[0].name}.prefab")) return;
        BackpackSetup.AddToOpenBag("Rocks", bag =>
        {
            BagLayout.Place place = BackpackSetup.AddPlace(bag, "Rocks", Rocks[4].name, 5, "You can only carry 5 rocks");
            place.others = Rocks.Where((rock, i) => i != 4).Select(rock => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{rock.name}.prefab").GetComponent<ThrowableItem>()).ToArray();
            place.size = 0.08f;
            place.hoverSize = 0.26f;
            place.hoverShift = new Vector3(0f, 0.07f, 0.3f);
            place.carrySize = 0.24f;
            place.carryAngles = new Vector3(-20f, 20f, -10f);
            // Side by side, half behind the edge of the pocket.
            Vector3[] spots = { new Vector3(0f, 0.57f, 0.2f), new Vector3(-0.064f, 0.565f, 0.196f), new Vector3(0.064f, 0.565f, 0.196f), new Vector3(-0.122f, 0.56f, 0.184f), new Vector3(0.126f, 0.562f, 0.195f) };
            place.spots = spots.Select((at, i) => BackpackSetup.AddSpot(bag.transform, $"Rock {i + 1}", at, new Vector3(-25f + i * 9f, i % 2 * 180f - 16f + i * 8f, i * 31f % 25f - 12f))).ToArray();
        });
    }
}
