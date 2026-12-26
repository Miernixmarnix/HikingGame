using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Paint = ArubaLayout.Paint;
using Object = UnityEngine.Object;

// What stands where the trail begins: the one big tree that hangs over the path, and the wooden sign "HIXZ Trail".
// Both are prefabs in Assets/Prefabs/Nature. Another tree model: change ArubaBigTree.prefab, the lot keeps using it.
//   Trailhead > Aruba > Make Big Tree And Sign  - makes both prefabs again from this script.
// Where they stand is in ArubaLayout.asset.
internal static class ArubaEntrance
{
    internal const string TreePath = "Assets/Prefabs/Nature/ArubaBigTree.prefab", SignPath = "Assets/Prefabs/Nature/HixzTrailSign.prefab";
    private const string ModelPath = "Assets/Models/Aruba/Entrance.asset";

    internal static GameObject Prefab(string path)
    {
        if (!File.Exists(path)) Make();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    [MenuItem("Trailhead/Aruba/Make Big Tree And Sign")]
    private static void Make()
    {
        ArubaLayout look = ArubaBuilder.Look();
        Texture2D picture = LowPoly.SavePicture(look.CompleteColors());
        EditorUtility.SetDirty(look);
        PlantField file = ArubaBuilder.Load<PlantField>(ModelPath);

        // Meshes are written into the ones that are already there, so what uses them keeps them.
        Mesh Keep(Mesh mesh, string name)
        {
            Mesh old = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().FirstOrDefault(m => m.name == name);
            mesh.name = name;
            if (old == null) { AssetDatabase.AddObjectToAsset(mesh, file); return mesh; }
            // Not CopySerialized: then the old shape stays on the screen until Unity starts again.
            old.Clear();
            old.indexFormat = mesh.indexFormat;
            old.vertices = mesh.vertices;
            old.normals = mesh.normals;
            old.uv = mesh.uv;
            old.triangles = mesh.triangles;
            old.RecalculateBounds();
            Object.DestroyImmediate(mesh);
            return old;
        }

        MakeTree(look, picture, Keep);
        MakeSign(Keep);
        EditorUtility.SetDirty(file);
        AssetDatabase.SaveAssets();
    }

    private static void Save(GameObject made, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(made, path);
        Object.DestroyImmediate(made);
    }

    // ---- The tree ----

    // Its own +Z is where it leans, over the path. The trunk stands under the right side of a wide dome, combed by the
    // wind, that hangs lower on the far side. About eight meters high and nine wide.
    private static readonly Vector3 DomeMiddle = new Vector3(0f, 4.75f, 2.15f), DomeSize = new Vector3(3.8f, 3.3f, 4.5f);

    // The surface of the dome. 'way' is a direction, and 'deep' how far to the outside: 1 = on it.
    private static Vector3 OnDome(Vector3 way, float deep)
    {
        float bumps = 1f + 0.05f * Mathf.Sin(way.x * 5.1f + 1f) * Mathf.Sin(way.z * 4.3f) + 0.035f * Mathf.Sin(way.z * 9f + way.x * 7f);
        Vector3 at = Vector3.Scale(way, DomeSize) * (deep * bumps);
        if (at.y < 0f) at.y *= 0.45f;
        // Far over the path it hangs down, and the side of the trunk is a little higher.
        at.y -= 1.35f * Mathf.Pow(Mathf.Clamp01((at.z - 0.8f) / 3.7f), 2f) - 0.35f * Mathf.Clamp01(-at.z / 4f);
        return DomeMiddle + at;
    }

    private static void MakeTree(ArubaLayout look, Texture2D picture, System.Func<Mesh, string, Mesh> keep)
    {
        System.Random random = new System.Random(77);
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
        Vector3 Any() => new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));
        LowPoly wood = new LowPoly();

        // The trunk: a few strands grown together, turning slowly around each other, that spread out into the roots.
        const int sides = 18, rings = 20;
        const float tall = 3.5f;
        Vector3 Middle(float h) => new Vector3(0.3f * Mathf.Sin(h * 2f), h, -0.42f * Mathf.Sin(h * 1.75f) * Mathf.Clamp01(h) + 1.15f * Mathf.Pow(Mathf.Clamp01(h / tall), 2f));
        float Thick(float h, float angle)
        {
            float strands = 1f + 0.19f * Mathf.Sin(angle * 3f + h * 2.3f) + 0.08f * Mathf.Sin(angle * 5f + h * 3.1f);
            float foot = Mathf.Exp(-Mathf.Max(h, 0f) / 0.42f) * (0.24f + 0.38f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 2.5f + 0.6f)), 2f));
            return Mathf.Lerp(0.56f, 0.44f, h / tall) * strands + foot;
        }
        Vector3[] before = null;
        for (int i = 0; i <= rings; i++)
        {
            float h = i == 0 ? -0.35f : tall * Mathf.Pow((i - 1f) / (rings - 1f), 1.25f);
            Vector3[] ring = Enumerable.Range(0, sides).Select(s =>
            {
                float angle = s * Mathf.PI * 2f / sides;
                return Middle(Mathf.Max(h, 0f)) + Vector3.up * Mathf.Min(h, 0f) + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Thick(h, angle);
            }).ToArray();
            if (before != null)
            {
                for (int s = 0; s < sides; s++) wood.Quad(before[s], before[(s + 1) % sides], ring[(s + 1) % sides], ring[s], Middle(Mathf.Max(h, 0f)) + Vector3.down * 0.15f, Mathf.Sin((s + 0.5f) * Mathf.PI * 2f / sides * 3f + h * 2.3f) > 0.55f ? Paint.BarkGrey : Mathf.Sin((s + 0.5f) * Mathf.PI * 2f / sides * 3f + h * 2.3f) < -0.45f ? Paint.BarkDark : Paint.Bark);
            }
            before = ring;
        }
        // Strong roots, half in the ground.
        for (int i = 0; i < 6; i++)
        {
            float turn = i * 60f + R(-16f, 16f), reach = R(1.05f, 1.6f);
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward, aside = Quaternion.Euler(0f, 90f, 0f) * way * R(-0.25f, 0.25f);
            Vector3[] line = { way * 0.3f + Vector3.up * 0.6f, way * 0.72f + Vector3.up * 0.22f, way * (0.72f + reach * 0.4f) + aside * 0.5f + Vector3.up * 0.06f, way * (0.72f + reach) + aside + Vector3.down * 0.14f };
            wood.Tube(line, new[] { 0.22f, 0.21f, 0.13f, 0.04f }, 7, s => s % 3 == 0 ? Paint.BarkGrey : Paint.Bark);
        }
        Mesh trunk = wood.ToMesh("Trunk");

        // The leaves are small folded leaves in clusters. A cluster is lit like a ball, so the crown looks soft.
        List<Vector3> corners = new List<Vector3>(), normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> order = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 light, Paint paint)
        {
            for (int side = 0; side < 2; side++)
            {
                int first = corners.Count;
                corners.Add(a); corners.Add(side == 0 ? b : c); corners.Add(side == 0 ? c : b);
                for (int k = 0; k < 3; k++) { normals.Add(light); uvs.Add(LowPoly.Color(paint)); order.Add(first + k); }
            }
        }
        void Cluster(Vector3 middle, float size, Vector3 outside)
        {
            LowPoly core = new LowPoly();
            core.Blob(middle, new Vector3(size * 0.82f, size * 0.56f, size * 0.82f), 0, 0.2f, random, Paint.TreeLeaf, Paint.TreeDark, Paint.TreeDark, R(0f, 360f));
            Mesh ball = core.ToMesh("Core");
            Vector3[] at = ball.vertices;
            Vector2[] color = ball.uv;
            for (int i = 0; i < at.Length; i++)
            {
                corners.Add(at[i]);
                normals.Add(((at[i] - middle).normalized + outside * 0.5f).normalized);
                uvs.Add(color[i]);
                order.Add(corners.Count - 1);
            }
            Object.DestroyImmediate(ball);
            int leaves = Mathf.RoundToInt(40f * size / 0.6f);
            for (int i = 0; i < leaves; i++)
            {
                float up = Mathf.Lerp(1f, -0.95f, (i + 0.5f) / leaves), around = i * 137.5f * Mathf.Deg2Rad;
                Vector3 way = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around)) * Mathf.Sqrt(1f - up * up) + Vector3.up * up;
                Vector3 foot = middle + Vector3.Scale(way, new Vector3(0.55f, 0.4f, 0.55f)) * size * R(0.55f, 1.1f);
                Vector3 along = (way * 0.75f + Any() * 0.65f + Vector3.down * 0.22f).normalized;
                Vector3 across = Vector3.Cross(along, way + Any() * 0.4f).normalized, back = Vector3.Cross(across, along);
                float length = R(0.17f, 0.3f), wide = length * R(0.22f, 0.3f);
                Vector3 light = (way + outside * 0.55f + Vector3.up * 0.2f).normalized, tip = foot + along * length, half = foot + along * length * 0.45f - back * wide * 0.3f;
                float bright = way.y * 0.6f + outside.y * 0.35f + R(-0.45f, 0.45f);
                Paint paint = bright > 0.42f ? Paint.TreeLight : bright > -0.2f ? Paint.TreeLeaf : Paint.TreeDark;
                Face(foot, half + across * wide, tip, light, paint);
                Face(foot, tip, half - across * wide, light, paint);
            }
        }

        // Heavy branches, almost level, far over the path; shorter ones to the other sides. Every branch divides again.
        List<(Vector3 at, float thick)> ends = new List<(Vector3, float)>();
        List<Vector3> Branch(Vector3 from, Vector3 to, float thick, float rise, int parts)
        {
            Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z), side = Vector3.Cross(Vector3.up, flat).normalized * R(0.12f, 0.26f) * (random.Next(2) * 2 - 1) * Mathf.Min(1f, flat.magnitude / 2.5f);
            Vector3 bend = from + flat * 0.4f + Vector3.up * (to.y - from.y) * rise;
            List<Vector3> line = new List<Vector3>();
            List<float> radii = new List<float>();
            for (int i = 0; i <= parts; i++)
            {
                float t = i / (float)parts;
                line.Add(Vector3.Lerp(Vector3.Lerp(from, bend, t), Vector3.Lerp(bend, to, t), t) + (side * Mathf.Sin(t * 7.5f) + Any() * 0.05f) * Mathf.Min(1f, t * 3f));
                radii.Add(Mathf.Lerp(thick, thick * 0.32f, Mathf.Pow(t, 0.8f)));
                if (t > 0.35f) ends.Add((line[i], radii[i]));
            }
            wood.Tube(line, radii, thick > 0.12f ? 8 : 6, s => s % 4 == 0 ? Paint.BarkGrey : s % 2 == 0 ? Paint.BarkDark : Paint.Bark);
            return line;
        }
        foreach ((float turn, float reach, float up, float thick, float low) in new[] { (-16f, 0.8f, 0.3f, 0.33f, 0.45f), (20f, 0.84f, 0.12f, 0.29f, 0.8f), (-52f, 0.74f, 0.32f, 0.24f, 0.25f), (62f, 0.72f, 0.36f, 0.25f, 0.15f), (4f, 0.5f, 0.95f, 0.27f, 0f), (150f, 0.66f, 0.42f, 0.2f, 0.1f), (-125f, 0.68f, 0.42f, 0.2f, 0.3f) })
        {
            Vector3 way = (Quaternion.Euler(0f, turn, 0f) * Vector3.forward + Vector3.up * up).normalized;
            List<Vector3> main = Branch(Middle(tall - low), OnDome(way, reach), thick, 0.45f, 12);
            for (int k = 0; k < 5; k++)
            {
                Vector3 from = main[4 + k * 3 / 2], outward = (from - DomeMiddle + Vector3.down * 0.2f).normalized, to = (outward + Quaternion.Euler(0f, (k % 2 * 2 - 1) * R(35f, 75f), 0f) * way * 0.9f + Vector3.up * R(0.15f, 0.75f)).normalized;
                Branch(from, OnDome(to, R(0.74f, 0.88f)), thick * R(0.32f, 0.42f), 0.5f, 7);
            }
        }

        // The leaves: a thick shell of clusters over the dome, with some openings for the light, and a loose layer under it.
        const int shell = 235, under = 60;
        for (int i = 0; i < shell + under; i++)
        {
            bool inside = i >= shell;
            float up = inside ? Mathf.Lerp(0.85f, 0.05f, (i - shell + 0.5f) / under) : Mathf.Lerp(1f, -0.24f, (i + 0.5f) / shell), around = i * 137.5f * Mathf.Deg2Rad;
            if (!inside && random.Next(13) == 0) continue;
            Vector3 way = (new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around)) * Mathf.Sqrt(1f - up * up) + Vector3.up * up + Any() * 0.05f).normalized;
            Vector3 place = OnDome(way, inside ? R(0.68f, 0.82f) : R(0.92f, 1.02f));
            Cluster(place, inside ? R(0.42f, 0.55f) : R(0.52f, 0.74f), way);
            // A twig from the nearest branch.
            (Vector3 at, float thick) near = ends.OrderBy(e => (e.at - place).sqrMagnitude).First();
            Vector3 half = Vector3.Lerp(near.at, place, 0.5f) + Any() * 0.12f;
            wood.Tube(new[] { near.at, half, place }, new[] { Mathf.Min(0.045f, near.thick), 0.028f, 0.012f }, 4, s => Paint.BarkDark);
        }

        Mesh leaf = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        leaf.SetVertices(corners);
        leaf.SetNormals(normals);
        leaf.SetUVs(0, uvs);
        leaf.SetTriangles(order, 0);
        Mesh branches = wood.ToMesh("Wood"), whole = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        whole.CombineMeshes(new[] { new CombineInstance { mesh = branches }, new CombineInstance { mesh = leaf } }, true, false);
        whole.RecalculateBounds();
        foreach (Mesh part in new[] { leaf, branches }) Object.DestroyImmediate(part);

        const string materialPath = "Assets/Materials/M_ArubaBigTree.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            // The wind of the tall trees in the forest.
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_TrailheadTrees.mat"));
            material.SetTexture("_BaseMap", picture);
            material.SetTexture("_MainTex", picture);
            AssetDatabase.CreateAsset(material, materialPath);
        }

        GameObject tree = new GameObject("Big Tree", typeof(MeshFilter), typeof(MeshRenderer));
        tree.GetComponent<MeshFilter>().sharedMesh = keep(whole, "Big Tree");
        tree.GetComponent<MeshRenderer>().sharedMaterial = material;
        PhysicsMaterial smooth = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/PM_SlipperyProp.physicMaterial");
        Capsule(tree.transform, new Vector3(0f, -0.4f, 0f), Middle(1f) + Vector3.up * 0.4f, 0.72f);
        Capsule(tree.transform, Middle(0.8f), Middle(2.3f) + Vector3.up * 0.4f, 0.6f);
        Capsule(tree.transform, Middle(2f), Middle(tall) + Vector3.up * 0.4f, 0.55f);

        void Capsule(Transform parent, Vector3 low, Vector3 high, float radius)
        {
            CapsuleCollider capsule = new GameObject("Trunk").AddComponent<CapsuleCollider>();
            capsule.transform.SetParent(parent, false);
            capsule.transform.localPosition = (low + high) * 0.5f;
            capsule.transform.localRotation = Quaternion.FromToRotation(Vector3.up, high - low);
            capsule.radius = radius;
            capsule.height = (high - low).magnitude;
            capsule.sharedMaterial = smooth;
        }

        // The knife leaves marks in the trunk.
        Choppable cut = tree.AddComponent<Choppable>();
        cut.isTree = true;
        cut.woodModel = keep(trunk, "Big Tree Trunk");
        cut.leafColor = look.colors[(int)Paint.TreeLeaf];
        cut.crownHeight = 4.4f;
        cut.crownRadius = 2.4f;

        MakeFallingLeaves(tree.transform, look);
        Save(tree, TreePath);
    }

    // Now and then a leaf comes down.
    private static void MakeFallingLeaves(Transform tree, ArubaLayout look)
    {
        GameObject made = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/FallingLeaves.prefab"), tree);
        made.name = "Falling Leaves";
        made.transform.localPosition = new Vector3(0f, 4.4f, 2.4f);
        ParticleSystem leaves = made.GetComponent<ParticleSystem>();
        leaves.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = leaves.main;
        main.loop = main.playOnAwake = main.prewarm = true;
        main.duration = 20f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 9f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(look.colors[(int)Paint.TreeLight], look.colors[(int)Paint.PadYellow]);
        main.gravityModifier = 0f;
        main.maxParticles = 12;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.None;
        ParticleSystem.EmissionModule emission = leaves.emission;
        emission.enabled = true;
        emission.SetBursts(new ParticleSystem.Burst[0]);
        emission.rateOverTime = 0.35f;
        ParticleSystem.ShapeModule shape = leaves.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = Vector3.zero;
        shape.rotation = Vector3.zero;
        shape.scale = new Vector3(4.6f, 0.4f, 4f);
        ParticleSystem.VelocityOverLifetimeModule falls = leaves.velocityOverLifetime;
        falls.enabled = true;
        falls.space = ParticleSystemSimulationSpace.World;
        // With the trade wind, which blows to the south-west.
        falls.x = new ParticleSystem.MinMaxCurve(-0.35f, -0.1f);
        falls.y = new ParticleSystem.MinMaxCurve(-0.85f, -0.6f);
        falls.z = new ParticleSystem.MinMaxCurve(-0.2f, 0f);
    }

    // ---- The sign ----

    // "HIXZ Trail" in painted letters on one board. It is read by who looks along its own -Z.
    private static void MakeSign(System.Func<Mesh, string, Mesh> keep)
    {
        const float length = 1.62f, tall = 0.46f, depth = 0.035f, high = 1.42f;
        LowPoly sign = new LowPoly();
        System.Random random = new System.Random(12);
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();

        // The post, a little narrower on top, stands behind the board.
        Vector3[] foot = { new Vector3(-0.075f, -0.4f, -0.075f), new Vector3(0.075f, -0.4f, -0.075f), new Vector3(0.075f, -0.4f, 0.075f), new Vector3(-0.075f, -0.4f, 0.075f) };
        Vector3[] top = foot.Select(p => new Vector3(p.x * 0.8f, high + 0.36f + p.x * 0.5f, p.z * 0.8f)).ToArray();
        Vector3 inside = Vector3.up * 0.7f;
        for (int i = 0; i < 4; i++) sign.Quad(foot[i], foot[(i + 1) % 4], top[(i + 1) % 4], top[i], inside, Paint.SignDark);
        sign.Quad(top[0], top[1], top[2], top[3], inside, Paint.SignWood);

        // The board: two planks, sawn by hand.
        float x = length * 0.5f, y = tall * 0.5f, front = -0.075f - depth * 2f, back = -0.066f;
        void Plank(Vector2[] outline, Paint paint)
        {
            Vector3 At(Vector2 p, float z) => new Vector3(p.x, p.y + high, z);
            Vector3 middle = At(outline.Aggregate((a, b) => a + b) / outline.Length, (front + back) * 0.5f);
            for (int i = 1; i < outline.Length - 1; i++)
            {
                sign.Facing(At(outline[0], front), At(outline[i], front), At(outline[i + 1], front), middle, paint);
                sign.Facing(At(outline[0], back), At(outline[i], back), At(outline[i + 1], back), middle, paint);
            }
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                sign.Quad(At(a, front), At(b, front), At(b, back), At(a, back), middle, Paint.SignDark);
            }
        }
        Plank(new[] { new Vector2(-x, 0.006f), new Vector2(x * 0.985f, 0.004f), new Vector2(x, y * 0.6f), new Vector2(x * 0.97f, y * 0.96f), new Vector2(-x * 0.98f, y), new Vector2(-x * 0.995f, y * 0.4f) }, Paint.SignWood);
        Plank(new[] { new Vector2(-x * 0.985f, -y * 0.97f), new Vector2(x * 0.96f, -y), new Vector2(x * 0.99f, -y * 0.4f), new Vector2(x, -0.006f), new Vector2(-x * 0.99f, -0.004f) }, Paint.SignWood);
        // The dark gap between them, cracks from the ends, and nails.
        void Mark(Vector2 a, Vector2 b, Vector2 c, Paint paint, float above)
        {
            Vector3 At(Vector2 p) => new Vector3(p.x, p.y + high, front - above);
            sign.Facing(At(a), At(b), At(c), new Vector3(0f, high, 0f), paint);
        }
        sign.Box(new Vector3(0f, high, (front + back) * 0.5f + 0.004f), new Vector3(length * 0.96f, 0.02f, depth * 1.4f), Paint.SignDark);
        foreach ((float from, float to, float at) in new[] { (-x * 0.985f, -x * 0.82f, 0.13f), (x * 0.97f, x * 0.84f, -0.15f), (x * 0.985f, x * 0.9f, 0.09f) }) Mark(new Vector2(from, at + 0.006f), new Vector2(from, at - 0.006f), new Vector2(to, at + 0.004f), Paint.SignDark, 0.0015f);
        foreach (float nail in new[] { y * 0.72f, -y * 0.72f })
        {
            for (int k = 0; k < 6; k++) Mark(new Vector2(0f, nail), new Vector2(Mathf.Cos(k * Mathf.PI / 3f) * 0.013f, nail + Mathf.Sin(k * Mathf.PI / 3f) * 0.013f), new Vector2(Mathf.Cos((k + 1) * Mathf.PI / 3f) * 0.013f, nail + Mathf.Sin((k + 1) * Mathf.PI / 3f) * 0.013f), Paint.SignDark, 0.0045f);
        }

        // The letters, brushed on.
        const float size = 0.25f, brush = 0.19f, space = 0.27f;
        float wide = Letters.Sum(l => l.wide) + (Letters.Length - 1) * space, left = -wide * 0.5f;
        void Stroke(Vector2 a, Vector2 b, float thick)
        {
            Vector2 d = (b - a).normalized, side = new Vector2(-d.y, d.x) * thick * 0.5f;
            Mark(a - side, a + side, b + side, Paint.SignText, 0.003f);
            Mark(a - side, b + side, b - side, Paint.SignText, 0.003f);
            foreach (Vector2 end in new[] { a, b })
            {
                for (int k = 0; k < 8; k++) Mark(end, end + Around(k) * thick * 0.5f, end + Around(k + 1) * thick * 0.5f, Paint.SignText, 0.003f);
            }
        }
        Vector2 Around(int k) => new Vector2(Mathf.Cos(k * Mathf.PI / 4f + 0.39f), Mathf.Sin(k * Mathf.PI / 4f + 0.39f));
        foreach ((float w, Vector2[][] lines) in Letters)
        {
            float lift = R(-0.02f, 0.02f), lean = R(-0.02f, 0.02f);
            foreach (Vector2[] line in lines)
            {
                Vector2 At(Vector2 p) => new Vector2(left + p.x + p.y * lean, p.y - 0.5f + lift) * size;
                for (int i = 0; i < line.Length - (line.Length > 1 ? 1 : 0); i++) Stroke(At(line[i]), At(line[Mathf.Min(i + 1, line.Length - 1)]) + (line.Length == 1 ? Vector2.right * 0.002f : Vector2.zero), brush * size * R(0.93f, 1.07f));
            }
            left += w + space;
        }

        GameObject made = new GameObject("HIXZ Trail Sign", typeof(MeshFilter), typeof(MeshRenderer));
        made.GetComponent<MeshFilter>().sharedMesh = keep(sign.ToMesh("Sign"), "HIXZ Trail Sign");
        made.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_ArubaWorld.mat");
        PhysicsMaterial smooth = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/PM_SlipperyProp.physicMaterial");
        void Solid(Vector3 middle, Vector3 box)
        {
            BoxCollider part = made.AddComponent<BoxCollider>();
            part.center = middle;
            part.size = box;
            part.sharedMaterial = smooth;
        }
        Solid(new Vector3(0f, 0.7f, 0f), new Vector3(0.15f, 2.2f, 0.15f));
        Solid(new Vector3(0f, high, (front + back) * 0.5f), new Vector3(length, tall, depth * 2f + 0.01f));
        Save(made, SignPath);
    }

    private static Vector2 P(float x, float y) => new Vector2(x, y);

    // How wide a letter is, and its strokes. A capital is 1 high.
    private static readonly (float wide, Vector2[][] lines)[] Letters =
    {
        (0.62f, new[] { new[] { P(0f, 0f), P(0f, 1f) }, new[] { P(0.62f, 0f), P(0.62f, 1f) }, new[] { P(0f, 0.5f), P(0.62f, 0.5f) } }),            // H
        (0f, new[] { new[] { P(0f, 0f), P(0f, 1f) } }),                                                                                            // I
        (0.64f, new[] { new[] { P(0f, 0f), P(0.64f, 1f) }, new[] { P(0f, 1f), P(0.64f, 0f) } }),                                                   // X
        (0.6f, new[] { new[] { P(0f, 1f), P(0.6f, 1f), P(0f, 0f), P(0.6f, 0f) } }),                                                                // Z
        (0.15f, new Vector2[0][]),
        (0.66f, new[] { new[] { P(0f, 1f), P(0.66f, 1f) }, new[] { P(0.33f, 1f), P(0.33f, 0f) } }),                                                // T
        (0.34f, new[] { new[] { P(0f, 0f), P(0f, 0.68f) }, new[] { P(0f, 0.42f), P(0.13f, 0.62f), P(0.34f, 0.67f) } }),                            // r
        (0.48f, new[] { new[] { P(0.48f, 0.68f), P(0.48f, 0f) }, new[] { P(0.48f, 0.54f), P(0.3f, 0.69f), P(0.1f, 0.61f), P(0f, 0.34f), P(0.1f, 0.07f), P(0.3f, 0f), P(0.48f, 0.15f) } }), // a
        (0f, new[] { new[] { P(0f, 0f), P(0f, 0.68f) }, new[] { P(0f, 0.96f) } }),                                                                 // i
        (0f, new[] { new[] { P(0f, 0f), P(0f, 1f) } }),                                                                                            // l
    };
}
