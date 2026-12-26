using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The shadow of the player: a low-poly hiker that nobody can see, and that only casts a shadow. He walks, runs and jumps
// along with the player, and wears the backpack once it is found. PlayerMovement makes him when a scene starts, so he is
// in every scene. The capsule that the player bumps into things with stays as it is, but isn't drawn anymore.
[DefaultExecutionOrder(60)]
public class PlayerShadow : MonoBehaviour
{
    private const float Stride = 1.5f;        // meters for two steps of walking
    private const float RunStride = 2.7f;
    private const float Thigh = 0.42f, Shin = 0.4f, UpperArm = 0.28f, Forearm = 0.25f, Ankle = 0.08f, HipHigh = 0.9f;

    private PlayerMovement player;
    private Inventory inventory;
    private Rigidbody body;
    private Transform hips, chest, head, pack;
    private readonly Transform[] thighs = new Transform[2], shins = new Transform[2], arms = new Transform[2], forearms = new Transform[2];
    private readonly List<Mesh> made = new List<Mesh>();
    private Material material;
    private float phase, moving, running, air, turn, down;

    public static void AddTo(PlayerMovement player)
    {
        MeshRenderer capsule = player.GetComponent<MeshRenderer>();
        if (capsule == null) return;
        capsule.enabled = false;
        PlayerShadow shadow = new GameObject("Player Shadow").AddComponent<PlayerShadow>();
        shadow.transform.SetParent(player.transform, false);
        shadow.player = player;
        shadow.body = player.GetComponent<Rigidbody>();
        shadow.material = capsule.sharedMaterial;
        shadow.Build();
    }

    // ---- The figure, with its feet at the origin ----

    private void Build()
    {
        Collider capsule = player.GetComponent<Collider>();
        down = capsule != null ? capsule.bounds.extents.y : 1f;
        hips = Joint("Hips", transform, Vector3.up * HipHigh);
        Shape(hips, new Vector3(0f, -0.09f, 0f), new Vector3(0f, 0.12f, 0f), new Vector2(0.165f, 0.11f), new Vector2(0.15f, 0.1f));
        chest = Joint("Chest", hips, Vector3.up * 0.1f);
        Shape(chest, Vector3.zero, new Vector3(0f, 0.27f, 0f), new Vector2(0.145f, 0.1f), new Vector2(0.2f, 0.125f));
        Shape(chest, new Vector3(0f, 0.27f, 0f), new Vector3(0f, 0.4f, 0f), new Vector2(0.2f, 0.125f), new Vector2(0.09f, 0.07f));
        head = Joint("Head", chest, Vector3.up * 0.4f);
        Shape(head, new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.07f, 0.01f), new Vector2(0.085f, 0.075f), new Vector2(0.07f, 0.07f));
        Shape(head, new Vector3(0f, 0.03f, 0.015f), new Vector3(0f, 0.14f, 0.015f), new Vector2(0.085f, 0.09f), new Vector2(0.122f, 0.128f));
        Shape(head, new Vector3(0f, 0.14f, 0.015f), new Vector3(0f, 0.27f, 0.01f), new Vector2(0.124f, 0.13f), new Vector2(0.085f, 0.09f));
        // A cap with a visor.
        Shape(head, new Vector3(0f, 0.16f, 0.09f), new Vector3(0f, 0.185f, 0.09f), new Vector2(0.12f, 0.17f), new Vector2(0.11f, 0.15f));
        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1;
            thighs[i] = Joint("Thigh", hips, new Vector3(side * 0.088f, -0.02f, 0f));
            Shape(thighs[i], Vector3.up * 0.04f, Vector3.down * Thigh, new Vector2(0.085f, 0.09f), new Vector2(0.06f, 0.062f));
            shins[i] = Joint("Shin", thighs[i], Vector3.down * Thigh);
            Shape(shins[i], Vector3.up * 0.03f, Vector3.down * Shin, new Vector2(0.06f, 0.064f), new Vector2(0.043f, 0.047f));
            // The boot.
            Shape(shins[i], new Vector3(0f, -Shin + 0.06f, -0.01f), new Vector3(0f, -Shin - 0.055f, 0f), new Vector2(0.052f, 0.058f), new Vector2(0.056f, 0.1f));
            Shape(shins[i], new Vector3(0f, -Shin - 0.02f, 0.055f), new Vector3(0f, -Shin - Ankle + 0.022f, 0.06f), new Vector2(0.045f, 0.09f), new Vector2(0.053f, 0.12f));
            arms[i] = Joint("Upper Arm", chest, new Vector3(side * 0.215f, 0.3f, 0f));
            Shape(arms[i], Vector3.up * 0.045f, Vector3.down * UpperArm, new Vector2(0.056f, 0.058f), new Vector2(0.042f, 0.044f));
            forearms[i] = Joint("Forearm", arms[i], Vector3.down * UpperArm);
            Shape(forearms[i], Vector3.up * 0.02f, Vector3.down * Forearm, new Vector2(0.043f, 0.045f), new Vector2(0.028f, 0.03f));
            Shape(forearms[i], Vector3.down * Forearm, Vector3.down * (Forearm + 0.13f), new Vector2(0.03f, 0.042f), new Vector2(0.02f, 0.03f));
        }
        pack = Joint("Backpack", chest, new Vector3(0f, -0.1f, -0.23f));
        Shape(pack, Vector3.zero, Vector3.up * 0.46f, new Vector2(0.17f, 0.12f), new Vector2(0.165f, 0.12f));
        Shape(pack, Vector3.up * 0.46f, Vector3.up * 0.57f, new Vector2(0.175f, 0.13f), new Vector2(0.12f, 0.09f));
        pack.gameObject.SetActive(false);
    }

    private static Transform Joint(string name, Transform parent, Vector3 at)
    {
        Transform joint = new GameObject(name).transform;
        joint.SetParent(parent, false);
        joint.localPosition = at;
        return joint;
    }

    // A piece with eight sides from one point to another; 'thick' is half its width and half its depth.
    private void Shape(Transform joint, Vector3 from, Vector3 to, Vector2 thickFrom, Vector2 thickTo)
    {
        const int sides = 8;
        Vector3[] corners = new Vector3[sides * 2 + 2];
        for (int i = 0; i < sides; i++)
        {
            float around = (i + 0.5f) * Mathf.PI * 2f / sides;
            Vector2 way = new Vector2(Mathf.Cos(around), Mathf.Sin(around)) * 1.15f;
            corners[i] = from + new Vector3(way.x * thickFrom.x, 0f, way.y * thickFrom.y);
            corners[i + sides] = to + new Vector3(way.x * thickTo.x, 0f, way.y * thickTo.y);
        }
        corners[sides * 2] = from;
        corners[sides * 2 + 1] = to;
        bool upward = to.y > from.y;
        List<int> triangles = new List<int>();
        void Add(int a, int b, int c) => triangles.AddRange(upward ? new[] { a, b, c } : new[] { a, c, b });
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Add(i, i + sides, next);
            Add(next, i + sides, next + sides);
            Add(sides * 2, i, next);
            Add(sides * 2 + 1, next + sides, i + sides);
        }
        Mesh mesh = new Mesh { name = joint.name, vertices = corners, triangles = triangles.ToArray() };
        // No normals on purpose: a light pushes shadow casters inward along them, and arms and legs would get holes.
        mesh.normals = new Vector3[corners.Length];
        made.Add(mesh);
        GameObject part = new GameObject(joint.name + " Shadow", typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(joint, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer shown = part.GetComponent<MeshRenderer>();
        shown.sharedMaterial = material;
        shown.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        shown.receiveShadows = false;
        shown.lightProbeUsage = LightProbeUsage.Off;
        shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in made) Destroy(mesh);
    }

    // ---- Moving ----

    private void LateUpdate()
    {
        // Nobody walks around behind the start menu.
        if (hips.gameObject.activeSelf == StartMenu.IsOpen) hips.gameObject.SetActive(!StartMenu.IsOpen);

        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        if (inventory != null && pack.gameObject.activeSelf != inventory.HasBackpack) pack.gameObject.SetActive(inventory.HasBackpack);

        // How fast and which way he really goes; pushing against a wall is standing still.
        Vector3 speed = transform.parent.InverseTransformDirection(body.linearVelocity);
        float rises = speed.y;
        speed.y = 0f;
        float pace = speed.magnitude, dt = Time.deltaTime;
        moving = Mathf.MoveTowards(moving, Mathf.Clamp01(pace / 1.6f), dt * 5f);
        running = Mathf.MoveTowards(running, Mathf.InverseLerp(player.walkSpeed * 1.1f, player.sprintSpeed * 0.92f, pace), dt * 4f);
        air = Mathf.MoveTowards(air, player.IsGrounded ? 0f : 1f, dt * (player.IsGrounded ? 7f : 5f));

        // Walking backward is the same step the other way around. To the side the hips turn along.
        bool back = speed.z < -0.3f * pace;
        float side = pace > 0.3f ? Mathf.Atan2(speed.x, Mathf.Abs(speed.z) + 0.01f) * Mathf.Rad2Deg * (back ? -1f : 1f) : 0f;
        turn = Mathf.Lerp(turn, Mathf.Clamp(side, -65f, 65f), 1f - Mathf.Exp(-9f * dt));
        phase += pace * dt / Mathf.Lerp(Stride, RunStride, running) * Mathf.PI * 2f * (back ? -1f : 1f);
        phase = Mathf.Repeat(phase, Mathf.PI * 2f);

        float ground = moving * (1f - air), breathe = Mathf.Sin(Time.time * 1.7f);
        transform.localPosition = Vector3.down * down;
        float lowest = 0f;
        for (int i = 0; i < 2; i++)
        {
            float own = phase + i * Mathf.PI, swing = Mathf.Sin(own);
            // The knee bends while the leg comes forward.
            float hip = swing * Mathf.Lerp(27f, 44f, running), knee = Mathf.Lerp(7f, 14f, running) + Mathf.Max(0f, Mathf.Cos(own)) * Mathf.Lerp(48f, 88f, running);
            hip = Mathf.Lerp(hip + Mathf.Lerp(3f, 12f, running), 0f, 1f - ground) + air * (i == 0 ? 38f : 8f + 2f * rises);
            knee = Mathf.Lerp(3f, knee, ground) + air * (i == 0 ? 55f : 28f);
            thighs[i].localRotation = Quaternion.Euler(-hip, 0f, (i * 2 - 1) * 2.5f);
            shins[i].localRotation = Quaternion.Euler(knee, 0f, 0f);
            float reach = Thigh * Mathf.Cos(hip * Mathf.Deg2Rad) + Shin * Mathf.Cos((knee - hip) * Mathf.Deg2Rad);
            lowest = Mathf.Max(lowest, reach);

            float arm = Mathf.Lerp(-swing * Mathf.Lerp(22f, 42f, running), 0f, 1f - ground);
            arms[i].localRotation = Quaternion.Euler(-arm - air * 25f, 0f, (i * 2 - 1) * (7f + 1f * breathe * (1f - ground) + air * 42f));
            forearms[i].localRotation = Quaternion.Euler(-Mathf.Lerp(10f, Mathf.Lerp(20f, 82f, running), ground) - air * 25f, 0f, 0f);
        }
        // The foot that stands keeps touching the ground.
        hips.localPosition = Vector3.up * (HipHigh - (1f - air) * (Thigh + Shin - lowest));
        hips.localRotation = Quaternion.Euler(0f, turn * moving + 7f * ground * Mathf.Sin(phase), 0f);
        chest.localRotation = Quaternion.Euler(Mathf.Lerp(1f + 0.5f * breathe, Mathf.Lerp(4f, 15f, running), ground) + air * 8f, -turn * moving * 0.8f - 14f * ground * Mathf.Sin(phase), 0f);
        head.localRotation = Quaternion.Inverse(Quaternion.Euler(chest.localEulerAngles.x * 0.8f, 0f, 0f));
    }
}
