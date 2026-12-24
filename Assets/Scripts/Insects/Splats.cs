using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// What is left of an insect after the knife: a small cartoony blob with a few drops, that fades away.
// Everything is made once and used again, so a splat costs nothing while playing.
// Trailhead > Setup Insects puts it next to Insects.
public class Splats : MonoBehaviour
{
    [Tooltip("Seconds until a splat has faded away completely.")]
    [Range(1f, 15f)] public float seconds = 4.5f;
    [Tooltip("The oldest one disappears when there are more.")]
    [Range(1, 60)] public int most = 24;
    [Range(0.3f, 3f)] public float size = 1f;
    [Tooltip("Set by Trailhead > Setup Insects.")]
    public Material material;

    private const int Shapes = 4, MostDrops = 96;
    private const float FadeStart = 0.55f;  // part of its time that a splat stays fully visible
    private const float Above = 0.003f;     // meters above the surface

    private struct Splat
    {
        public Vector3 point, normal;
        public Quaternion turn;
        public Color color;
        public float size, age;             // below zero while it is still falling
        public int shape;
    }

    private struct Drop
    {
        public Vector3 point, velocity;
        public Color color;
        public float size, age, life;
    }

    private class Batch
    {
        public Mesh mesh;
        public int count;
        public Matrix4x4[] places;
        public Vector4[] tints;
        public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    }

    private static readonly int TintId = Shader.PropertyToID("_Tint");

    private readonly List<Splat> splats = new List<Splat>(64);
    private readonly List<Drop> drops = new List<Drop>(MostDrops);
    private readonly Batch[] batches = new Batch[Shapes + 1]; // the last one is for the drops

    public int Count => splats.Count;

    private void Awake()
    {
        for (int i = 0; i < batches.Length; i++)
        {
            batches[i] = new Batch { mesh = i < Shapes ? Blob(i) : Ball(), places = new Matrix4x4[MostDrops], tints = new Vector4[MostDrops] };
        }
    }

    private void OnDestroy()
    {
        foreach (Batch batch in batches) if (batch != null) Destroy(batch.mesh);
    }

    // 'fall' is how many seconds later it lands.
    public void Add(Vector3 point, Vector3 normal, Color color, float width, float fall = 0f)
    {
        while (splats.Count >= most) splats.RemoveAt(0);
        Quaternion turn = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        splats.Add(new Splat { point = point + normal * Above, normal = normal, turn = turn, color = color, size = width * size * Random.Range(0.9f, 1.15f), age = -fall, shape = Random.Range(0, Shapes) });
    }

    // Drops that fly off, mostly along 'away'.
    public void Burst(Vector3 point, Vector3 away, Color color, float width, int count)
    {
        for (int i = 0; i < count && drops.Count < MostDrops; i++)
        {
            Vector3 velocity = away * Random.Range(0.5f, 1.3f) + Random.onUnitSphere * Random.Range(0.4f, 1.1f);
            drops.Add(new Drop { point = point, velocity = velocity, color = color * Random.Range(0.85f, 1.15f), size = width * size * Random.Range(0.1f, 0.24f), life = Random.Range(0.3f, 0.55f) });
        }
    }

    private void LateUpdate()
    {
        if (splats.Count == 0 && drops.Count == 0) return;
        float dt = Time.deltaTime;
        foreach (Batch batch in batches) batch.count = 0;

        for (int i = splats.Count - 1; i >= 0; i--)
        {
            Splat splat = splats[i];
            splat.age += dt;
            splats[i] = splat;
            if (splat.age >= seconds) { splats.RemoveAt(i); continue; }
            if (splat.age < 0f) continue;

            // Lands as a high lump, spreads out too far and then settles.
            float t = splat.age, wide = t < 0.06f ? Mathf.Lerp(0.3f, 1.2f, t / 0.06f) : Mathf.Lerp(1.2f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.06f) / 0.14f));
            float high = Mathf.Lerp(3.2f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.16f));
            float gone = Mathf.SmoothStep(0f, 1f, (t / seconds - FadeStart) / (1f - FadeStart));
            Color color = splat.color;
            color.a = 1f - gone;
            Vector3 scale = new Vector3(wide, high * (1f - 0.6f * gone), wide) * splat.size;
            Draw(batches[splat.shape], Matrix4x4.TRS(splat.point + WoodShake.OffsetAt(splat.point), splat.turn, scale), color);
        }

        for (int i = drops.Count - 1; i >= 0; i--)
        {
            Drop drop = drops[i];
            drop.age += dt;
            drop.velocity += Physics.gravity * (0.8f * dt);
            drop.point += drop.velocity * dt;
            drops[i] = drop;
            if (drop.age >= drop.life) { drops.RemoveAt(i); continue; }
            float left = 1f - drop.age / drop.life;
            Draw(batches[Shapes], Matrix4x4.TRS(drop.point, Quaternion.identity, Vector3.one * (drop.size * Mathf.Min(1f, left * 2.5f))), drop.color);
        }

        RenderParams how = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer };
        foreach (Batch batch in batches)
        {
            if (batch.count == 0) continue;
            how.worldBounds = new Bounds(batch.places[0].GetColumn(3), Vector3.one * 80f);
            batch.block.SetVectorArray(TintId, batch.tints);
            how.matProps = batch.block;
            Graphics.RenderMeshInstanced(how, batch.mesh, 0, batch.places, batch.count);
        }
    }

    private static void Draw(Batch batch, Matrix4x4 place, Color color)
    {
        if (batch.count >= batch.places.Length) return;
        batch.places[batch.count] = place;
        batch.tints[batch.count++] = color.linear;
    }

    // ---- Shapes ----

    // A flat dome with arms of different lengths and a few loose drops around it. About 1 wide.
    private static Mesh Blob(int seed)
    {
        System.Random random = new System.Random(seed * 71 + 5);
        float Between(float a, float b) => a + (b - a) * (float)random.NextDouble();
        List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        List<Color> colors = new List<Color>();

        // Between the arms it is round; every arm has a blunt round end.
        const int around = 42;
        int arms = 6 + seed % 3;
        float[] at = new float[arms], length = new float[arms], width = new float[arms], edge = new float[around];
        for (int k = 0; k < arms; k++) (at[k], length[k], width[k]) = ((k + Between(-0.25f, 0.25f)) / arms, Between(0.08f, 0.27f), Between(0.045f, 0.07f));
        for (int i = 0; i < around; i++)
        {
            edge[i] = 0.24f;
            for (int k = 0; k < arms; k++)
            {
                float off = Mathf.Abs(Mathf.Repeat(i / (float)around - at[k] + 0.5f, 1f) - 0.5f) / width[k];
                if (off < 1f) edge[i] = Mathf.Max(edge[i], 0.24f + length[k] * Mathf.Sqrt(1f - off * off));
            }
        }
        Dome(points, normals, colors, Vector3.zero, edge, 0.11f);

        // Loose drops, past the ends of some arms.
        for (int k = 0; k < arms; k++)
        {
            if (k % 3 == 2) continue;
            float turn = (at[k] + Between(-0.02f, 0.02f)) * Mathf.PI * 2f, radius = Between(0.03f, 0.065f), away = 0.24f + length[k] + radius + Between(0.04f, 0.16f);
            float[] round = new float[10];
            for (int i = 0; i < round.Length; i++) round[i] = radius * Between(0.92f, 1.08f);
            Dome(points, normals, colors, new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * away, round, radius * 0.7f);
        }
        return ToMesh("Splat", points, colors, normals);
    }

    private static void Dome(List<Vector3> points, List<Vector3> normals, List<Color> colors, Vector3 center, float[] edge, float height)
    {
        const float shoulder = 0.74f;
        Color light = Color.white, dark = new Color(0.58f, 0.58f, 0.58f);
        for (int i = 0; i < edge.Length; i++)
        {
            void Corner(int k, float part)
            {
                k %= edge.Length;
                float turn = k * Mathf.PI * 2f / edge.Length;
                Vector3 outward = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                points.Add(center + outward * (edge[k] * part) + Vector3.up * (part <= 0f ? height : part < 1f ? height * 0.75f : 0f));
                normals.Add((Vector3.up + outward * (part * part * 1.6f)).normalized);
                colors.Add(part < 1f ? light : dark);
            }
            Corner(i, 0f); Corner(i, shoulder); Corner(i + 1, shoulder);
            Corner(i, shoulder); Corner(i, 1f); Corner(i + 1, 1f);
            Corner(i, shoulder); Corner(i + 1, 1f); Corner(i + 1, shoulder);
        }
    }

    private static Mesh Ball()
    {
        List<Vector3> points = new List<Vector3>();
        List<Color> colors = new List<Color>();
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 0.5f, b = Quaternion.Euler(0f, i * 90f + 90f, 0f) * Vector3.forward * 0.5f;
            points.AddRange(new[] { Vector3.up * 0.5f, a, b, Vector3.down * 0.5f, b, a });
            for (int k = 0; k < 6; k++) colors.Add(k < 3 ? Color.white : new Color(0.8f, 0.8f, 0.8f));
        }
        return ToMesh("Drop", points, colors);
    }

    private static Mesh ToMesh(string name, List<Vector3> points, List<Color> colors, List<Vector3> normals = null)
    {
        int[] corners = new int[points.Count];
        for (int i = 0; i < corners.Length; i++) corners[i] = i;
        Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.triangles = corners;
        if (normals != null) mesh.SetNormals(normals);
        else mesh.RecalculateNormals();
        return mesh;
    }
}
