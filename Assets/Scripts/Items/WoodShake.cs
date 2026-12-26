using System.Collections.Generic;
using UnityEngine;

// Makes a tree or log that was hit wobble like a spring. For trees the shader does the bending (see
// WindPlants.hlsl), on top of the wind; a log moves itself a little and ends exactly where it was.
// It makes its own object the first time something is hit.
public class WoodShake : MonoBehaviour
{
    private const int MaxTrees = 4;                 // the same number as in WindPlants.hlsl
    private const float Speed = 21f, Damping = 0.13f; // about three swings per second
    private const float Still = 0.0002f;

    private class Shake
    {
        public Transform target;
        public bool isTree;
        public float stretch;
        public Vector2 lean, speed;                 // meters sideways per meter of height, along x and z
        public Vector3 home;
        public Quaternion homeTurn;
    }

    private static readonly int ShakesId = Shader.PropertyToID("_TrailheadShakes"), CountId = Shader.PropertyToID("_TrailheadShakeCount");
    private static WoodShake instance;

    private readonly List<Shake> shakes = new List<Shake>();
    private readonly Vector4[] sent = new Vector4[MaxTrees];

    // 'push' points away from the hit; its length is how far it leans.
    public static void Hit(Choppable wood, Vector3 push)
    {
        if (instance == null) instance = new GameObject("Wood Shake").AddComponent<WoodShake>();
        instance.Add(wood, push);
    }

    private void Add(Choppable wood, Vector3 push)
    {
        Shake shake = shakes.Find(s => s.target == wood.transform);
        if (shake == null)
        {
            if (wood.isTree && shakes.FindAll(s => s.isTree).Count >= MaxTrees) shakes.Remove(shakes.Find(s => s.isTree));
            shake = new Shake { target = wood.transform, isTree = wood.isTree, stretch = wood.stretch, home = wood.transform.position, homeTurn = wood.transform.rotation };
            shakes.Add(shake);
        }
        shake.speed += new Vector2(push.x, push.z) * Speed;
    }

    // How far the wood of a shaking tree has moved at this place. Zero for everything else. 'tree' = only if it is this one.
    public static Vector3 OffsetAt(Vector3 place, Transform tree = null)
    {
        if (instance == null || instance.shakes.Count == 0) return Vector3.zero;
        foreach (Shake s in instance.shakes)
        {
            if (!s.isTree || s.target == null || tree != null && s.target != tree) continue;
            Vector3 d = place - s.home;
            if (d.x * d.x + d.z * d.z < 9f && d.y > -1f && d.y < 20f) return Bend(s.lean, d.y * s.stretch);
        }
        return Vector3.zero;
    }

    private static Vector3 Bend(Vector2 lean, float height)
    {
        float far = Mathf.Max(height, 0f) * (0.6f + 0.06f * Mathf.Max(height, 0f));
        return new Vector3(lean.x * far, 0f, lean.y * far);
    }

    private void Update()
    {
        int trees = 0;
        for (int i = shakes.Count - 1; i >= 0; i--)
        {
            Shake s = shakes[i];
            if (s.target == null) { shakes.RemoveAt(i); continue; }

            for (float left = Mathf.Min(Time.deltaTime, 0.1f); left > 0f; left -= 0.01f)
            {
                float step = Mathf.Min(left, 0.01f);
                s.speed -= (s.lean * (Speed * Speed) + s.speed * (2f * Damping * Speed)) * step;
                s.lean += s.speed * step;
            }
            if (s.lean.magnitude < Still && s.speed.magnitude < Still * Speed)
            {
                PutBack(s);
                shakes.RemoveAt(i);
                continue;
            }

            if (s.isTree) sent[trees++] = new Vector4(s.home.x, s.home.z, s.lean.x, s.lean.y);
            else
            {
                Vector3 lean = new Vector3(s.lean.x, 0f, s.lean.y);
                s.target.SetPositionAndRotation(s.home + lean, Quaternion.AngleAxis(lean.magnitude * 40f, Vector3.Cross(Vector3.up, lean)) * s.homeTurn);
            }
        }
        Shader.SetGlobalFloat(CountId, trees);
        if (trees > 0) Shader.SetGlobalVectorArray(ShakesId, sent);
    }

    private static void PutBack(Shake s)
    {
        if (!s.isTree && s.target != null) s.target.SetPositionAndRotation(s.home, s.homeTurn);
    }

    private void OnDisable()
    {
        foreach (Shake s in shakes) PutBack(s);
        shakes.Clear();
        Shader.SetGlobalFloat(CountId, 0f);
    }
}
