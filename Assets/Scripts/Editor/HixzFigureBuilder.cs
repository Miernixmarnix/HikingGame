using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Makes the figure of the HIXZ logo in 3D: one closed, smooth skin around a body, a head with curls, and soft tubes for the
// arms and legs. All widths are measured on the logo. x is to his right, y up from the soles and z to his front, in units
// of the logo, which is 998 high. The skin is made with his arms half raised; HixzFigure holds the pose of the logo.
internal static class HixzFigureBuilder
{
    internal const string Folder = "Assets/Prefabs/Player/HIXZ Figure", PrefabPath = Folder + "/HIXZ Figure.prefab";
    private const float Unit = HixzFigure.Unit, Cell = 6.4f;

    // His joints.
    private const float HipHigh = 430f, HipWide = 53f, Thigh = 202f, Shin = 200f, Ankle = 33f, Spine = 60f;
    private const float ShoulderHigh = 741f, ShoulderWide = 114f, UpperArm = 185f, Forearm = 160f, Hand = 90f, HeadHigh = 836f, HairHigh = 922f;

    // Height, and half the width and half the depth there.
    private static readonly float[,] Body =
    {
        { 320, 16, 12 }, { 360, 34, 26 }, { 385, 50, 36 }, { 400, 62, 38 }, { 415, 72, 40 }, { 430, 72.5f, 42 }, { 450, 75, 44 }, { 480, 79.5f, 46.5f }, { 510, 81.5f, 48.5f }, { 545, 81.5f, 50 },
        { 580, 82.5f, 51 }, { 611, 86, 53 }, { 640, 93.5f, 57 }, { 670, 102, 60 }, { 700, 111, 61 }, { 730, 115, 59 }, { 752, 112, 54 }, { 768, 100, 49 },
        { 782, 80, 45 }, { 794, 62, 42 }, { 806, 51, 40 }, { 820, 45, 39 }, { 840, 41, 38 }, { 865, 39, 38 }, { 890, 38, 38 },
    };
    // Along the limb from the shoulder or the hip, and half the thickness there.
    private static readonly float[,] Arm = { { 0, 32 }, { 60, 31 }, { 120, 30 }, { 185, 29.5f }, { 240, 26.3f }, { 300, 24.3f }, { 340, 24.5f }, { 375, 29.5f }, { 405, 29 } };
    private static readonly float[,] Leg = { { 0, 35 }, { 30, 38.5f }, { 55, 39.5f }, { 85, 37 }, { 120, 35.3f }, { 160, 34.8f }, { 230, 34 }, { 300, 32.5f }, { 350, 31.7f }, { 402, 30.5f } };

    private struct Curl { public Vector3 at; public float size; }
    private static readonly Vector3 HeadMiddle = new Vector3(0f, 922f, 2f), Skull = new Vector3(60f, 64f, 62f);

    [MenuItem("Trailhead/Build HIXZ Figure")]
    internal static void Build()
    {
        if (!Directory.Exists(Folder)) { Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }
        Mesh mesh = Skin();
        MeshFile file = AssetDatabase.LoadAssetAtPath<MeshFile>(Folder + "/HIXZ Skin.asset");
        if (file == null)
        {
            file = ScriptableObject.CreateInstance<MeshFile>();
            AssetDatabase.CreateAsset(file, Folder + "/HIXZ Skin.asset");
        }
        if (file.mesh != null)
        {
            // Point by point: EditorUtility.CopySerialized leaves the old size on the graphics card.
            Mesh old = file.mesh;
            old.Clear();
            old.vertices = mesh.vertices;
            old.normals = mesh.normals;
            old.triangles = mesh.triangles;
            old.boneWeights = mesh.boneWeights;
            old.RecalculateBounds();
            old.UploadMeshData(false);
            Object.DestroyImmediate(mesh);
            mesh = old;
        }
        else { file.mesh = mesh; AssetDatabase.AddObjectToAsset(mesh, file); }
        mesh.name = "HIXZ Skin";
        EditorUtility.SetDirty(mesh);
        EditorUtility.SetDirty(file);

        Material paint = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/HIXZ Paint.mat");
        if (paint == null)
        {
            paint = new Material(Shader.Find("Trailhead/Figure"));
            AssetDatabase.CreateAsset(paint, Folder + "/HIXZ Paint.mat");
        }

        GameObject root = new GameObject("HIXZ Figure");
        try
        {
            HixzFigure figure = root.AddComponent<HixzFigure>();
            Wire(figure, mesh, paint);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[HIXZ Figure] Made with {mesh.vertexCount} points and {mesh.triangles.Length / 3} triangles.");
    }

    // ---- The prefab ----

    private static Transform Joint(string name, Transform parent, float x, float y, float z = 0f)
    {
        Transform joint = new GameObject(name).transform;
        joint.SetParent(parent, false);
        joint.localPosition = new Vector3(x, y, z) * Unit;
        return joint;
    }

    private static void Wire(HixzFigure figure, Mesh mesh, Material paint)
    {
        Transform root = figure.transform;
        PlayerFigure.Measures m = figure.size;
        m.hipHigh = HipHigh * Unit; m.hipWide = HipWide * Unit; m.thigh = Thigh * Unit; m.shin = Shin * Unit; m.ankle = Ankle * Unit;
        m.spine = Spine * Unit; m.neckHigh = (828f - HipHigh - Spine) * Unit; m.shoulderHigh = (ShoulderHigh - HipHigh - Spine) * Unit; m.shoulderWide = ShoulderWide * Unit;
        m.upperArm = UpperArm * Unit; m.forearm = Forearm * Unit; m.hand = Hand * Unit;
        m.ball = 50f * Unit; m.heel = 12f * Unit;
        m.thighWide = 46f * Unit; m.ankleWide = 34f * Unit; m.footWide = 33f * Unit; m.legGap = 0.025f;
        m.bodyWide = 92f * Unit; m.bodyDeep = 57f * Unit; m.armWide = 27f * Unit;
        m.stepsApart = 0.108f; m.stepsApartRunning = 0.092f;
        m.pack = new Vector2(0.03f, -0.2f);
        m.hairHigh = (HairHigh - HeadHigh) * Unit;

        figure.hips = Joint("Hips", root, 0f, HipHigh);
        figure.chest = Joint("Chest", figure.hips, 0f, Spine);
        figure.head = Joint("Head", figure.chest, 0f, HeadHigh - HipHigh - Spine);
        figure.hair = Joint("Hair", figure.head, 0f, HairHigh - HeadHigh);
        figure.thighs = new Transform[2]; figure.shins = new Transform[2]; figure.feet = new Transform[2];
        figure.arms = new Transform[2]; figure.forearms = new Transform[2]; figure.hands = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1;
            figure.thighs[i] = Joint("Thigh", figure.hips, side * HipWide, 0f);
            figure.shins[i] = Joint("Shin", figure.thighs[i], 0f, -Thigh);
            figure.feet[i] = Joint("Foot", figure.shins[i], 0f, -Shin);
            figure.arms[i] = Joint("Upper Arm", figure.chest, side * ShoulderWide, ShoulderHigh - HipHigh - Spine);
            figure.forearms[i] = Joint("Forearm", figure.arms[i], 0f, -UpperArm);
            figure.hands[i] = Joint("Hand", figure.forearms[i], 0f, -Forearm);
        }

        // The backpack that his shadow wears is the one of the low poly hiker.
        LowPolyHiker hiker = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Hiker Low Poly/Hiker Low Poly.prefab").GetComponent<LowPolyHiker>();
        figure.pack = Object.Instantiate(hiker.pack, figure.chest);
        figure.pack.name = "Backpack";
        figure.pack.localPosition = new Vector3(0f, m.pack.x, m.pack.y);
        figure.pack.gameObject.SetActive(false);

        // As the skin was made: straight arms and legs.
        for (int i = 0; i < 2; i++)
        {
            figure.arms[i].localRotation = Quaternion.FromToRotation(Vector3.down, HixzFigure.ArmRest(i));
            figure.thighs[i].localRotation = Quaternion.FromToRotation(Vector3.down, HixzFigure.LegRest(i));
        }

        Transform small = Joint("Bones", root, 0f, 0f), folded = Joint("Own Bones", root, 0f, 0f);
        figure.bones = new Transform[HixzFigure.BoneCount];
        for (int k = 0; k < figure.bones.Length; k++) figure.bones[k] = Joint(BoneName(k), small, 0f, 0f);
        figure.ownBones = figure.bones.Select((bone, k) => k < HixzFigure.Neck || k >= HixzFigure.Bone(true, 0, 0) ? bone : Joint(bone.name, folded, 0f, 0f)).ToArray();
        figure.fromInside = false;
        figure.whole = Renderer("Figure", root, figure.bones, mesh, paint);
        figure.own = Renderer("Seen By Himself", root, figure.ownBones, mesh, paint);
        figure.own.shadowCastingMode = ShadowCastingMode.Off;

        HixzFigure.BeingMade = true;
        figure.Follow(true, true);
        HixzFigure.BeingMade = false;
        mesh.bindposes = figure.bones.Select(bone => bone.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
        EditorUtility.SetDirty(mesh);
        figure.StandLikeLogo(0);
        figure.SeenFrom(false);
    }

    private static string BoneName(int k)
    {
        string[] first = { "Hips", "Back", "Chest", "Neck", "Head", "Hair" };
        if (k < first.Length) return first[k];
        int arms = HixzFigure.ArmBones.Length, legs = HixzFigure.LegBones.Length;
        k -= first.Length;
        if (k < arms * 2) return $"{(k < arms ? "Left" : "Right")} Arm {k % arms}";
        k -= arms * 2;
        return $"{(k < legs ? "Left" : "Right")} Leg {k % legs}";
    }

    private static SkinnedMeshRenderer Renderer(string name, Transform root, Transform[] bones, Mesh mesh, Material paint)
    {
        SkinnedMeshRenderer skin = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root, false);
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = bones[HixzFigure.Hips];
        skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
        skin.sharedMaterial = paint;
        skin.quality = SkinQuality.Bone4;
        skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return skin;
    }

    // ---- The shape ----

    private static readonly List<Curl> curls = new List<Curl>();

    // Small curls all around the head, and none in the face.
    private static void MakeCurls()
    {
        curls.Clear();
        System.Random luck = new System.Random(5);
        float R(float from, float to) => Mathf.Lerp(from, to, (float)luck.NextDouble());
        const int count = 190;
        for (int i = 0; i < count; i++)
        {
            float up = 1f - 2f * (i + 0.5f) / count, around = i * 2.39996f;
            Vector3 way = new Vector3(Mathf.Sqrt(1f - up * up) * Mathf.Cos(around), up, Mathf.Sqrt(1f - up * up) * Mathf.Sin(around));
            way = (way + new Vector3(R(-0.1f, 0.1f), R(-0.1f, 0.1f), R(-0.1f, 0.1f))).normalized;
            if (way.y < -0.8f) continue;
            // His face: an oval below the curls on his forehead.
            float faceSide = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg / 50f, faceUp = (way.y + 0.42f) / 0.66f;
            if (way.z > 0f && faceSide * faceSide + faceUp * faceUp < 1f) continue;
            float size = R(10f, 15f);
            curls.Add(new Curl { at = HeadMiddle + Vector3.Scale(way, new Vector3(78.5f, 78f, 77f) - Vector3.one * (size - R(-3f, 3f))), size = size });
        }
        // The bumps that stand out most in the logo.
        for (int side = -1; side <= 1; side += 2)
        {
            curls.Add(new Curl { at = HeadMiddle + new Vector3(side * 38f, 55f, 0f), size = 13f });
            curls.Add(new Curl { at = HeadMiddle + new Vector3(side * 54f, -50f, 0f), size = 14f });
        }
    }

    private static float Table(float[,] table, float at, int column)
    {
        int last = table.GetLength(0) - 1;
        if (at <= table[0, 0]) return table[0, column];
        if (at >= table[last, 0]) return table[last, column];
        int i = 0;
        while (table[i + 1, 0] < at) i++;
        // Smooth through the points.
        float P(int k) => table[Mathf.Clamp(k, 0, last), column];
        float X(int k) => table[Mathf.Clamp(k, 0, last), 0];
        float width = X(i + 1) - X(i), t = (at - X(i)) / width;
        float m0 = i == 0 ? (P(1) - P(0)) : (P(i + 1) - P(i - 1)) / (X(i + 1) - X(i - 1)) * width;
        float m1 = i + 1 == last ? (P(last) - P(last - 1)) : (P(i + 2) - P(i)) / (X(i + 2) - X(i)) * width;
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * P(i) + (t3 - 2f * t2 + t) * m0 + (3f * t2 - 2f * t3) * P(i + 1) + (t3 - t2) * m1;
    }

    // The smooth lowest of two, with a round fillet where they meet.
    private static float Melt(float a, float b, float round)
    {
        float h = Mathf.Max(round - Mathf.Abs(a - b), 0f) / round;
        return Mathf.Min(a, b) - h * h * round * 0.25f;
    }

    private static float Trunk(Vector3 p)
    {
        float y = Mathf.Clamp(p.y, 320f, 890f), wide = Table(Body, y, 1), deep = Table(Body, y, 2);
        float x = p.x / wide, z = p.z / deep, r = Mathf.Sqrt(x * x + z * z);
        float d = r < 0.001f ? -deep : r * (r - 1f) / Mathf.Sqrt(x * x / (wide * wide) + z * z / (deep * deep));
        float slope = (Table(Body, Mathf.Min(y + 2f, 890f), 1) - Table(Body, Mathf.Max(y - 2f, 320f), 1)) / 4f;
        d /= Mathf.Sqrt(1f + slope * slope);
        return Mathf.Max(-Melt(-d, p.y - 402f, 46f), p.y - 880f);
    }

    private static Vector3 Root(bool leg, int i) => new Vector3((i * 2 - 1) * (leg ? HipWide : ShoulderWide), leg ? HipHigh : ShoulderHigh, 0f);
    private static Vector3 Way(bool leg, int i) => leg ? HixzFigure.LegRest(i) : HixzFigure.ArmRest(i);

    private static float ArmShape(Vector3 p, int i)
    {
        Vector3 off = p - Root(false, i), way = Way(false, i);
        float s = Mathf.Clamp(Vector3.Dot(off, way), 0f, UpperArm + Forearm + Hand - 30f);
        off -= way * s;
        // The hand is a little flat, like a mitten.
        float flat = Mathf.Lerp(1f, 1.4f, Mathf.InverseLerp(UpperArm + Forearm - 5f, UpperArm + Forearm + 40f, s));
        Vector3 thin = new Vector3(-way.y, way.x, 0f);
        off += thin * (Vector3.Dot(off, thin) * (flat - 1f));
        return (off.magnitude - Table(Arm, s, 1)) / Mathf.Sqrt(flat);
    }

    private static float LegShape(Vector3 p, int i)
    {
        Vector3 off = p - Root(true, i), way = Way(true, i);
        float s = Mathf.Clamp(Vector3.Dot(off, way), 0f, Thigh + Shin);
        // The thighs are a little deeper than wide, so the belly goes over into them without a step.
        Vector3 round = off - way * s;
        round.z /= Mathf.Lerp(1.14f, 1f, Mathf.InverseLerp(40f, 210f, s));
        float leg = round.magnitude - Table(Leg, s, 1);
        // The foot is round like a sock, and flat below.
        Vector3 ankle = Root(true, i) + way * (Thigh + Shin), foot = p - ankle;
        float t = Mathf.Clamp01((foot.z + 9f) / 76f);
        float sock = (foot - new Vector3(0f, Mathf.Lerp(-1f, -7f, t), Mathf.Lerp(-9f, 67f, t))).magnitude - Mathf.Lerp(31f, 26f, t);
        float shape = Melt(leg, sock, 16f);
        return -Melt(-shape, foot.y + Ankle, 8f);
    }

    private static float HeadShape(Vector3 p)
    {
        Vector3 off = p - HeadMiddle, a = new Vector3(off.x / Skull.x, off.y / Skull.y, off.z / Skull.z);
        float r = a.magnitude;
        if (r < 0.001f) return -Skull.x;
        return r * (r - 1f) / new Vector3(a.x / Skull.x, a.y / Skull.y, a.z / Skull.z).magnitude;
    }

    private static float HairShape(Vector3 p)
    {
        float d = 1e6f;
        if ((p - HeadMiddle).sqrMagnitude > 130f * 130f) return (p - HeadMiddle).magnitude - 80f;
        // One soft mass, with small curls that only just come out of it.
        Vector3 off = p - HeadMiddle - new Vector3(0f, 4f, -9f), a = new Vector3(off.x / 72f, off.y / 69f, off.z / 66f);
        float r = Mathf.Max(a.magnitude, 0.01f);
        d = r * (r - 1f) / new Vector3(a.x / 72f, a.y / 69f, a.z / 66f).magnitude;
        foreach (Curl curl in curls) d = Melt(d, (p - curl.at).magnitude - curl.size, 7f);
        return d;
    }

    private static float Shape(Vector3 p)
    {
        float legs = Mathf.Min(LegShape(p, 0), LegShape(p, 1));
        float d = Melt(Trunk(p), legs, 46f);
        d = Melt(d, Mathf.Min(ArmShape(p, 0), ArmShape(p, 1)), 32f);
        if (p.y < 800f) return d;
        return Melt(d, Melt(HeadShape(p), HairShape(p), 6f), 12f);
    }

    private static Vector3 Slope(Vector3 p, float e) => new Vector3(
        Shape(p + Vector3.right * e) - Shape(p - Vector3.right * e), Shape(p + Vector3.up * e) - Shape(p - Vector3.up * e), Shape(p + Vector3.forward * e) - Shape(p - Vector3.forward * e)) / (2f * e);

    // ---- The skin ----

    private static Mesh Skin()
    {
        MakeCurls();
        // A point in every small cube that the surface goes through, connected to its neighbors.
        float side = ShoulderWide + (UpperArm + Forearm + Hand) * Mathf.Abs(HixzFigure.ArmRest(0).x) + 16f;
        Vector3 low = new Vector3(-side, -14f, -92f), high = new Vector3(side, 1016f, 98f);
        int nx = Mathf.CeilToInt((high.x - low.x) / Cell), ny = Mathf.CeilToInt((high.y - low.y) / Cell), nz = Mathf.CeilToInt((high.z - low.z) / Cell);
        float[] value = new float[(nx + 1) * (ny + 1) * (nz + 1)];
        int At(int x, int y, int z) => x + (nx + 1) * (y + (ny + 1) * z);
        Vector3 Place(int x, int y, int z) => low + new Vector3(x, y, z) * Cell;
        System.Threading.Tasks.Parallel.For(0, nz + 1, z =>
        {
            for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) value[At(x, y, z)] = Shape(Place(x, y, z));
        });

        int[] cell = Enumerable.Repeat(-1, value.Length).ToArray();
        List<Vector3> points = new List<Vector3>();
        for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
        {
            Vector3 sum = Vector3.zero;
            int crossings = 0;
            for (int axis = 0; axis < 3; axis++) for (int e = 0; e < 4; e++)
            {
                int a = e & 1, b = e >> 1;
                Vector3Int from = axis == 0 ? new Vector3Int(0, a, b) : axis == 1 ? new Vector3Int(a, 0, b) : new Vector3Int(a, b, 0), to = from;
                to[axis] = 1;
                float v0 = value[At(x + from.x, y + from.y, z + from.z)], v1 = value[At(x + to.x, y + to.y, z + to.z)];
                if (v0 < 0f == v1 < 0f) continue;
                sum += Vector3.Lerp(from, to, v0 / (v0 - v1));
                crossings++;
            }
            if (crossings == 0) continue;
            cell[At(x, y, z)] = points.Count;
            points.Add(Place(x, y, z) + sum / crossings * Cell);
        }
        List<int> triangles = new List<int>();
        for (int z = 1; z < nz; z++) for (int y = 1; y < ny; y++) for (int x = 1; x < nx; x++) for (int axis = 0; axis < 3; axis++)
        {
            float v0 = value[At(x, y, z)], v1 = axis == 0 ? value[At(x + 1, y, z)] : axis == 1 ? value[At(x, y + 1, z)] : value[At(x, y, z + 1)];
            if (v0 < 0f == v1 < 0f) continue;
            int a, b, c, d;
            if (axis == 0) { a = cell[At(x, y - 1, z - 1)]; b = cell[At(x, y, z - 1)]; c = cell[At(x, y, z)]; d = cell[At(x, y - 1, z)]; }
            else if (axis == 1) { a = cell[At(x - 1, y, z - 1)]; b = cell[At(x - 1, y, z)]; c = cell[At(x, y, z)]; d = cell[At(x, y, z - 1)]; }
            else { a = cell[At(x - 1, y - 1, z)]; b = cell[At(x, y - 1, z)]; c = cell[At(x, y, z)]; d = cell[At(x - 1, y, z)]; }
            if (v0 < 0f) triangles.AddRange(new[] { a, b, c, a, c, d });
            else triangles.AddRange(new[] { a, c, b, a, d, c });
        }

        // Exactly onto the surface, and evenly spread over it.
        Vector3[] place = points.ToArray(), normals = new Vector3[place.Length];
        HashSet<int>[] near = place.Select(_ => new HashSet<int>()).ToArray();
        for (int t = 0; t < triangles.Count; t += 3) for (int k = 0; k < 3; k++)
        {
            near[triangles[t + k]].Add(triangles[t + (k + 1) % 3]);
            near[triangles[t + (k + 1) % 3]].Add(triangles[t + k]);
        }
        for (int round = 0; round < 4; round++)
        {
            Vector3[] next = new Vector3[place.Length];
            System.Threading.Tasks.Parallel.For(0, place.Length, i =>
            {
                Vector3 middle = Vector3.zero;
                foreach (int n in near[i]) middle += place[n];
                Vector3 p = round < 3 ? Vector3.Lerp(place[i], middle / near[i].Count, 0.5f) : place[i];
                for (int k = 0; k < 3; k++)
                {
                    Vector3 way = Slope(p, 0.5f);
                    p -= way * (Shape(p) / Mathf.Max(way.sqrMagnitude, 0.2f));
                }
                next[i] = p;
                normals[i] = Slope(p, 2f).normalized;
            });
            place = next;
        }

        // Unity goes round the other way when the inside is on the other side.
        float volume = 0f;
        for (int t = 0; t < triangles.Count; t += 3) volume += Vector3.Dot(place[triangles[t]], Vector3.Cross(place[triangles[t + 1]], place[triangles[t + 2]]));
        if (volume < 0f) for (int t = 0; t < triangles.Count; t += 3) (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);

        Mesh mesh = new Mesh { name = "HIXZ Skin", indexFormat = place.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(place.Select(p => p * Unit).ToArray());
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.boneWeights = place.Select(Weights).ToArray();
        mesh.RecalculateBounds();
        mesh.Optimize();
        return mesh;
    }

    // Which bones a point follows. Where the body goes over into a limb it follows both.
    private static BoneWeight Weights(Vector3 p)
    {
        float[] far = { Trunk(p), ArmShape(p, 0), ArmShape(p, 1), LegShape(p, 0), LegShape(p, 1), p.y < 800f ? 1e6f : HeadShape(p), p.y < 800f ? 1e6f : HairShape(p) };
        // Skin of the neck belongs to the body, and the head is on top of it.
        float nearest = far.Min();
        Dictionary<int, float> weights = new Dictionary<int, float>();
        void Add(int bone, float weight)
        {
            weights.TryGetValue(bone, out float had);
            weights[bone] = had + weight;
        }
        for (int part = 0; part < far.Length; part++)
        {
            float round = part >= 5 ? 5f : part >= 3 ? 24f : 19f, weight = Mathf.Exp(-(far[part] - nearest) / round);
            if (weight < 0.02f) continue;
            if (part == 0)
            {
                // Around the shoulder the body comes along when an arm is raised.
                for (int i = 0; i < 2; i++)
                {
                    float along = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(105f, 40f, (p - Root(false, i)).magnitude)) * 0.85f;
                    if (along <= 0f) continue;
                    Add(HixzFigure.Bone(false, i, 0), weight * along);
                    weight *= 1f - along;
                }
                float up = Mathf.InverseLerp(HipHigh, HipHigh + Spine * 2f, p.y), head = Mathf.InverseLerp(800f, 872f, p.y);
                Add(HixzFigure.Hips, weight * Mathf.Clamp01(1f - up * 2f));
                Add(HixzFigure.Back, weight * (1f - Mathf.Abs(up * 2f - 1f)));
                Add(HixzFigure.Chest, weight * Mathf.Clamp01(up * 2f - 1f) * Mathf.Clamp01(1f - head * 2f));
                Add(HixzFigure.Neck, weight * (1f - Mathf.Abs(head * 2f - 1f)));
                Add(HixzFigure.Head, weight * Mathf.Clamp01(head * 2f - 1f));
            }
            else if (part == 5) Add(HixzFigure.Head, weight);
            else if (part == 6) Add(HixzFigure.Hair, weight);
            else
            {
                bool leg = part >= 3;
                int i = leg ? part - 3 : part - 1;
                Vector3 off = p - Root(leg, i);
                float s = Vector3.Dot(off, Way(leg, i));
                if (leg && s > 340f) s += Mathf.Max(Mathf.Abs(off.z) - 30f, 0f);
                float[] places = leg ? HixzFigure.LegBones : HixzFigure.ArmBones;
                int k = 0;
                while (k < places.Length - 2 && places[k + 1] < s) k++;
                float t = Mathf.InverseLerp(places[k], places[k + 1], s);
                Add(HixzFigure.Bone(leg, i, k), weight * (1f - t));
                Add(HixzFigure.Bone(leg, i, k + 1), weight * t);
            }
        }
        KeyValuePair<int, float>[] best = weights.OrderByDescending(w => w.Value).Take(4).ToArray();
        float sum = best.Sum(w => w.Value);
        BoneWeight result = new BoneWeight();
        if (best.Length > 0) { result.boneIndex0 = best[0].Key; result.weight0 = best[0].Value / sum; }
        if (best.Length > 1) { result.boneIndex1 = best[1].Key; result.weight1 = best[1].Value / sum; }
        if (best.Length > 2) { result.boneIndex2 = best[2].Key; result.weight2 = best[2].Value / sum; }
        if (best.Length > 3) { result.boneIndex3 = best[3].Key; result.weight3 = best[3].Value / sum; }
        return result;
    }
}
