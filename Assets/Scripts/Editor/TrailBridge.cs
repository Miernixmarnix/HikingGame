using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The hanging rope bridge. TrailBuilder calls this wherever trail markers float high above the
// ground, so it is rebuilt together with the trail. Change the look with the numbers below.
public static class TrailBridge
{
    public const float DeckWidth = 1.7f;
    private const float PlankLength = 0.4f;        // along the walking direction
    private const float PlankGap = 0.09f;
    private const float PlankThickness = 0.08f;
    private const float Sag = 0.045f;              // how far the middle hangs down, per meter of bridge
    private const float RailHeight = 1.05f;
    private const float RailSag = 0.12f;           // the hand ropes hang a little lower between the posts
    private const float DeckLift = 0.1f;           // walking surface above the ground at both ends
    private const float WallHeight = 3.5f;         // invisible, so jumping over the ropes is impossible
    private const int Seed = 815;

    private static readonly Vector2 PlankLight = TrailBuilder.BoardWood;
    private static readonly Vector2 PlankWorn = TrailBuilder.Swatch(0, 3);
    private static readonly Vector2 PlankDark = TrailBuilder.Swatch(2, 0);
    private static readonly Vector2 Rope = TrailBuilder.Swatch(0, 3);

    // Builds the bridge between two points on the ground and returns the middle of its deck.
    public static List<Vector3> Build(Vector3 start, Vector3 end, int number, Transform parent, Material material)
    {
        start += Vector3.up * DeckLift;
        end += Vector3.up * DeckLift;
        Vector3 across = end - start;
        float length = new Vector2(across.x, across.z).magnitude;
        Vector3 forward = new Vector3(across.x, 0f, across.z) / length;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        float sag = length * Sag;

        // t runs from 0 (start) to 1 (end); sideways is in meters from the middle.
        Vector3 Deck(float t, float sideways) => Vector3.Lerp(start, end, t) + Vector3.down * (sag * 4f * t * (1f - t)) + side * sideways;
        Vector3 Rail(float t, float sideways) => Deck(t, sideways) + Vector3.up * (RailHeight - RailSag * 4f * t * (1f - t));

        System.Random random = new System.Random(Seed + number);
        float Jitter(float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

        TrailBuilder.FlatMesh mesh = new TrailBuilder.FlatMesh();
        int planks = Mathf.RoundToInt(length / (PlankLength + PlankGap));
        for (int i = 0; i < planks; i++)
        {
            float t = (i + 0.5f) / planks;
            Vector3 along = (Deck(Mathf.Min(1f, t + 0.01f), 0f) - Deck(Mathf.Max(0f, t - 0.01f), 0f)).normalized;
            Quaternion turn = Quaternion.LookRotation(along) * Quaternion.Euler(Jitter(2f), Jitter(3f), Jitter(1.5f));
            Vector3 size = new Vector3(DeckWidth + Jitter(0.12f), PlankThickness, PlankLength + Jitter(0.03f));
            double shade = random.NextDouble();
            AddBox(mesh, Deck(t, Jitter(0.04f)) + Vector3.down * PlankThickness * 0.5f, turn, size, shade < 0.55 ? PlankLight : shade < 0.85 ? PlankWorn : PlankDark);
        }

        float edge = DeckWidth * 0.5f - 0.08f;
        int ropePieces = Mathf.Max(8, Mathf.RoundToInt(length / 1.4f));
        foreach (float s in new[] { edge, -edge })
        {
            for (int i = 0; i < ropePieces; i++)
            {
                float a = (float)i / ropePieces, b = (i + 1f) / ropePieces;
                AddBeam(mesh, Deck(a, s) + Vector3.down * 0.11f, Deck(b, s) + Vector3.down * 0.11f, 0.07f, Rope);
                AddBeam(mesh, Rail(a, s), Rail(b, s), 0.06f, Rope);
                AddBeam(mesh, Deck(b, s) + Vector3.down * 0.1f, Rail(b, s), 0.035f, Rope);
                // The slanted ropes in between make it look tied together instead of like a fence.
                AddBeam(mesh, Deck(a, s) + Vector3.down * 0.1f, Rail(b, s), 0.025f, Rope);
            }
        }

        foreach (float t in new[] { 0f, 1f })
        {
            foreach (float s in new[] { edge + 0.1f, -edge - 0.1f })
            {
                Vector3 foot = Deck(t, s);
                Vector3 lean = forward * (t < 0.5f ? -0.12f : 0.12f) + side * Jitter(0.05f);
                AddBeam(mesh, foot + Vector3.down * 1.2f, foot + Vector3.up * (RailHeight + 0.3f) + lean, 0.24f, TrailBuilder.PostWood);
            }
            AddBeam(mesh, Deck(t, -edge - 0.25f) + Vector3.down * 0.16f, Deck(t, edge + 0.25f) + Vector3.down * 0.16f, 0.2f, TrailBuilder.PostWood);
        }

        GameObject bridge = TrailBuilder.NewMeshObject($"Bridge ({number})", parent, TrailBuilder.SaveMesh(mesh, $"TrailBridge{number}"), material);

        // You walk on one smooth strip instead of on separate planks, so no plank can trip you. It
        // runs on into the ground at both ends.
        TrailBuilder.FlatMesh floor = new TrailBuilder.FlatMesh();
        TrailBuilder.FlatMesh walls = new TrailBuilder.FlatMesh();
        Vector3 firstStep = Deck(0f, 0f) - forward * 0.8f + Vector3.down * 0.35f;
        Vector3 lastStep = Deck(1f, 0f) + forward * 0.8f + Vector3.down * 0.35f;
        List<Vector3> middle = new List<Vector3> { firstStep };
        for (int i = 0; i <= 40; i++) middle.Add(Deck(i / 40f, 0f));
        middle.Add(lastStep);

        Vector3 half = side * DeckWidth * 0.5f;
        for (int i = 0; i + 1 < middle.Count; i++)
        {
            Vector3 a = middle[i], b = middle[i + 1];
            floor.AddPolygon(new[] { a - half, b - half, b + half, a + half }, Vector3.up, PlankLight);
            if (i == 0 || i + 2 == middle.Count) continue; // free to step on and off beside the posts
            foreach (Vector3 s in new[] { half, -half })
            {
                Vector3[] wall = { a + s + Vector3.down, b + s + Vector3.down, b + s + Vector3.up * WallHeight, a + s + Vector3.up * WallHeight };
                walls.AddPolygon(wall, s, PlankLight);
                walls.AddPolygon(wall, -s, PlankLight);
            }
        }

        AddCollider(bridge.transform, "Floor", TrailBuilder.SaveMesh(floor, $"TrailBridge{number}Floor"));
        TrailBarrier.AddWalls(bridge.transform, "Side Walls (invisible)", TrailBuilder.SaveMesh(walls, $"TrailBridge{number}Walls"));

        return Enumerable.Range(1, planks - 1).Select(i => Deck((float)i / planks, 0f)).ToList();
    }

    private static void AddCollider(Transform parent, string name, Mesh mesh)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        // Default until there are wooden footstep sounds.
        go.AddComponent<SurfaceType>().surface = SurfaceType.Surface.Default;
    }

    private static void AddBeam(TrailBuilder.FlatMesh mesh, Vector3 from, Vector3 to, float thickness, Vector2 color)
    {
        Vector3 along = to - from;
        Vector3 up = Mathf.Abs(along.normalized.y) > 0.9f ? Vector3.forward : Vector3.up;
        AddBox(mesh, (from + to) * 0.5f, Quaternion.LookRotation(along, up), new Vector3(thickness, thickness, along.magnitude), color);
    }

    private static void AddBox(TrailBuilder.FlatMesh mesh, Vector3 center, Quaternion rotation, Vector3 size, Vector2 color)
    {
        foreach (Vector3 normal in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            Vector3 u = new Vector3(normal.y, normal.z, normal.x);
            Vector3 v = Vector3.Cross(normal, u);
            Vector3 Corner(float a, float b) => center + rotation * Vector3.Scale((normal + u * a + v * b) * 0.5f, size);
            mesh.AddPolygon(new[] { Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1) }, rotation * normal, color);
        }
    }
}
