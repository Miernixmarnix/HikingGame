using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Draws the grass. The tufts come from a file made by Trailhead > Grow Grass; the blades are built
// from it when the scene opens. The wind and the fading in the distance happen in the shader, so
// this only picks which pieces are near enough to draw.
[ExecuteAlways]
public class Grass : MonoBehaviour
{
    private static readonly int ViewId = Shader.PropertyToID("_GrassView");

    public GrassField field;
    public Material material;

    [Tooltip("1 = everything that was grown. Lower leaves tufts out.")]
    [Range(0f, 1f)] public float amount = 1f;

    [Tooltip("1 = normal height.")]
    [Range(0.2f, 2.5f)] public float height = 1f;

    [Tooltip("Meters from the camera where the grass starts to thin out, and where it ends.")]
    public Vector2 viewDistance = new Vector2(20f, 48f);

    private const int BladesPerTuft = 4;

    private struct Piece
    {
        public Mesh mesh;
        public Bounds bounds;
    }

    private readonly List<Piece> pieces = new List<Piece>();
    private bool changed;

    private void OnEnable()
    {
        Build();
        RenderPipelineManager.beginContextRendering += Draw;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= Draw;
        Clear();
    }

    private void OnValidate() => changed = true;

    private void Update()
    {
        if (changed) Build();
    }

    private void Draw(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (material == null) return;
        Shader.SetGlobalVector(ViewId, new Vector4(viewDistance.x, viewDistance.y, height, 0f));
        foreach (Camera view in cameras)
        {
            if (view.cameraType == CameraType.Preview) continue;
            RenderParams how = new RenderParams(material) { camera = view, layer = gameObject.layer, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
            Vector3 eye = view.transform.position;
            foreach (Piece piece in pieces)
            {
                if (piece.bounds.SqrDistance(eye) > viewDistance.y * viewDistance.y) continue;
                how.worldBounds = piece.bounds;
                Graphics.RenderMesh(how, piece.mesh, 0, Matrix4x4.identity);
            }
        }
    }

    // ------------------------------------------------------------------
    // Blades
    // ------------------------------------------------------------------
    private void Build()
    {
        changed = false;
        Clear();
        if (field == null || field.cells == null) return;

        System.Random random = new System.Random(3);
        float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

        List<Vector3> feet = new List<Vector3>(), normals = new List<Vector3>();
        List<Color32> colors = new List<Color32>();
        List<Vector4> blades = new List<Vector4>();
        List<int> triangles = new List<int>();
        foreach (GrassField.Cell cell in field.cells)
        {
            feet.Clear(); normals.Clear(); colors.Clear(); blades.Clear(); triangles.Clear();
            for (int t = cell.first; t < cell.first + cell.count; t++)
            {
                bool skip = random.NextDouble() > amount;
                float size = field.colors[t].a / 255f;
                float turn = Range(0f, 6.28f);
                for (int b = 0; b < BladesPerTuft; b++)
                {
                    float angle = turn + b * (6.28f / BladesPerTuft) + Range(-0.5f, 0.5f);
                    Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    Vector3 across = new Vector3(outward.z, 0f, -outward.x);
                    float tall = Range(0.24f, 0.46f) * size, wide = Range(0.085f, 0.15f) * Mathf.Lerp(0.6f, 1f, size), lean = Range(0.06f, 0.24f) * size;
                    Vector3 foot = field.positions[t] + outward * Range(0.04f, 0.26f);
                    Color32 color = Shade(field.colors[t], Range(0.86f, 1.12f), (byte)random.Next(256));
                    if (skip) continue;

                    // Two sides with a fold in the middle, like a paper plane standing on its tail.
                    int first = feet.Count;
                    for (int i = 0; i < 4; i++) { feet.Add(foot); normals.Add(field.normals[t]); colors.Add(color); }
                    blades.Add(new Vector4(-across.x * wide, -0.05f, -across.z * wide, 0f));
                    blades.Add(new Vector4(across.x * wide, -0.05f, across.z * wide, 0f));
                    blades.Add(new Vector4(outward.x * wide * 0.8f, -0.05f, outward.z * wide * 0.8f, 0f));
                    blades.Add(new Vector4(outward.x * lean, tall, outward.z * lean, 1f));
                    triangles.Add(first); triangles.Add(first + 3); triangles.Add(first + 2);
                    triangles.Add(first + 2); triangles.Add(first + 3); triangles.Add(first + 1);
                }
            }
            if (feet.Count == 0) continue;

            Mesh mesh = new Mesh { name = "Grass (generated)", hideFlags = HideFlags.HideAndDontSave, indexFormat = feet.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(feet);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, blades);
            mesh.SetTriangles(triangles, 0, false);
            Bounds bounds = cell.bounds;
            bounds.Expand(2f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            pieces.Add(new Piece { mesh = mesh, bounds = bounds });
        }
    }

    private static Color32 Shade(Color32 color, float light, byte alpha)
    {
        return new Color32((byte)Mathf.Min(255f, color.r * light), (byte)Mathf.Min(255f, color.g * light), (byte)Mathf.Min(255f, color.b * light), alpha);
    }

    private void Clear()
    {
        foreach (Piece piece in pieces)
        {
            if (Application.isPlaying) Destroy(piece.mesh);
            else DestroyImmediate(piece.mesh);
        }
        pieces.Clear();
    }
}
