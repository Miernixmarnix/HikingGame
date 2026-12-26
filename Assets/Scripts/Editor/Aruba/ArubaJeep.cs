using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// The blue jeep in the parking lot, with which the player arrived. Its nose points to +Z, and y = 0 is under its wheels.
// The backpack, the walking stick and the knife lean and lie on it: see PlaceGear.
internal static class ArubaJeep
{
    internal const float FrontAxle = 1.42f, RearAxle = -1.42f, HalfTrack = 0.8f;

    private const float Wheel = 0.44f, Tire = 0.29f, Belt = 1.17f, Roof = 1.9f, Lean = 0.09f;
    private const string PicturePath = "Assets/Textures/T_ArubaJeep.png";
    private static readonly int[] Sides = { -1, 1 };

    // Materials: shiny paint, everything dull, and glass.
    private const int Shiny = 0, Dull = 1, Glass = 2;

    // The columns of the picture. From top to bottom each gets dustier.
    private static readonly (string hex, float dust)[] Colors =
    {
        ("1565D8", 0.75f), ("0E4596", 0.6f), ("1B1C1E", 0.75f), ("0D0D0F", 0.3f), ("2A2A2C", 0.9f), ("3C3E42", 0.5f), ("F3EFE0", 0.2f), ("D98A2B", 0.2f), ("A81F1C", 0.2f), ("3A342E", 0f), ("52483E", 0f), ("C9C6BC", 0.4f), ("10161C", 0.35f), ("77797D", 0.5f),
    };
    private const int Blue = 0, DeepBlue = 1, Black = 2, Dark = 3, Rubber = 4, Rim = 5, Lamp = 6, Orange = 7, Red = 8, Seat = 9, SeatLight = 10, Plate = 11, Tinted = 12, Steel = 13;

    internal static GameObject Make(Object file, Transform parent, Material like)
    {
        SmoothShape car = new SmoothShape();
        Body(car);
        Cabin(car);
        Front(car);
        Back(car);
        Inside(car);
        foreach (int side in Sides)
        {
            WheelAt(car, new Vector3(side * HalfTrack, Wheel, FrontAxle), side);
            WheelAt(car, new Vector3(side * HalfTrack, Wheel, RearAxle), side);
        }

        Texture2D picture = Picture();
        Mesh mesh = car.ToMesh("Jeep", 3, (color, p) => new Vector2((color + 0.5f) / 16f, Mathf.Clamp01(p.y / 2f) * 0.96f + 0.02f));
        AssetDatabase.AddObjectToAsset(mesh, file);
        GameObject jeep = new GameObject("Blue Jeep", typeof(MeshFilter), typeof(MeshRenderer));
        jeep.transform.SetParent(parent, false);
        jeep.GetComponent<MeshFilter>().sharedMesh = mesh;
        jeep.GetComponent<MeshRenderer>().sharedMaterials = new[] { Material("M_JeepPaint", picture, 0.35f, 0.72f, 1f), Material("M_JeepDark", picture, 0f, 0.22f, 1f), Material("M_JeepGlass", picture, 0f, 0.93f, 0.72f) };
        jeep.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Rock;

        void Solid(float low, float high, float from, float to, float half)
        {
            BoxCollider box = jeep.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (low + high) * 0.5f, (from + to) * 0.5f);
            box.size = new Vector3(half * 2f, high - low, to - from);
        }
        Solid(0.35f, Belt, -2.1f, 0.74f, 0.77f);        // doors
        Solid(Belt, Roof, -2.05f, 0.56f, 0.71f);        // cabin
        Solid(0.45f, 1.14f, 0.74f, 2.12f, 0.66f);       // hood
        Solid(0.02f, 1.06f, FrontAxle - 0.56f, FrontAxle + 0.6f, 0.94f);
        Solid(0.02f, 1.06f, RearAxle - 0.58f, RearAxle + 0.56f, 0.94f);
        Solid(0.42f, 0.5f, -0.82f, 0.82f, 0.95f);       // steps
        Solid(0.46f, 0.76f, 2.1f, 2.42f, 0.84f);        // bumpers
        Solid(0.46f, 0.68f, -2.34f, -2.05f, 0.79f);
        Solid(0.6f, 1.46f, -2.42f, -2.05f, 0.42f);      // spare wheel
        return jeep;
    }

    // The light on the ceiling, that shines a little on what stands around the car. ArubaDay turns it on while it is dark.
    internal static Light MakeLamp(Transform jeep)
    {
        Light lamp = new GameObject("Jeep Lamp").AddComponent<Light>();
        lamp.transform.SetParent(jeep, false);
        lamp.transform.localPosition = new Vector3(0f, 1.62f, -0.45f);
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.72f, 0.42f);
        lamp.range = 4.2f;
        lamp.shadows = LightShadows.None;
        return lamp;
    }

    // ---- What the player finds here ----

    // The backpack stands against the right rear wheel, the stick leans on the car next to it, and the knife lies on the
    // rear bumper. They are moved until they touch the car. What was moved by hand stays where it is on the car.
    internal static void PlaceGear(Transform jeep, Dictionary<string, (Vector3 at, Quaternion turn)> before, System.Func<Vector2, Vector3> drop)
    {
        MeshCollider skin = jeep.gameObject.AddComponent<MeshCollider>();
        skin.sharedMesh = jeep.GetComponent<MeshFilter>().sharedMesh;

        GameObject Get(string name, Vector3 at, Quaternion turn, Vector3 against)
        {
            GameObject one = GameObject.Find("/" + name);
            bool isNew = one == null;
            if (isNew) (one = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Gear/{name}.prefab"))).name = name;
            if (before.TryGetValue(name, out var old) && !isNew)
            {
                one.transform.SetPositionAndRotation(jeep.TransformPoint(old.at), jeep.rotation * old.turn);
                return one;
            }
            Vector3 there = jeep.TransformPoint(at);
            Quaternion lies = jeep.rotation * turn;
            // What lies on the car is as slanted as the car there.
            if (against.y < 0f && skin.Raycast(new Ray(there + Vector3.up, Vector3.down), out RaycastHit under, 2f))
            {
                there = under.point + Vector3.up * 0.15f;
                lies = Quaternion.FromToRotation(Vector3.up, under.normal) * lies;
            }
            one.transform.SetPositionAndRotation(there, lies);
            Vector3[] corners = one.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(f.transform.TransformPoint)).ToArray();
            Vector3 way = jeep.TransformDirection(against);
            // First down to the ground, then against the car.
            if (against.y == 0f) Move(corners, Vector3.down * corners.Min(c => c.y - drop(new Vector2(c.x, c.z)).y));
            Physics.SyncTransforms();
            float gap = float.MaxValue;
            const float back = 0.4f;
            foreach (Vector3 corner in corners) if (skin.Raycast(new Ray(corner - way * back, way), out RaycastHit hit, 2f)) gap = Mathf.Min(gap, hit.distance - back);
            if (gap < 2f) Move(corners, way * (gap - 0.002f));
            if (against.y == 0f) Move(corners, Vector3.down * (corners.Min(c => c.y - drop(new Vector2(c.x, c.z)).y) + 0.006f));
            return one;

            void Move(Vector3[] all, Vector3 by)
            {
                one.transform.position += by;
                for (int i = 0; i < all.Length; i++) all[i] += by;
            }
        }

        Get("Backpack_A", new Vector3(1.5f, 0f, -1.4f), Quaternion.Euler(0f, 0f, 9f) * Quaternion.Euler(0f, 97f, 0f), Vector3.left);
        GameObject stick = Get("WalkingStick_A", new Vector3(1.4f, 1.1f, -0.62f), Quaternion.Euler(-4f, 0f, 15.5f), Vector3.left);
        stick.GetComponent<ThrowableItem>().startsStuck = true;
        GameObject knife = Get("PocketKnife_A", new Vector3(0.85f, 1.2f, -1.42f), Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f), Vector3.down);
        knife.GetComponent<ThrowableItem>().startsStuck = true;
        ItemGlow glow = knife.GetComponent<ItemGlow>();
        glow.enabled = glow.glow.enabled = false;
        Object.DestroyImmediate(skin);
    }

    // ---- The parts ----

    private static Vector2 V(float forward, float up) => new Vector2(forward, up);

    // A half circle around a wheel, from front to back.
    private static IEnumerable<Vector2> Arc(float z, float radius, float flatTop, float low)
    {
        // Like on a real one: straight pieces with cut corners.
        yield return V(z + radius, low);
        yield return V(z + radius * 0.86f, flatTop - 0.17f);
        yield return V(z + radius * 0.6f, flatTop);
        yield return V(z - radius * 0.6f, flatTop);
        yield return V(z - radius * 0.86f, flatTop - 0.17f);
        yield return V(z - radius, low);
    }

    private static void Body(SmoothShape car)
    {
        // The tub, with room for the rear wheels.
        car.Use(Shiny, Blue);
        List<Vector2> tub = new List<Vector2> { V(0.76f, 0.56f), V(0.76f, Belt), V(-2.06f, Belt), V(-2.09f, 0.62f) };
        tub.AddRange(Arc(RearAxle, 0.57f, 1f, 0.6f).Reverse());
        car.Slab(tub.ToArray(), -0.77f, 0.77f, 0.022f);
        // The hood: long and flat, with a wide raised middle.
        car.Slab(new[] { V(0.74f, 0.62f), V(0.74f, 1.15f), V(1.96f, 1.09f), V(2.05f, 1.04f), V(2.06f, 0.62f) }, -0.63f, 0.63f, 0.035f);
        car.Slab(new[] { V(0.8f, 1.1f), V(0.82f, 1.185f), V(1.74f, 1.135f), V(1.86f, 1.05f) }, -0.36f, 0.36f, 0.03f);

        foreach (int side in Sides)
        {
            // Wide wheel arches that stand apart from the body.
            foreach (float axle in new[] { FrontAxle, RearAxle })
            {
                bool front = axle > 0f;
                car.Use(Shiny, Blue);
                List<Vector2> arch = Arc(axle, 0.61f, 1.07f, front ? 0.62f : 0.62f).ToList();
                arch.AddRange(Arc(axle, 0.54f, 1.0f, front ? 0.62f : 0.62f).Reverse());
                car.Slab(arch.ToArray(), side * (front ? 0.6f : 0.74f), side * 0.955f, 0.02f);
                // Dark behind the wheel.
                car.Use(Dull, Dark);
                List<Vector2> liner = Arc(axle, 0.545f, 1.005f, 0.5f).ToList();
                car.Slab(liner.ToArray(), side * 0.5f, side * (front ? 0.62f : 0.6f), 0.01f);
            }
            // The step.
            car.Use(Dull, Black);
            car.Box(new Vector3(side * 0.865f, 0.46f, 0f), new Vector3(0.17f, 0.075f, 1.66f), 0.022f);
            foreach (float z in new[] { -0.55f, 0.55f }) car.Box(new Vector3(side * 0.74f, 0.49f, z), new Vector3(0.2f, 0.05f, 0.07f), 0.01f);
            for (int i = 0; i < 9; i++) { car.Use(Dull, Rubber); car.Box(new Vector3(side * 0.875f, 0.4995f, -0.64f + i * 0.16f), new Vector3(0.11f, 0.008f, 0.05f), 0.002f); }

            // Two doors on each side: dark lines around them, handles, and hinges on the outside.
            float x = side * 0.7705f;
            void Line(float z0, float y0, float z1, float y1)
            {
                Vector3 a = new Vector3(x, y0, z0), b = new Vector3(x, y1, z1);
                car.Use(Dull, Dark);
                car.Box((a + b) * 0.5f, new Vector3(0.006f, (b - a).magnitude + 0.009f, 0.011f), 0.001f, Quaternion.FromToRotation(Vector3.up, (b - a).normalized));
            }
            Line(0.62f, 0.66f, 0.62f, Belt - 0.01f);
            Line(0.62f, 0.66f, -0.18f, 0.66f);
            Line(-0.18f, 0.66f, -0.18f, Belt - 0.01f);
            Line(-0.24f, 0.66f, -0.24f, Belt - 0.01f);
            Line(-0.24f, 0.66f, -0.78f, 0.66f);
            Line(-0.78f, 0.66f, -0.95f, 0.99f);
            Line(-0.95f, 0.99f, -0.95f, Belt - 0.01f);
            foreach (float z in new[] { -0.08f, -0.84f })
            {
                car.Use(Dull, Dark);
                car.Box(new Vector3(side * 0.772f, 1.05f, z), new Vector3(0.012f, 0.055f, 0.13f), 0.004f);
                car.Use(Dull, Black);
                car.Box(new Vector3(side * 0.786f, 1.058f, z), new Vector3(0.024f, 0.024f, 0.125f), 0.008f);
            }
            car.Use(Shiny, Blue);
            foreach (float z in new[] { 0.655f, -0.21f }) foreach (float y in new[] { 0.76f, 1.02f }) car.Box(new Vector3(side * 0.78f, y, z), new Vector3(0.03f, 0.05f, 0.085f), 0.008f);
            // The mirror.
            car.Use(Dull, Black);
            car.Box(new Vector3(side * 0.82f, 1.23f, 0.6f), new Vector3(0.13f, 0.03f, 0.04f), 0.01f);
            car.Box(new Vector3(side * 0.93f, 1.32f, 0.6f), new Vector3(0.17f, 0.21f, 0.08f), 0.025f);
            car.Use(Shiny, Steel);
            car.Box(new Vector3(side * 0.93f, 1.32f, 0.558f), new Vector3(0.135f, 0.17f, 0.006f), 0.002f);
            // Hood latches, a vent, and a lamp on the arch.
            car.Use(Dull, Black);
            car.Box(new Vector3(side * 0.635f, 1.04f, 1.78f), new Vector3(0.03f, 0.1f, 0.04f), 0.008f);
            car.Box(new Vector3(side * 0.633f, 0.93f, 0.9f), new Vector3(0.012f, 0.1f, 0.18f), 0.004f);
            car.Box(new Vector3(side * 0.2f, 1.165f, 1.28f), new Vector3(0.13f, 0.012f, 0.2f), 0.004f, Quaternion.Euler(3f, 0f, 0f));
            car.Use(Shiny, Orange);
            car.Box(new Vector3(side * 0.87f, 0.96f, 2.0f), new Vector3(0.1f, 0.05f, 0.03f), 0.008f, Quaternion.Euler(-20f, 0f, 0f));
        }
        // The frame below.
        car.Use(Dull, Dark);
        car.Box(new Vector3(0f, 0.52f, -0.02f), new Vector3(1.1f, 0.2f, 4.1f), 0.03f);
        foreach (float z in new[] { FrontAxle, RearAxle }) car.Rod(new[] { new Vector3(-0.7f, Wheel, z), new Vector3(0.7f, Wheel, z) }, 0.055f, 8);
        car.Box(new Vector3(0.12f, Wheel, RearAxle), new Vector3(0.24f, 0.24f, 0.26f), 0.07f);
        car.Box(new Vector3(-0.2f, Wheel, FrontAxle), new Vector3(0.22f, 0.22f, 0.24f), 0.07f);
    }

    // The upright cabin with its flat hard top.
    private static void Cabin(SmoothShape car)
    {
        car.Use(Shiny, Blue);
        // The roof, a little rounded, and the rail above the windows.
        car.Slab(new[] { V(0.47f, Roof - 0.12f), V(0.42f, Roof - 0.015f), V(0.3f, Roof), V(-1.9f, Roof), V(-2.0f, Roof - 0.03f), V(-2.03f, Roof - 0.12f) }, -0.715f, 0.715f, 0.035f);
        foreach (int side in Sides)
        {
            float outer = side * 0.77f, inner = side * 0.7f;
            void Post(params Vector2[] shape) => car.Slab(shape, inner, outer, 0.012f, Lean, Belt);
            car.Use(Shiny, Blue);
            Post(V(0.76f, Belt - 0.02f), V(0.45f, Roof - 0.1f), V(0.36f, Roof - 0.1f), V(0.66f, Belt - 0.02f));          // beside the windscreen
            Post(V(-0.16f, Belt - 0.02f), V(-0.16f, Roof - 0.1f), V(-0.27f, Roof - 0.1f), V(-0.27f, Belt - 0.02f));      // between the doors
            Post(V(-0.95f, Belt - 0.02f), V(-0.95f, Roof - 0.1f), V(-1.09f, Roof - 0.1f), V(-1.09f, Belt - 0.02f));
            Post(V(-1.88f, Belt - 0.02f), V(-1.85f, Roof - 0.1f), V(-2.0f, Roof - 0.1f), V(-2.06f, Belt - 0.02f));
            // Dark rubber around the glass.
            car.Use(Dull, Dark);
            car.Slab(new[] { V(0.7f, Belt - 0.01f), V(0.7f, Belt + 0.015f), V(-1.95f, Belt + 0.015f), V(-1.95f, Belt - 0.01f) }, side * 0.72f, side * 0.768f, 0.004f, Lean, Belt);
            car.Use(Glass, Tinted);
            foreach (Vector2[] window in new[]
            {
                new[] { V(0.67f, Belt), V(0.38f, Roof - 0.1f), V(-0.17f, Roof - 0.1f), V(-0.17f, Belt) },
                new[] { V(-0.26f, Belt), V(-0.26f, Roof - 0.1f), V(-0.96f, Roof - 0.1f), V(-0.96f, Belt) },
                new[] { V(-1.08f, Belt), V(-1.08f, Roof - 0.1f), V(-1.87f, Roof - 0.1f), V(-1.89f, Belt) },
            }) car.Slab(window, side * 0.728f, side * 0.744f, 0.002f, Lean, Belt);
        }
        // The windscreen: a frame, the glass and the wipers.
        car.Use(Shiny, Blue);
        Quaternion raked = Quaternion.Euler(-24.5f, 0f, 0f);
        car.Box(new Vector3(0f, Belt + 0.01f, 0.72f), new Vector3(1.48f, 0.09f, 0.075f), 0.016f, raked);
        car.Box(new Vector3(0f, Roof - 0.1f, 0.425f), new Vector3(1.36f, 0.09f, 0.075f), 0.016f, raked);
        car.Use(Glass, Tinted);
        Vector3 low = new Vector3(0f, Belt + 0.03f, 0.715f), high = new Vector3(0f, Roof - 0.12f, 0.43f);
        car.Quad(low + Vector3.right * 0.7f, low + Vector3.left * 0.7f, high + Vector3.left * 0.64f, high + Vector3.right * 0.64f, (low + high) * 0.5f - Vector3.forward);
        car.Use(Dull, Black);
        foreach (float x in new[] { -0.42f, 0.16f })
        {
            Vector3 foot = new Vector3(x, Belt + 0.05f, 0.75f), tip = new Vector3(x + 0.38f, Belt + 0.12f, 0.725f);
            car.Rod(new[] { foot, tip }, 0.008f, 5);
            car.Rod(new[] { tip + new Vector3(-0.2f, -0.05f, 0.015f), tip + new Vector3(0.14f, 0.05f, -0.02f) }, 0.009f, 5);
        }
        car.Rod(new[] { new Vector3(0.7f, Belt - 0.05f, 0.82f), new Vector3(0.72f, 1.95f, 0.72f) }, 0.006f, 4); // antenna
        // The rear window above the tailgate.
        car.Use(Glass, Tinted);
        car.Box(new Vector3(0f, (Belt + Roof) * 0.5f - 0.03f, -2.0f), new Vector3(1.24f, Roof - Belt - 0.12f, 0.016f), 0.003f, Quaternion.Euler(4f, 0f, 0f));
        car.Use(Shiny, Blue);
        car.Box(new Vector3(0f, Belt + 0.01f, -2.03f), new Vector3(1.44f, 0.06f, 0.06f), 0.014f);
    }

    private static void Front(SmoothShape car)
    {
        // The upright grille: seven slots between two round lamps.
        car.Use(Shiny, Blue);
        car.Box(new Vector3(0f, 0.855f, 2.075f), new Vector3(1.25f, 0.47f, 0.09f), 0.03f, null, new Vector2(0.97f, 1f));
        for (int i = -3; i <= 3; i++)
        {
            car.Use(Dull, Dark);
            car.Box(new Vector3(i * 0.088f, 0.87f, 2.119f), new Vector3(0.052f, 0.3f, 0.014f), 0.006f);
            car.Use(Shiny, DeepBlue);
            car.Box(new Vector3(i * 0.088f, 0.87f, 2.121f), new Vector3(0.012f, 0.27f, 0.014f), 0.003f);
        }
        foreach (int side in Sides)
        {
            Disc(car, new Vector3(side * 0.455f, 0.92f, 2.115f), 0.118f, 0.03f, Dull, Black, 20);
            Disc(car, new Vector3(side * 0.455f, 0.92f, 2.128f), 0.098f, 0.03f, Shiny, Lamp, 20);
            Disc(car, new Vector3(side * 0.455f, 0.92f, 2.142f), 0.04f, 0.012f, Shiny, Steel, 12);
            Disc(car, new Vector3(side * 0.455f, 0.735f, 2.118f), 0.04f, 0.02f, Shiny, Orange, 12);
        }
        // A heavy steel bumper with two small lamps on it, tow hooks and a winch plate.
        car.Use(Dull, Black);
        car.Box(new Vector3(0f, 0.6f, 2.27f), new Vector3(1.2f, 0.2f, 0.24f), 0.035f);
        foreach (int side in Sides)
        {
            car.Box(new Vector3(side * 0.7f, 0.62f, 2.23f), new Vector3(0.3f, 0.16f, 0.22f), 0.035f, Quaternion.Euler(0f, side * 14f, 0f));
            car.Rod(new[] { new Vector3(side * 0.36f, 0.62f, 2.38f), new Vector3(side * 0.36f, 0.62f, 2.45f), new Vector3(side * 0.36f, 0.56f, 2.46f), new Vector3(side * 0.36f, 0.55f, 2.4f) }, 0.014f, 6);
            car.Box(new Vector3(side * 0.24f, 0.73f, 2.27f), new Vector3(0.04f, 0.05f, 0.05f), 0.01f);
            Disc(car, new Vector3(side * 0.24f, 0.81f, 2.28f), 0.066f, 0.07f, Dull, Black, 14);
            Disc(car, new Vector3(side * 0.24f, 0.81f, 2.318f), 0.054f, 0.012f, Shiny, Lamp, 14);
        }
        car.Use(Dull, Dark);
        car.Box(new Vector3(0f, 0.6f, 2.391f), new Vector3(0.42f, 0.09f, 0.014f), 0.005f);
        car.Use(Dull, Black);
        car.Box(new Vector3(0f, 0.44f, 2.16f), new Vector3(0.9f, 0.12f, 0.1f), 0.03f, Quaternion.Euler(30f, 0f, 0f));
    }

    private static void Back(SmoothShape car)
    {
        // The tailgate with the spare wheel.
        car.Use(Dull, Dark);
        foreach (float x in new[] { -0.6f, 0.6f }) car.Box(new Vector3(x, 0.92f, -2.089f), new Vector3(0.011f, 0.44f, 0.006f), 0.001f);
        car.Use(Shiny, Blue);
        foreach (float y in new[] { 0.78f, 1.06f }) car.Box(new Vector3(0.62f, y, -2.1f), new Vector3(0.12f, 0.05f, 0.03f), 0.008f);
        car.Use(Dull, Black);
        car.Box(new Vector3(-0.5f, 1.02f, -2.1f), new Vector3(0.14f, 0.035f, 0.03f), 0.01f);
        car.Box(new Vector3(0f, 1.02f, -2.13f), new Vector3(0.3f, 0.3f, 0.12f), 0.03f);
        Matrix4x4 usual = car.place;
        car.place = usual * Matrix4x4.TRS(new Vector3(0f, 1.02f, -2.29f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.82f, 0.96f, 0.96f));
        WheelAt(car, Vector3.zero, 1);
        car.place = usual;
        foreach (int side in Sides)
        {
            car.Use(Dull, Black);
            car.Box(new Vector3(side * 0.69f, 0.98f, -2.1f), new Vector3(0.13f, 0.27f, 0.06f), 0.015f);
            car.Use(Shiny, Red);
            car.Box(new Vector3(side * 0.69f, 1.03f, -2.128f), new Vector3(0.095f, 0.14f, 0.02f), 0.008f);
            car.Use(Shiny, Lamp);
            car.Box(new Vector3(side * 0.69f, 0.905f, -2.128f), new Vector3(0.095f, 0.06f, 0.02f), 0.008f);
        }
        car.Use(Dull, Black);
        car.Box(new Vector3(0f, 0.59f, -2.23f), new Vector3(1.56f, 0.18f, 0.2f), 0.035f);
        car.Use(Dull, Plate);
        car.Box(new Vector3(-0.5f, 0.74f, -2.105f), new Vector3(0.3f, 0.13f, 0.012f), 0.004f); // nothing on it
        car.Use(Dull, Steel);
        car.Rod(new[] { new Vector3(0.45f, 0.42f, -1.9f), new Vector3(0.45f, 0.42f, -2.24f) }, 0.03f, 8);
    }

    // What can be seen through the dark windows.
    private static void Inside(SmoothShape car)
    {
        car.Use(Dull, Dark);
        car.Box(new Vector3(0f, 1.1f, 0.52f), new Vector3(1.38f, 0.24f, 0.3f), 0.05f);
        car.Box(new Vector3(0f, 0.98f, 0.05f), new Vector3(0.2f, 0.16f, 0.9f), 0.03f);
        // The steering wheel is on the left.
        Vector3 hub = new Vector3(-0.36f, 1.22f, 0.27f);
        Quaternion tilt = Quaternion.Euler(-28f, 0f, 0f);
        car.Rod(Enumerable.Range(0, 14).Select(i => hub + tilt * new Vector3(Mathf.Cos(i * Mathf.PI / 7f), Mathf.Sin(i * Mathf.PI / 7f), 0f) * 0.18f).ToArray(), 0.015f, 6, true);
        for (int i = 0; i < 3; i++) car.Rod(new[] { hub, hub + tilt * Quaternion.Euler(0f, 0f, 90f + i * 120f) * Vector3.right * 0.18f }, 0.014f, 5);
        car.Rod(new[] { hub, hub + tilt * Vector3.forward * 0.22f }, 0.03f, 6);
        void Chair(float x, float z, float wide)
        {
            car.Use(Dull, Seat);
            car.Box(new Vector3(x, 0.98f, z), new Vector3(wide, 0.16f, 0.5f), 0.05f);
            car.Box(new Vector3(x, 1.28f, z - 0.27f), new Vector3(wide, 0.58f, 0.13f), 0.05f, Quaternion.Euler(-10f, 0f, 0f));
            car.Use(Dull, SeatLight);
            for (float at = x - wide * 0.5f + 0.24f; at < x + wide * 0.5f; at += 0.48f) car.Box(new Vector3(at, 1.65f, z - 0.34f), new Vector3(0.24f, 0.16f, 0.09f), 0.03f, Quaternion.Euler(-10f, 0f, 0f));
        }
        Chair(-0.36f, -0.02f, 0.48f);
        Chair(0.36f, -0.02f, 0.48f);
        Chair(0f, -0.98f, 1.2f);
        // The cage.
        car.Use(Dull, Black);
        foreach (float z in new[] { -0.42f, -1.5f }) car.Rod(new[] { new Vector3(-0.64f, Belt, z), new Vector3(-0.6f, 1.72f, z), new Vector3(-0.5f, 1.78f, z), new Vector3(0.5f, 1.78f, z), new Vector3(0.6f, 1.72f, z), new Vector3(0.64f, Belt, z) }, 0.026f, 6);
        foreach (int side in Sides) car.Rod(new[] { new Vector3(side * 0.55f, 1.77f, 0.36f), new Vector3(side * 0.55f, 1.78f, -1.5f) }, 0.024f, 6);
    }

    private static void Disc(SmoothShape car, Vector3 middle, float radius, float deep, int material, int color, int sides)
    {
        car.Use(material, color);
        Matrix4x4 usual = car.place;
        car.place = usual * Matrix4x4.TRS(middle, Quaternion.Euler(0f, -90f, 0f), Vector3.one);
        car.Turned(Vector3.zero, new[] { V(-deep * 0.5f, 0f), V(-deep * 0.5f, radius), V(deep * 0.25f, radius), V(deep * 0.5f, radius * 0.86f), V(deep * 0.62f, 0f) }, sides);
        car.place = usual;
    }

    // Off-road: thick rubber with blocks all around, on a dark rim. The outside looks to 'side'.
    private static void WheelAt(SmoothShape car, Vector3 middle, int side)
    {
        const int sides = 24, blocks = 20;
        Matrix4x4 usual = car.place;
        car.place = usual * Matrix4x4.TRS(middle, Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f), Vector3.one);
        float half = Tire * 0.5f, inner = 0.245f, tread = Wheel - 0.03f;
        car.Use(Dull, Rubber);
        car.Turned(Vector3.zero, new[] { V(-half + 0.03f, inner), V(-half, inner + 0.04f), V(-half, tread - 0.05f), V(-half + 0.035f, tread), V(half - 0.035f, tread), V(half, tread - 0.05f), V(half, inner + 0.04f), V(half - 0.03f, inner) }, sides);
        for (int i = 0; i < blocks; i++)
        {
            foreach (int row in new[] { -1, 0, 1 })
            {
                Quaternion turn = Quaternion.Euler((i + (row == 0 ? 0.5f : 0f)) * 360f / blocks, 0f, 0f);
                Vector3 size = row == 0 ? new Vector3(0.1f, 0.035f, 0.088f) : new Vector3(0.085f, 0.05f, 0.075f);
                car.Box(turn * new Vector3(row * 0.101f, tread + (row == 0 ? 0.011f : 0.004f), 0f), size, 0.007f, turn * Quaternion.Euler(0f, row == 0 ? (i % 2 == 0 ? 22f : -22f) : 0f, row * -14f));
            }
        }
        // The rim: a deep dish, five double spokes and a cap.
        car.Use(Shiny, Rim);
        car.Turned(Vector3.zero, new[] { V(half - 0.03f, 0.262f), V(half - 0.012f, 0.255f), V(half - 0.015f, 0.232f), V(half - 0.11f, 0.215f) }, sides);
        car.Use(Dull, Dark);
        car.Turned(Vector3.zero, new[] { V(half - 0.1f, 0.24f), V(half - 0.12f, 0f) }, sides);
        car.Turned(Vector3.zero, new[] { V(-half + 0.05f, 0f), V(-half + 0.03f, 0.26f) }, sides);
        car.Use(Shiny, Rim);
        for (int i = 0; i < 5; i++)
        {
            foreach (float a in new[] { -10f, 10f })
            {
                Quaternion turn = Quaternion.Euler(i * 72f + a, 0f, 0f);
                car.Box(turn * new Vector3(half - 0.055f, 0.145f, 0f), new Vector3(0.05f, 0.18f, 0.04f), 0.012f, turn * Quaternion.Euler(0f, 0f, -9f));
            }
            car.Use(Shiny, Steel);
            Quaternion nut = Quaternion.Euler(i * 72f + 36f, 0f, 0f);
            car.Box(nut * new Vector3(half - 0.045f, 0.062f, 0f), new Vector3(0.03f, 0.022f, 0.022f), 0.005f, nut);
            car.Use(Shiny, Rim);
        }
        car.Turned(Vector3.zero, new[] { V(half - 0.09f, 0.085f), V(half - 0.045f, 0.08f), V(half - 0.035f, 0.045f), V(half - 0.01f, 0.04f), V(half - 0.004f, 0f) }, 14);
        car.place = usual;
    }

    // ---- Colors ----

    private static Texture2D Picture()
    {
        System.Random random = new System.Random(8);
        ColorUtility.TryParseHtmlString("#B79C73", out Color sand);
        Texture2D picture = new Texture2D(16, 128, TextureFormat.RGBA32, false);
        for (int x = 0; x < Colors.Length; x++)
        {
            ColorUtility.TryParseHtmlString("#" + Colors[x].hex, out Color color);
            for (int y = 0; y < 128; y++)
            {
                float height = y / 128f * 2f, dust = Mathf.Pow(Mathf.InverseLerp(1.05f, 0.25f, height), 1.6f) * Colors[x].dust * 0.72f;
                Color dusty = Color.Lerp(color, sand * Mathf.Lerp(0.95f, 0.75f, (float)random.NextDouble()), dust * Mathf.Lerp(0.8f, 1f, (float)random.NextDouble()));
                dusty.a = x == Tinted ? 0.8f : 1f;
                picture.SetPixel(x, y, dusty);
            }
        }
        File.WriteAllBytes(PicturePath, picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
        AssetDatabase.ImportAsset(PicturePath);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(PicturePath);
        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(PicturePath);
    }

    private static Material Material(string name, Texture2D picture, float metallic, float smooth, float seeThrough)
    {
        string path = $"Assets/Materials/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        // Only the sky is mirrored: the low sun itself would turn into big white blobs on the round edges.
        material.SetFloat("_SpecularHighlights", 0f);
        material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        material.SetTexture("_BaseMap", picture);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smooth);
        if (seeThrough < 1f)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, seeThrough));
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.SetShaderPassEnabled("DepthOnly", false);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
