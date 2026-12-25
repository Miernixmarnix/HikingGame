using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Builds what MenuStage films: the hiker of the HIXZ logo, the hill under him, a lower hill beside it, a
// wooded valley and the game's own mountains, all in the colors of the palette. It hangs high above the
// map and is saved switched off, so no other tool and no player ever meets it.
// In its own directions z points away from the camera, towards the sun, and the hiker's feet are at zero.
internal static class MenuStageBuilder
{
    private const string Folder = "Assets/Models/Menu", HikerMaterialPath = "Assets/Materials/M_MenuHiker.mat";
    private static readonly Vector3 Place = new Vector3(0f, 1500f, 0f);
    private const float SunBesideHiker = 2.2f; // degrees to the right of the hiker, halfway the pan

    private const float HikerHeight = 1.85f, HikerThickness = 0.14f;
    private const int Seed = 5;

    // The logo figure, traced from the logo file and cut into a body and two arms. The feet are at y = 0 and he is
    // 451 high. Together these are exactly the logo; don't change his shape. What sticks out at the joints, and the
    // finger of the arm on his hip, hides behind the rest until he moves.
    private static readonly int[] Body =
    {
        123,449, 101,449, 87,444, 84,439, 81,439, 81,435, 73,424, 72,409, 77,404, 78,393, 82,394, 84,386, 89,385, 92,382, 93,370, 80,354, 58,344,
        54,334, 56,320, 61,310, 65,307, 71,296, 76,277, 76,213, 63,166, 60,128, 50,100, 44,66, 44,53, 34,19, 34,8, 41,2, 53,2, 61,12,
        74,54, 77,78, 81,88, 94,146, 102,166, 110,177, 116,177, 118,175, 124,157, 126,76, 130,48, 129,25, 132,8, 136,2, 142,0, 151,1, 156,5,
        158,11, 154,139, 156,147, 155,185, 149,220, 150,251, 154,286, 169,327, 174,337, 172,350, 164,359, 154,361, 142,360, 136,363, 127,376, 126,381, 129,385,
        132,385, 133,389, 136,390, 136,393, 139,396, 140,406, 137,408, 141,412, 141,422, 144,430, 142,438, 131,444, 129,447,
    };
    private static readonly int[] LeftUpperArm = // left and right as we see him
    {
        70,345, 58,344, 33,318, 21,303, 0,269, 0,263, 6,257, 16,255, 26,262, 28,272, 43,286, 61,310, 72,316, 78,330,
    };
    private static readonly int[] LeftForearm =
    {
        0,269, 0,263, 14,250, 42,236, 65,229, 72,229, 78,228, 97,225, 99,229, 97,233, 80,238, 77,244, 71,246, 36,263, 28,270, 24,277, 14,281,
        5,277,
    };
    private static readonly int[] RightUpperArm =
    {
        152,350, 158,334, 169,327, 176,338, 199,346, 236,365, 239,369, 237,375, 230,384, 215,382, 201,376, 169,366, 160,361,
    };
    private static readonly int[] RightForearm =
    {
        236,365, 239,369, 237,375, 195,416, 171,430, 144,441, 132,440, 130,430, 141,422, 145,425, 151,423, 158,415, 192,387, 201,376, 210,364, 224,359,
    };
    private static readonly Vector2 LeftShoulder = new Vector2(62f, 328f), LeftElbow = new Vector2(14f, 267f), RightShoulder = new Vector2(163f, 345f), RightElbow = new Vector2(223f, 371f);
    private const float LogoHeight = 451f, BetweenFeet = 97f;

    // Squares of the palette.
    private static readonly Vector2 LightGreen = Swatch(0, 0), DarkGreen = Swatch(1, 0), Green = Swatch(3, 0), GreyRock = Swatch(0, 1);
    private static Vector2 Swatch(int column, int row) => new Vector2((column + 0.5f) / 4f, (row + 0.5f) / 4f);

    internal static MenuStage Build(StartMenu menu)
    {
        MenuStage stage = menu.GetComponentInChildren<MenuStage>(true);
        if (stage == null)
        {
            stage = new GameObject("Stage").AddComponent<MenuStage>();
            Undo.RegisterCreatedObjectUndo(stage.gameObject, "Setup Start Menu");
            stage.transform.SetParent(menu.transform, false);
        }
        Undo.RecordObject(stage, "Setup Start Menu");
        stage.gameObject.SetActive(true); // or the ground below can't be found
        string hikerSettings = stage.hiker != null ? EditorJsonUtility.ToJson(stage.hiker) : null;
        while (stage.transform.childCount > 0) Undo.DestroyObjectImmediate(stage.transform.GetChild(0).gameObject);
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models", "Menu");

        Vector3 toSun = SunAt(menu.dayNight, stage.hour);
        stage.transform.SetPositionAndRotation(Place, Quaternion.Euler(0f, Mathf.Atan2(toSun.x, toSun.z) * Mathf.Rad2Deg - SunBesideHiker, 0f));

        Material world = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        stage.hiker = BuildHiker(stage.transform, hikerSettings);
        MeshRenderer hill = Add(stage.transform, "Hill", Save(LandMesh("MenuHill", new Rect(-46f, -15f, 92f, 62f), 1.15f, HillHeight, 0.13f)), world);
        Add(stage.transform, "Valley", Save(LandMesh("MenuValley", new Rect(-340f, 30f, 680f, 330f), 11f, ValleyHeight, 1.6f)), world).shadowCastingMode = ShadowCastingMode.Off;
        AddMountains(stage.transform, world);
        // Only to find the ground; the hill doesn't keep it.
        MeshCollider ground = hill.gameObject.AddComponent<MeshCollider>();
        Physics.SyncTransforms();
        AddTrees(stage.transform, ground);
        AddGrass(stage.transform, ground);
        Object.DestroyImmediate(ground);

        EditorUtility.SetDirty(stage);
        stage.gameObject.SetActive(false);
        return stage;
    }

    private static Vector3 SunAt(DayNightCycle cycle, float hour)
    {
        cycle.StartShowing();
        cycle.Hour = hour;
        cycle.Show();
        Vector3 toSun = cycle.ToSun;
        cycle.StopShowing();
        return toSun;
    }

    // ---- Land ----

    // A rounded top that goes over into even slopes.
    private static float Dome(float x, float z, float round, float steep) => -steep * round * (Mathf.Sqrt(1f + (x * x + z * z) / (round * round)) - 1f);

    private static float HillHeight(float x, float z)
    {
        float hill = Dome(x, z * 0.9f, 7f, 0.6f);
        float beside = -0.5f + Dome((x - 8.4f) * 0.8f, z - 10f, 4.5f, 0.5f);
        float left = -6.5f + Dome((x + 19f) * 0.8f, z - 16f, 9f, 0.5f);
        float away = Mathf.InverseLerp(1.2f, 7f, new Vector2(x, z).magnitude);
        float bumps = (Mathf.PerlinNoise(x * 0.23f + 40f, z * 0.23f + 12f) - 0.5f) * 1.1f * away;
        return SmoothMax(SmoothMax(hill, beside, 1.4f), left, 1.4f) + bumps;
    }

    // Two slopes that meet without a crease.
    private static float SmoothMax(float a, float b, float round)
    {
        float t = Mathf.Clamp01(0.5f + 0.5f * (a - b) / round);
        return Mathf.Lerp(b, a, t) + round * t * (1f - t);
    }

    // Low ridges, one behind the other. Lowest in the middle, so nothing gets in the way behind the hiker.
    private static float ValleyHeight(float x, float z)
    {
        float Noise(float size, float shift) => Mathf.PerlinNoise(x / size + shift, z / size + shift * 1.7f);
        float crest = 1f - Mathf.Abs(2f * Noise(120f, 7f) - 1f);
        float aside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 170f, Mathf.Abs(x - 5f)));
        float far = Mathf.InverseLerp(30f, 330f, z);
        return Mathf.Lerp(-30f, -20f, far) + crest * crest * Mathf.Lerp(8f, 22f, aside) * Mathf.Lerp(0.8f, 1.3f, far) + 3f * Noise(34f, 21f);
    }

    // Uneven triangles in flat colors, like the rest of the game.
    private static Mesh LandMesh(string name, Rect area, float size, System.Func<float, float, float> heightAt, float rough)
    {
        System.Random random = new System.Random(Seed);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        int columns = Mathf.CeilToInt(area.width / size), rows = Mathf.CeilToInt(area.height / size);
        Vector3[,] points = new Vector3[columns + 1, rows + 1];
        for (int c = 0; c <= columns; c++)
        {
            for (int r = 0; r <= rows; r++)
            {
                float x = area.xMin + (c + Range(-0.32f, 0.32f)) * size, z = area.yMin + (r + Range(-0.32f, 0.32f)) * size;
                bool flat = new Vector2(x, z).magnitude < 1.4f; // under his feet
                points[c, r] = new Vector3(x, heightAt(x, z) + (flat ? 0f : Range(-rough, rough)), z);
            }
        }
        if (name == "MenuHill") LevelUnderFeet(points);

        List<Vector3> corners = new List<Vector3>();
        List<Vector2> colors = new List<Vector2>();
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            corners.Add(a); corners.Add(b); corners.Add(c);
            Vector3 middle = (a + b + c) / 3f, normal = Vector3.Cross(b - a, c - a).normalized;
            float shade = Mathf.PerlinNoise(middle.x / size * 0.16f + 9f, middle.z / size * 0.16f + 3f) + Range(-0.17f, 0.17f);
            Vector2 color = normal.y < 0.62f ? GreyRock : shade > 0.56f ? LightGreen : shade > 0.36f ? Green : DarkGreen;
            colors.Add(color); colors.Add(color); colors.Add(color);
        }
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                Vector3 a = points[c, r], b = points[c, r + 1], d = points[c + 1, r + 1], e = points[c + 1, r];
                if ((c + r) % 2 == 0) { Triangle(a, b, d); Triangle(a, d, e); }
                else { Triangle(a, b, e); Triangle(b, d, e); }
            }
        }
        return MakeMesh(name, corners, colors);
    }

    // The points around him are all as high as his feet, so he stands on a small flat top.
    private static void LevelUnderFeet(Vector3[,] points)
    {
        for (int c = 0; c < points.GetLength(0); c++)
        {
            for (int r = 0; r < points.GetLength(1); r++)
            {
                if (new Vector2(points[c, r].x, points[c, r].z).magnitude < 1.4f) points[c, r].y = 0f;
            }
        }
    }

    private static Mesh MakeMesh(string name, List<Vector3> corners, List<Vector2> colors)
    {
        Mesh mesh = new Mesh { name = name, indexFormat = corners.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(corners);
        if (colors != null) mesh.SetUVs(0, colors);
        mesh.SetTriangles(Enumerable.Range(0, corners.Count).ToArray(), 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---- Mountains, trees and grass ----

    // x, z, how low the foot is, size, turn, stretch upwards. The last number picks the model.
    private static readonly float[][] Mountains =
    {
        new[] { -135f, 330f, -34f, 2.3f, 40f, 1.05f, 0f },
        new[] { 150f, 370f, -36f, 2.6f, 200f, 1.0f, 1f },
        new[] { -30f, 560f, -44f, 3.6f, 120f, 0.72f, 0f },
        new[] { -330f, 520f, -44f, 4.2f, 260f, 1.15f, 1f },
        new[] { 330f, 560f, -44f, 4.4f, 75f, 1.1f, 0f },
        new[] { -185f, 640f, -40f, 3.8f, 20f, 1.45f, 1f },
        new[] { -100f, 690f, -44f, 4.4f, 100f, 1.35f, 1f },
        new[] { -30f, 700f, -44f, 4.4f, 230f, 1.15f, 1f },
        new[] { 130f, 800f, -50f, 5.6f, 310f, 1.2f, 0f },
        new[] { -240f, 860f, -50f, 5.6f, 160f, 1.35f, 1f },
        new[] { 640f, 850f, -50f, 6.4f, 20f, 1.2f, 1f },
        new[] { -720f, 800f, -50f, 6.4f, 330f, 1.2f, 0f },
    };

    private static void AddMountains(Transform stage, Material material)
    {
        Mesh[] models = { LoadMesh("Assets/Models/Terrain/Mountain_B.fbx", "Mountain_B"), LoadMesh("Assets/Models/Terrain/Mountain_C.fbx", "Mountain_C") };
        foreach (float[] m in Mountains)
        {
            Transform mountain = Add(stage, "Mountain", models[(int)m[6]], material).transform;
            mountain.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            mountain.localPosition = new Vector3(m[0], m[2], m[1]);
            mountain.localRotation = Quaternion.Euler(0f, m[4], 0f);
            mountain.localScale = new Vector3(m[3], m[3] * m[5], m[3]);
        }
    }

    private static Mesh LoadMesh(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().First(m => m.name == name);

    private static readonly string[] Conifers = { "SM_Pine_A", "SM_Pine_B", "SM_Pine_C", "SM_Spruce_A", "SM_Fir_A" };

    private static void AddTrees(Transform stage, Collider ground)
    {
        Transform trees = new GameObject("Trees").transform;
        trees.SetParent(stage, false);
        System.Random random = new System.Random(Seed);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        void AddOnHill(string prefab, float x, float z, float size, float turn) => AddTree(trees, prefab, x, z, size, turn, HeightOn(ground, x, z) - 0.06f, true);

        // Placed by hand: a few on the lower hill beside him, never close to him.
        AddOnHill("SM_Spruce_A", 8.5f, 11f, 0.27f, 20f);
        AddOnHill("SM_FirYoung_A", 7.2f, 10.2f, 0.38f, 70f);
        AddOnHill("SM_Pine_B", 9.8f, 10f, 0.3f, 130f);
        AddOnHill("SM_Fir_A", 11.4f, 12f, 0.44f, 250f);
        AddOnHill("SM_Pine_A", 13.5f, 10f, 0.42f, 310f);
        AddOnHill("SM_Boulder_A", 5.4f, 1.4f, 0.3f, 40f);
        AddOnHill("SM_Rock_A", 4.4f, 0.6f, 0.45f, 100f);
        AddOnHill("SM_Rock_B", -4.8f, 0.2f, 0.6f, 200f);

        for (int i = 0, placed = 0; i < 4000 && placed < 190; i++)
        {
            float x = Range(-190f, 190f), z = Range(48f, 230f);
            if (Mathf.PerlinNoise(x / 38f + 3f, z / 38f + 8f) < 0.42f || Mathf.Abs(x) > z * 0.95f + 20f) continue;
            float y = ValleyHeight(x, z);
            if (y > -4f && Mathf.Abs(x - 3f) < 22f) continue;
            AddTree(trees, Conifers[random.Next(Conifers.Length)], x, z, Range(0.8f, 1.25f), Range(0f, 360f), y - 0.8f);
            placed++;
        }
    }

    private static float HeightOn(Collider ground, float x, float z)
    {
        Transform stage = ground.transform.parent;
        return ground.Raycast(new Ray(stage.TransformPoint(new Vector3(x, 50f, z)), Vector3.down), out RaycastHit hit, 200f) ? stage.InverseTransformPoint(hit.point).y : HillHeight(x, z);
    }

    // Only what can be seen of a prefab: no colliders, no chopping, no squirrels.
    private static void AddTree(Transform parent, string prefab, float x, float z, float size, float turn, float y, bool shadow = false)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitPrefabBuilder.PrefabFolder}/{prefab}.prefab");
        MeshFilter filter = model.GetComponentInChildren<MeshFilter>();
        MeshRenderer renderer = Add(parent, prefab, filter.sharedMesh, null);
        renderer.sharedMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
        if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.transform.localPosition = new Vector3(x, y, z);
        renderer.transform.localRotation = Quaternion.Euler(0f, turn, 0f) * filter.transform.rotation;
        renderer.transform.localScale = Vector3.Scale(filter.transform.lossyScale, Vector3.one * size);
    }

    // The grass shader works with places in the world, so this mesh is not turned along with the stage.
    private static void AddGrass(Transform stage, Collider hill)
    {
        System.Random random = new System.Random(Seed);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        Color32[] greens = { new Color32(96, 128, 78, 255), new Color32(84, 114, 72, 255), new Color32(68, 94, 60, 255) };
        List<Vector3> feet = new List<Vector3>(), normals = new List<Vector3>();
        List<Color32> colors = new List<Color32>();
        List<Vector4> blades = new List<Vector4>();
        List<int> triangles = new List<int>();

        for (float x = -17f; x < 18f; x += 0.22f)
        {
            for (float z = -11.6f; z < 12f; z += 0.22f)
            {
                Vector2 spot = new Vector2(x + Range(0f, 0.22f), z + Range(0f, 0.22f));
                float patch = Mathf.PerlinNoise(spot.x * 0.3f + 50f, spot.y * 0.3f + 80f);
                float toFeet = new Vector2(spot.x * 0.8f, spot.y * (spot.y < 0f ? 0.45f : 1f)).magnitude; // longer towards the camera
                if (toFeet < 0.5f) continue;
                float size = Mathf.Lerp(0.55f, 0.85f, Mathf.InverseLerp(0.15f, 0.6f, patch)) * Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(0.5f, 2.2f, toFeet));
                Vector3 ground = stage.TransformPoint(new Vector3(spot.x, HeightOn(hill, spot.x, spot.y), spot.y));
                Color green = greens[random.Next(greens.Length)];
                float turn = Range(0f, 6.28f);
                for (int b = 0; b < 4; b++)
                {
                    float angle = turn + b * 1.57f + Range(-0.5f, 0.5f), wide = Range(0.035f, 0.065f), tall = Range(0.18f, 0.36f) * size, lean = Range(0.05f, 0.2f) * size;
                    Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)), across = new Vector3(outward.z, 0f, -outward.x);
                    Color32 color = green * Range(0.86f, 1.12f);
                    color.a = (byte)random.Next(256);
                    int first = feet.Count;
                    for (int i = 0; i < 4; i++) { feet.Add(ground + outward * 0.12f); normals.Add(Vector3.up); colors.Add(color); }
                    blades.Add(new Vector4(-across.x * wide, -0.08f, -across.z * wide, 0f));
                    blades.Add(new Vector4(across.x * wide, -0.08f, across.z * wide, 0f));
                    blades.Add(new Vector4(outward.x * wide * 0.8f, -0.08f, outward.z * wide * 0.8f, 0f));
                    blades.Add(new Vector4(outward.x * lean, tall, outward.z * lean, 1f));
                    triangles.AddRange(new[] { first, first + 3, first + 2, first + 2, first + 3, first + 1 });
                }
            }
        }

        Mesh mesh = new Mesh { name = "MenuGrass", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(feet);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetUVs(0, blades);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        MeshRenderer renderer = Add(stage, "Grass", Save(mesh), AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Grass.mat"));
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    // ---- Hiker ----

    private static Material HikerMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(HikerMaterialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", new Color(0.02f, 0.022f, 0.026f)); // MenuStage shows its own color
        material.SetFloat("_Smoothness", 0f);
        material.SetFloat("_SpecularHighlights", 0f);
        material.SetFloat("_EnvironmentReflections", 0f);
        material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        AssetDatabase.CreateAsset(material, HikerMaterialPath);
        return material;
    }

    private static MenuHiker BuildHiker(Transform stage, string settings)
    {
        Material material = HikerMaterial();
        MeshRenderer body = Add(stage, "Hiker", Save(PartMesh("MenuHiker", Body, new Vector2(BetweenFeet, 0f), new Vector2(66f, 325f), 15f, HikerThickness)), material);
        body.transform.localPosition = Vector3.down * 0.015f; // so the feet never float above a slope
        MenuHiker hiker = body.gameObject.AddComponent<MenuHiker>();
        if (settings != null) EditorJsonUtility.FromJsonOverwrite(settings, hiker);

        Transform Part(string name, Transform parent, Vector2 parentJoint, int[] shape, Vector2 joint, Vector2 disc, float radius, float thickness)
        {
            Transform part = Add(parent, name, Save(PartMesh("MenuHiker" + name, shape, joint, disc, radius, thickness)), material).transform;
            part.localPosition = (joint - parentJoint) * (HikerHeight / LogoHeight);
            return part;
        }
        // Each a little thinner than the last, so no two sides are in exactly the same place.
        Vector2 feet = new Vector2(BetweenFeet, 0f);
        hiker.leftShoulder = Part("LeftUpperArm", body.transform, feet, LeftUpperArm, LeftShoulder, LeftElbow, 13f, HikerThickness * 0.94f);
        hiker.leftElbow = Part("LeftForearm", hiker.leftShoulder, LeftShoulder, LeftForearm, LeftElbow, LeftElbow, 0f, HikerThickness * 0.88f);
        hiker.rightShoulder = Part("RightUpperArm", body.transform, feet, RightUpperArm, RightShoulder, RightElbow, 11.5f, HikerThickness * 0.94f);
        hiker.rightElbow = Part("RightForearm", hiker.rightShoulder, RightShoulder, RightForearm, RightElbow, RightElbow, 0f, HikerThickness * 0.88f);
        return hiker;
    }

    // A flat shape with some thickness that turns around 'joint', and a round piece to keep a bent joint smooth.
    private static Mesh PartMesh(string name, int[] shape, Vector2 joint, Vector2 disc, float radius, float thickness)
    {
        List<Vector2> outline = new List<Vector2>(), round = new List<Vector2>();
        for (int i = 0; i < shape.Length; i += 2) outline.Add(new Vector2(shape[i], shape[i + 1]));
        for (int i = 0; i < 20 && radius > 0f; i++) round.Add(disc + radius * new Vector2(Mathf.Cos(i * Mathf.PI / 10f), Mathf.Sin(i * Mathf.PI / 10f)));

        List<Vector3> corners = new List<Vector3>();
        Vector3 front = Vector3.back * (thickness * 0.5f), back = -front;
        foreach (List<Vector2> points in new[] { outline, round })
        {
            if (points.Count == 0) continue;
            List<Vector2> edge = points.Select(p => (p - joint) * (HikerHeight / LogoHeight)).ToList();
            if (Area(edge) < 0f) edge.Reverse(); // counterclockwise
            foreach (Vector2[] t in Triangulate(edge))
            {
                // The camera looks at the side where z is lowest.
                corners.Add((Vector3)t[0] + front); corners.Add((Vector3)t[2] + front); corners.Add((Vector3)t[1] + front);
                corners.Add((Vector3)t[0] + back); corners.Add((Vector3)t[1] + back); corners.Add((Vector3)t[2] + back);
            }
            for (int i = 0; i < edge.Count; i++)
            {
                Vector3 a = edge[i], b = edge[(i + 1) % edge.Count];
                corners.Add(a + front); corners.Add(b + front); corners.Add(b + back);
                corners.Add(a + front); corners.Add(b + back); corners.Add(a + back);
            }
        }
        return MakeMesh(name, corners, null);
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    private static float Area(List<Vector2> p) => p.Select((a, i) => a.x * p[(i + 1) % p.Count].y - p[(i + 1) % p.Count].x * a.y).Sum() * 0.5f;

    // Cuts off one corner at a time.
    private static List<Vector2[]> Triangulate(List<Vector2> loop)
    {
        List<Vector2> left = new List<Vector2>(loop);
        List<Vector2[]> triangles = new List<Vector2[]>();
        while (left.Count > 3)
        {
            int ear = -1;
            for (int i = 0; i < left.Count && ear < 0; i++)
            {
                Vector2 a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                if (Cross(a, b, c) <= 1e-9f) continue;
                if (!left.Any(p => p != a && p != b && p != c && Cross(a, b, p) >= 0f && Cross(b, c, p) >= 0f && Cross(c, a, p) >= 0f)) ear = i;
            }
            if (ear < 0)
            {
                // Three points in a line.
                ear = Enumerable.Range(0, left.Count).First(i => Mathf.Abs(Cross(left[(i + left.Count - 1) % left.Count], left[i], left[(i + 1) % left.Count])) <= 1e-7f);
            }
            else triangles.Add(new[] { left[(ear + left.Count - 1) % left.Count], left[ear], left[(ear + 1) % left.Count] });
            left.RemoveAt(ear);
        }
        triangles.Add(left.ToArray());
        return triangles;
    }

    // ---- Files ----

    private static MeshRenderer Add(Transform parent, string name, Mesh mesh, Material material)
    {
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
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
            Copy(mesh, file.mesh);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(file.mesh);
        }
        EditorUtility.SetDirty(file);
        AssetDatabase.SaveAssetIfDirty(file);
        return file.mesh;
    }

    // EditorUtility.CopySerialized would keep showing the old mesh until Unity restarts.
    private static void Copy(Mesh from, Mesh to)
    {
        List<Vector4> uvs = new List<Vector4>();
        from.GetUVs(0, uvs);
        to.Clear();
        to.indexFormat = from.indexFormat;
        to.vertices = from.vertices;
        to.normals = from.normals;
        to.colors32 = from.colors32;
        if (uvs.Count > 0) to.SetUVs(0, uvs);
        to.triangles = from.triangles;
        to.RecalculateBounds();
        to.UploadMeshData(false);
    }
}
