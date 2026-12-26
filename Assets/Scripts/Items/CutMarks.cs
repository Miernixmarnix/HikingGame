using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The marks of the knife. Each lies exactly on the bark, follows its tree or log, and fades away.
// It makes its own object the first time something is cut.
public class CutMarks : MonoBehaviour
{
    private const int Columns = 11, Rows = 5;
    private const float Above = 0.004f;     // meters above the bark
    private const float FadeStart = 0.4f;   // part of its time that a mark stays fully visible

    private class Mark
    {
        public Mesh mesh;
        public Choppable wood;
        public float time, seconds;
        public Vector3 place;               // in the space of the model
    }

    private static readonly int StrengthId = Shader.PropertyToID("_Strength"), SeedId = Shader.PropertyToID("_Seed");
    private static CutMarks instance;

    private readonly List<Mark> marks = new List<Mark>();
    private Material material;
    private MaterialPropertyBlock look;

    public static void Add(Choppable wood, Vector3 point, Vector3 normal, Vector3 along, Vector2 size, float seconds, int max, Material material)
    {
        if (instance == null) instance = new GameObject("Cut Marks").AddComponent<CutMarks>();
        instance.material = material;
        while (instance.marks.Count >= Mathf.Max(1, max)) instance.RemoveAt(0);

        Transform t = wood.transform;
        float scale = t.lossyScale.x;
        Vector3 up = t.InverseTransformDirection(normal), right = t.InverseTransformDirection(Vector3.ProjectOnPlane(along, normal).normalized);
        Vector3 across = Vector3.Cross(up, right), middle = t.InverseTransformPoint(point);

        // A small grid is pressed onto the bark, point by point.
        Vector3[] places = new Vector3[Columns * Rows], normals = new Vector3[places.Length];
        Vector2[] uv = new Vector2[places.Length];
        bool[] found = new bool[places.Length];
        for (int i = 0; i < places.Length; i++)
        {
            uv[i] = new Vector2(i % Columns / (Columns - 1f) * 2f - 1f, i / Columns / (Rows - 1f) * 2f - 1f);
            Vector3 flat = middle + (right * (uv[i].x * size.x) + across * (uv[i].y * size.y)) * (0.5f / scale);
            found[i] = wood.CastLocal(flat + up * (0.2f / scale), -up, out places[i], out normals[i]);
            places[i] += normals[i] * (Above / scale);
        }
        List<int> triangles = new List<int>();
        for (int y = 0; y + 1 < Rows; y++)
        {
            for (int x = 0; x + 1 < Columns; x++)
            {
                int a = y * Columns + x, b = a + 1, c = a + Columns, d = c + 1;
                if (!found[a] || !found[b] || !found[c] || !found[d]) continue;
                triangles.AddRange(new[] { a, b, c, b, d, c });
            }
        }
        if (triangles.Count == 0) return;
        Mesh mesh = new Mesh { name = "Cut Mark", hideFlags = HideFlags.DontSave, vertices = places, normals = normals, uv = uv, triangles = triangles.ToArray() };
        instance.marks.Add(new Mark { mesh = mesh, wood = wood, time = Time.time, seconds = Mathf.Max(0.1f, seconds), place = middle });
    }

    public static int Count => instance != null ? instance.marks.Count : 0;

    private void LateUpdate()
    {
        look ??= new MaterialPropertyBlock();
        for (int i = marks.Count - 1; i >= 0; i--)
        {
            Mark mark = marks[i];
            float age = (Time.time - mark.time) / mark.seconds;
            if (age >= 1f || mark.wood == null)
            {
                RemoveAt(i);
                continue;
            }
            Transform t = mark.wood.transform;
            Matrix4x4 place = Matrix4x4.Translate(WoodShake.OffsetAt(t.TransformPoint(mark.place), t)) * t.localToWorldMatrix;
            look.SetFloat(StrengthId, 1f - Mathf.SmoothStep(0f, 1f, (age - FadeStart) / (1f - FadeStart)));
            look.SetFloat(SeedId, mark.time % 10f);
            RenderParams how = new RenderParams(material) { matProps = look, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
            Graphics.RenderMesh(how, mark.mesh, 0, place);
        }
    }

    private void RemoveAt(int index)
    {
        Destroy(marks[index].mesh);
        marks.RemoveAt(index);
    }

    private void OnDestroy()
    {
        foreach (Mark mark in marks) Destroy(mark.mesh);
    }
}
