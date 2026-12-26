using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The body of the player: the hiker of the HIXZ logo in low poly, slim and with a bush of curly hair. Looking down the
// player sees the chest, the legs and the shoes. The head is only in the shadow, which is always complete, and wears the
// backpack once it is found. PlayerMovement makes him when a scene starts, so he is in every scene.
//
// Nothing here is a recorded animation. The feet really stand on the ground and take steps when the body moves on, and
// the hips, the back, the arms, the hair and the backpack hang on springs. It doesn't change how the player moves.
// The body hangs below the camera: whatever he does, his neck stays just behind the eyes.
// How the walk feels can be tried out during Play on "Player Body" below the player; the values here are the real ones.
[DefaultExecutionOrder(60)]
public class PlayerBody : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("1 = normal, 0 = stiff, more = everything on him swings further.")]
    [Range(0f, 2f)] public float loose = 1f;
    [Tooltip("How far the arms swing.")]
    [Range(0f, 2f)] public float armSwing = 1f;
    [Tooltip("How far he leans into speed and turns.")]
    [Range(0f, 2f)] public float lean = 1f;
    [Tooltip("Seconds of standing still with empty hands until he stands like in the logo.")]
    public float poseAfter = 10f;

    [Header("What the player sees")]
    public Color shirt = new Color32(0x1E, 0x2B, 0x22, 255);
    public Color trousers = new Color(0.70f, 0.57f, 0.39f), shoes = new Color(0.13f, 0.1f, 0.085f), skin = new Color(0.72f, 0.49f, 0.35f);

    // His measures in meters, with those of the logo: 16 % head, 38 % body, 46 % legs.
    private const float HipHigh = 0.86f, Thigh = 0.4f, Shin = 0.39f, Ankle = 0.07f, HipWide = 0.078f;
    private const float Spine = 0.1f, ShoulderHigh = 0.375f, ShoulderWide = 0.163f, NeckHigh = 0.45f, UpperArm = 0.29f, Forearm = 0.25f, Hand = 0.1f;
    private const float FootTravel = 0.66f;     // how far the body moves over a foot that stands
    private const float Ball = 0.11f, Heel = 0.06f;
    private const float SeesFrom = 0.08f;
    private const float NeckBehindEyes = 0.17f, NeckLookingDown = 0.34f;

    // Something with weight on a spring.
    private struct Spring
    {
        public float place, speed;

        public void Move(float target, float quick, float damping, float dt)
        {
            // In small steps, so it feels the same at every frame rate.
            for (float left = dt; left > 0f; left -= 0.005f)
            {
                float step = Mathf.Min(left, 0.005f);
                speed += ((target - place) * quick - 2f * damping * speed) * quick * step;
                place += speed * step;
            }
        }
    }

    private struct Foot
    {
        public bool planted, timed;             // timed = a step on the spot, not one of walking
        public Vector3 place, normal, from;     // place in the world, from as seen from the body
        public float yaw, fromYaw, step, begunAt, pitch, fromPitch, ahead;
    }

    private PlayerMovement player;
    private CameraController view;
    private ItemHolder holder;
    private Inventory inventory;
    private Rigidbody body;
    private Transform hips, chest, head, hair, pack;
    private readonly Transform[] thighs = new Transform[2], shins = new Transform[2], feet = new Transform[2], arms = new Transform[2], forearms = new Transform[2], hands = new Transform[2];
    private readonly Foot[] steps = new Foot[2];
    private readonly Spring[] swing = new Spring[2], elbow = new Spring[2], spread = new Spring[2], wrist = new Spring[2];
    private Spring height, leanAhead, leanAside, twist, support, hairBounce, hairTilt, packBounce, packTilt;
    private readonly List<Mesh> made = new List<Mesh>();
    private readonly List<Material> paints = new List<Material>();
    private readonly List<Renderer> seen = new List<Renderer>();
    private readonly List<Renderer>[] seenArms = { new List<Renderer>(), new List<Renderer>() };
    private Material material;
    private Vector3 pace, paceBefore, push;
    private Vector3 lastPlace;
    private float phase, turn, offGround, air, down, stillFor, pose, holding, lastYaw, fall, bouncedAt, hipSpeedBefore;
    private bool wasOnGround = true, started;

    public static void AddTo(PlayerMovement player)
    {
        MeshRenderer capsule = player.GetComponent<MeshRenderer>();
        if (capsule == null) return;
        capsule.enabled = false;
        PlayerBody made = new GameObject("Player Body").AddComponent<PlayerBody>();
        made.transform.SetParent(player.transform, false);
        made.player = player;
        made.view = player.GetComponentInChildren<CameraController>();
        made.body = player.GetComponent<Rigidbody>();
        made.material = capsule.sharedMaterial;
        // His arms are closer to the eyes than anything else, and shouldn't look cut off.
        if (made.view != null && made.view.TryGetComponent(out Camera camera)) camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, SeesFrom);
        made.Build();
    }

    // ------------------------------------------------------------------
    // The figure
    // ------------------------------------------------------------------
    private void Build()
    {
        Collider capsule = player.GetComponent<Collider>();
        down = capsule != null ? capsule.bounds.extents.y : 1f;
        Material green = Paint(shirt), sand = Paint(trousers), dark = Paint(shoes), bare = Paint(skin);

        hips = Joint("Hips", transform, Vector3.up * HipHigh);
        Shape(hips, sand, null, Ring(-0.1f, 0.12f, 0.08f), Ring(-0.02f, 0.146f, 0.096f), Ring(0.07f, 0.14f, 0.092f), Ring(0.12f, 0.13f, 0.086f));
        Shape(hips, green, null, Ring(0.005f, 0.16f, 0.11f), Ring(0.07f, 0.154f, 0.105f), Ring(0.15f, 0.14f, 0.095f));
        chest = Joint("Chest", hips, Vector3.up * Spine);
        Shape(chest, green, null, Ring(-0.03f, 0.143f, 0.098f), Ring(0.1f, 0.144f, 0.099f), Ring(0.25f, 0.154f, 0.105f), Ring(0.35f, 0.176f, 0.098f), Ring(0.405f, 0.155f, 0.08f), Ring(0.45f, 0.062f, 0.057f));
        Shape(chest, null, null, Ring(0.42f, 0.05f, 0.05f), Ring(0.56f, 0.049f, 0.052f));
        head = Joint("Head", chest, Vector3.up * 0.515f);
        Shape(head, null, null, Ring(0f, 0.045f, 0.05f, 0.015f), Ring(0.04f, 0.07f, 0.08f, 0.015f), Ring(0.12f, 0.086f, 0.098f, 0.01f), Ring(0.19f, 0.084f, 0.096f, 0.005f), Ring(0.24f, 0.05f, 0.06f));
        hair = Joint("Hair", head, Vector3.up * 0.13f);
        Curls();

        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1;
            thighs[i] = Joint("Thigh", hips, new Vector3(side * HipWide, 0f, 0f));
            Shape(thighs[i], sand, null, Ring(0.03f, 0.045f, 0.055f), Ring(-0.05f, 0.074f, 0.086f), Ring(-0.24f, 0.066f, 0.073f), Ring(-Thigh - 0.03f, 0.056f, 0.06f));
            shins[i] = Joint("Shin", thighs[i], Vector3.down * Thigh);
            Shape(shins[i], sand, null, Ring(0.045f, 0.052f, 0.056f), Ring(-0.02f, 0.058f, 0.063f), Ring(-0.14f, 0.056f, 0.064f), Ring(-0.29f, 0.051f, 0.055f), Ring(-0.375f, 0.055f, 0.06f));
            feet[i] = Joint("Foot", shins[i], Vector3.down * Shin);
            Shape(feet[i], dark, null, Ring(-Ankle, 0.041f, 0.118f, 0.045f), Ring(-Ankle + 0.022f, 0.047f, 0.127f, 0.045f), Ring(-0.02f, 0.044f, 0.092f, 0.02f), Ring(0.015f, 0.042f, 0.058f, 0.003f), Ring(0.05f, 0.039f, 0.043f));

            arms[i] = Joint("Upper Arm", chest, new Vector3(side * ShoulderWide, ShoulderHigh, 0f));
            Shape(arms[i], green, seenArms[i], Ring(0.03f, 0.024f, 0.03f), Ring(0.005f, 0.046f, 0.05f), Ring(-0.09f, 0.047f, 0.049f), Ring(-0.165f, 0.05f, 0.051f));
            Shape(arms[i], bare, seenArms[i], Ring(-0.12f, 0.036f, 0.038f), Ring(-0.2f, 0.037f, 0.038f), Ring(-UpperArm - 0.02f, 0.031f, 0.033f));
            forearms[i] = Joint("Forearm", arms[i], Vector3.down * UpperArm);
            Shape(forearms[i], bare, seenArms[i], Ring(0.03f, 0.029f, 0.031f), Ring(-0.07f, 0.034f, 0.036f), Ring(-0.17f, 0.028f, 0.03f), Ring(-Forearm - 0.01f, 0.021f, 0.025f));
            hands[i] = Joint("Hand", forearms[i], Vector3.down * Forearm);
            Shape(hands[i], bare, seenArms[i], Ring(0.015f, 0.02f, 0.025f), Ring(-0.035f, 0.021f, 0.04f), Ring(-0.085f, 0.019f, 0.038f), Ring(-0.13f, 0.015f, 0.03f));
        }

        pack = Joint("Backpack", chest, new Vector3(0f, -0.06f, -0.21f));
        Shape(pack, null, null, Ring(0f, 0.15f, 0.1f), Ring(0.44f, 0.15f, 0.11f), Ring(0.5f, 0.155f, 0.12f), Ring(0.57f, 0.11f, 0.08f));
        pack.gameObject.SetActive(false);
    }

    // The bumpy outline of the hair in the logo: curls of different sizes around the skull, and none in the face.
    private void Curls()
    {
        System.Random luck = new System.Random(16);
        float R(float from, float to) => Mathf.Lerp(from, to, (float)luck.NextDouble());
        for (int row = 0; row < 3; row++)
        {
            int count = row == 0 ? 9 : row == 1 ? 8 : 4;
            for (int i = 0; i < count; i++)
            {
                float around = (i + R(-0.2f, 0.2f) + row * 0.5f) * 360f / count;
                if (row == 0 && Mathf.Abs(Mathf.DeltaAngle(around, 0f)) < 55f) continue;
                float away = row == 0 ? 0.078f : row == 1 ? 0.07f : 0.03f, up = row == 0 ? 0.01f : row == 1 ? 0.075f : 0.105f, size = R(0.041f, 0.064f);
                Vector3 at = Quaternion.Euler(0f, around, 0f) * Vector3.forward * away + Vector3.up * (up + R(-0.016f, 0.02f));
                Shape(hair, null, null, Curl(at, -0.85f, size * 0.5f), Curl(at, -0.2f, size), Curl(at, 0.45f, size * 0.88f), Curl(at, 0.95f, size * 0.35f));
            }
        }
        (float, float, float, float, float) Curl(Vector3 at, float height, float wide) => (at.y + height * 0.05f, at.x, at.z, wide, wide);
    }

    private static Transform Joint(string name, Transform parent, Vector3 at)
    {
        Transform joint = new GameObject(name).transform;
        joint.SetParent(parent, false);
        joint.localPosition = at;
        return joint;
    }

    private Material Paint(Color color)
    {
        Material paint = new Material(material) { color = color, mainTexture = null };
        paint.SetFloat("_Smoothness", 0.08f);
        paint.SetFloat("_Metallic", 0f);
        paint.SetFloat("_Cull", (float)CullMode.Off); // close to the eyes the camera cuts into the chest, and it mustn't look hollow
        paints.Add(paint);
        return paint;
    }

    // A height, and half the width and half the depth there.
    private static (float y, float x, float z, float wide, float deep) Ring(float y, float wide, float deep, float z = 0f) => (y, 0f, z, wide, deep);

    // A closed shape with flat faces through all rings. Without a paint it is only in the shadow.
    private void Shape(Transform joint, Material paint, List<Renderer> list, params (float y, float x, float z, float wide, float deep)[] rings)
    {
        const int sides = 8;
        if (rings[0].y > rings[rings.Length - 1].y) System.Array.Reverse(rings);

        Mesh Make(float thinner, bool flat)
        {
            Vector3 Corner(int ring, int side)
            {
                var r = rings[ring];
                float around = (side + 0.5f) * Mathf.PI * 2f / sides;
                return new Vector3(r.x + Mathf.Cos(around) * (r.wide - thinner) * 1.05f, r.y, r.z + Mathf.Sin(around) * (r.deep - thinner) * 1.05f);
            }
            List<Vector3> corners = new List<Vector3>();
            void Add(Vector3 a, Vector3 b, Vector3 c) { corners.Add(a); corners.Add(b); corners.Add(c); }
            int last = rings.Length - 1;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Add(new Vector3(rings[0].x, rings[0].y, rings[0].z), Corner(0, i), Corner(0, next));
                Add(new Vector3(rings[last].x, rings[last].y, rings[last].z), Corner(last, next), Corner(last, i));
                for (int r = 0; r < last; r++)
                {
                    Add(Corner(r, i), Corner(r + 1, i), Corner(r, next));
                    Add(Corner(r, next), Corner(r + 1, i), Corner(r + 1, next));
                }
            }
            int[] triangles = new int[corners.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            Mesh mesh = new Mesh { name = joint.name };
            mesh.SetVertices(corners);
            mesh.SetTriangles(triangles, 0);
            // The shadow has no directions on purpose: a light pushes shadow casters inward along them, and arms and
            // legs would get holes.
            if (flat) mesh.RecalculateNormals();
            else mesh.normals = new Vector3[corners.Count];
            made.Add(mesh);
            return mesh;
        }

        Renderer Show(string name, Mesh mesh, Material with)
        {
            GameObject part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(joint, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = with;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        // A little thinner than what is seen, so he doesn't cast stripes of shadow on himself.
        Renderer shadow = Show(joint.name + " Shadow", Make(paint != null ? 0.006f : 0f, false), material);
        shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        shadow.receiveShadows = false;
        if (paint == null) return;
        Renderer shown = Show(joint.name + " Seen", Make(0f, true), paint);
        shown.shadowCastingMode = ShadowCastingMode.Off;
        (list ?? seen).Add(shown);
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in made) Destroy(mesh);
        foreach (Material paint in paints) Destroy(paint);
    }

    // ------------------------------------------------------------------
    // Moving
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        // Nobody walks around behind the start menu, or stands there while a story lets the player lie on the ground.
        bool there = !StartMenu.IsOpen && (view == null || view.EffectOffset.sqrMagnitude < 0.06f);
        if (hips.gameObject.activeSelf != there)
        {
            hips.gameObject.SetActive(there);
            started = false;
        }
        if (!there) return;
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        if (holder == null) holder = FindAnyObjectByType<ItemHolder>();
        if (inventory != null && pack.gameObject.activeSelf != inventory.HasBackpack) pack.gameObject.SetActive(inventory.HasBackpack);

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        transform.localPosition = Vector3.down * down;
        if (!started) Begin();

        // Another place all at once: after loading, or falling out of the world.
        if ((steps[0].place - transform.position).sqrMagnitude > 9f && player.IsGrounded) Begin();

        Feel(dt);
        MoveFeet(dt);
        PoseBody(dt);
        PoseArms(dt);
    }

    private void Begin()
    {
        started = true;
        pace = paceBefore = push = Vector3.zero;
        height = leanAhead = leanAside = twist = support = default;
        phase = turn = air = stillFor = pose = 0f;
        lastPlace = transform.position;
        lastYaw = transform.eulerAngles.y;
        wasOnGround = true;
        for (int i = 0; i < 2; i++)
        {
            steps[i] = new Foot { planted = true, yaw = lastYaw + Outward(i), normal = Vector3.up };
            steps[i].place = OnGround(transform.TransformPoint(RestPlace(i)), out steps[i].normal);
        }
    }

    private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    private static float Follow(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);
    private static float Outward(int i) => i == 0 ? -7f : 7f;

    private float Speed => pace.magnitude;
    private float Running => Mathf.InverseLerp(player.walkSpeed * 1.05f, player.sprintSpeed * 0.95f, Speed);
    private float LookingDown => view != null ? Smooth(25f, 72f, view.Pitch) : 0f;
    private bool OnFeet => offGround < 0.13f && (offGround == 0f || body.linearVelocity.y < 2.5f);
    private bool Walking => Speed > 0.35f;

    // How fast and which way he really goes; pushing against a wall is standing still.
    private void Feel(float dt)
    {
        Vector3 speed = body.linearVelocity;
        float rises = speed.y;
        speed.y = 0f;
        pace = Vector3.Lerp(pace, speed, Follow(16f, dt));
        push = Vector3.Lerp(push, Vector3.ClampMagnitude((pace - paceBefore) / dt, 40f), Follow(14f, dt));
        paceBefore = pace;

        // Running over a bump is not a jump yet.
        offGround = player.IsGrounded ? 0f : offGround + dt;
        bool onGround = OnFeet;
        if (!onGround) fall = Mathf.Min(rises, 0f);
        else if (!wasOnGround && air > 0.3f) height.speed += Mathf.Max(fall * 0.34f, -2.4f) * loose; // the knees catch his weight
        wasOnGround = onGround;
        air = Mathf.MoveTowards(air, onGround ? 0f : 1f, dt * (onGround ? 9f : 6f));

        // To the side the hips turn along; walking backward they stay.
        Vector3 own = transform.InverseTransformDirection(pace);
        float side = 0f;
        if (Walking)
        {
            bool back = own.z < -0.3f * Speed;
            side = Mathf.Atan2(own.x, Mathf.Abs(own.z) + 0.01f) * Mathf.Rad2Deg * (back ? -1f : 1f);
        }
        turn = Mathf.Lerp(turn, Mathf.Clamp(side, -55f, 55f), Follow(9f, dt));

        bool empty = holder == null || holder.Held == null;
        holding = Mathf.MoveTowards(holding, empty ? 0f : 1f, dt * 5f);
        bool still = Speed < 0.12f && onGround && empty && !InventoryUI.IsOpen && player.ControlFactor >= 1f && Mathf.Abs(Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y)) < 90f * dt;
        stillFor = still ? stillFor + dt : 0f;
        pose = Mathf.MoveTowards(pose, stillFor > poseAfter ? 1f : 0f, dt * (stillFor > poseAfter ? 1.3f : 6f));
    }

    // ---- Feet ----

    // Below his hips, as seen from the body.
    private Vector3 RestPlace(int i)
    {
        float side = i * 2 - 1, wide = Mathf.Lerp(0.1f, 0.055f, Mathf.InverseLerp(0.3f, 4f, Speed)) + 0.03f * pose;
        Vector3 place = Quaternion.Euler(0f, turn, 0f) * new Vector3(side * wide, 0f, 0f);
        place.z += -0.15f - 0.05f * LookingDown;
        return place;
    }

    private Vector3 OnGround(Vector3 place, out Vector3 normal)
    {
        normal = Vector3.up;
        Vector3 from = place;
        from.y = transform.position.y + 0.75f;
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(player.transform))
        {
            place.y = transform.position.y;
            return place;
        }
        if (hit.normal.y > 0.6f) normal = hit.normal;
        return hit.point;
    }

    private void MoveFeet(float dt)
    {
        float speed = Speed, stride = Mathf.Clamp(0.9f + 0.29f * speed, 1f, 3.6f), stands = Mathf.Min(FootTravel / stride, 0.6f);
        bool walking = Walking && OnFeet;
        if (walking) phase = Mathf.Repeat(phase + speed * dt / stride, 1f);
        Vector3 way = speed > 0.01f ? transform.InverseTransformDirection(pace) / speed : Vector3.forward;
        float yaw = transform.eulerAngles.y;

        for (int i = 0; i < 2; i++)
        {
            ref Foot foot = ref steps[i];
            float own = Mathf.Repeat(phase + i * 0.5f, 1f);
            Vector3 rest = RestPlace(i), here = transform.InverseTransformPoint(foot.place);

            if (!OnFeet)
            {
                here += transform.InverseTransformVector(transform.position - lastPlace); // they fly along with him
                // In the air: one knee up and the other leg behind, and both stretch for the landing.
                float rises = body.linearVelocity.y, tuck = Smooth(-7f, 1f, rises);
                Vector3 loosely = rest + new Vector3(0f, (i == 0 ? 0.17f : 0.09f) * tuck + 0.04f, (i == 0 ? 0.2f : -0.34f) * tuck + 0.05f);
                here = Vector3.Lerp(here, loosely, Follow(13f, dt));
                foot.place = transform.TransformPoint(here);
                foot.pitch = Mathf.Lerp(foot.pitch, i == 0 ? 8f : 34f, Follow(10f, dt));
                foot.yaw = Mathf.LerpAngle(foot.yaw, yaw, Follow(10f, dt));
                foot.normal = Vector3.up;
                foot.planted = false;
                foot.timed = true;
                foot.from = here;
                foot.fromPitch = foot.pitch;
                foot.fromYaw = foot.yaw;
                foot.step = 0.55f; // most of the step is done when he comes down
                foot.ahead = here.z;
                continue;
            }

            if (foot.planted)
            {
                Vector3 off = here - rest;
                off.y = 0f;
                bool lift;
                if (walking) lift = own >= stands && own < 0.93f || off.magnitude > FootTravel * 0.62f && Vector3.Dot(off, way) < 0f;
                else lift = steps[1 - i].planted && (off.magnitude > 0.11f || Mathf.Abs(Mathf.DeltaAngle(foot.yaw, yaw + Outward(i))) > 28f);
                if (lift)
                {
                    foot.planted = false;
                    foot.timed = !walking;
                    foot.from = here;
                    foot.fromYaw = foot.yaw;
                    foot.fromPitch = foot.pitch;
                    foot.step = 0f;
                    foot.begunAt = own >= stands ? (own - stands) / (1f - stands) : 0f;
                }
            }

            if (!foot.planted)
            {
                if (foot.timed == walking)
                {
                    // He starts or stops walking in the middle of a step.
                    foot.timed = !walking;
                    foot.from = here;
                    foot.fromPitch = foot.pitch;
                    foot.fromYaw = foot.yaw;
                    foot.step = 0f;
                    foot.begunAt = own >= stands ? Mathf.Min((own - stands) / (1f - stands), 0.8f) : 0f;
                }
                float before = foot.step;
                if (foot.timed) foot.step += dt / 0.24f;
                else foot.step = own < stands ? 1f : Mathf.Max(before, ((own - stands) / (1f - stands) - foot.begunAt) / Mathf.Max(1f - foot.begunAt, 0.05f));
                float t = Mathf.Clamp01(foot.step);

                Vector3 to = rest + (foot.timed ? Vector3.zero : way * (FootTravel * 0.5f));
                Vector3 land = OnGround(transform.TransformPoint(to), out Vector3 slope);
                to.y = land.y - transform.position.y;
                float eased = Mathf.SmoothStep(0f, 1f, t), quick = Mathf.InverseLerp(1f, player.sprintSpeed, speed);
                here = Vector3.Lerp(foot.from, to, eased);
                here.y += (foot.timed ? 0.05f : Mathf.Lerp(0.06f, 0.24f, quick) * (1.4f - 0.9f * t)) * Mathf.Sin(t * Mathf.PI);
                // Running, the leg goes on behind him first, and reaches further than where it comes down.
                if (!foot.timed) here += way * (quick * quick * (t < 0.5f ? -0.24f * Mathf.Sin(t * 2f * Mathf.PI) : -0.2f * Mathf.Sin(t * 2f * Mathf.PI)));
                foot.place = transform.TransformPoint(here);
                foot.normal = Vector3.Slerp(foot.normal, slope, t);
                foot.yaw = Mathf.LerpAngle(foot.fromYaw, yaw + turn + Outward(i), eased);
                float kick = foot.timed ? 10f : Mathf.Lerp(30f, 62f, quick);
                foot.pitch = Mathf.Lerp(foot.fromPitch, foot.timed ? 0f : -14f, eased) + kick * Mathf.Sin(Mathf.Min(t * 1.5f, 1f) * Mathf.PI) * 0.6f;
                if (t >= 1f)
                {
                    foot.planted = true;
                    foot.place = OnGround(foot.place, out foot.normal);
                    if (!foot.timed) height.speed -= 0.12f * loose * Mathf.Lerp(1f, 2f, quick);
                }
            }
            else if (walking)
            {
                // Down on the heel, then flat, then off over the toes.
                float s = own / Mathf.Max(stands, 0.01f), roll = s < 0.25f ? -14f * (1f - s / 0.25f) : s > 0.55f ? 40f * Mathf.InverseLerp(0.55f, 1f, s) : 0f;
                foot.pitch = Mathf.Lerp(foot.pitch, roll, Follow(40f, dt));
            }
            else foot.pitch = Mathf.Lerp(foot.pitch, 0f, Follow(18f, dt));
            foot.ahead = Vector3.Dot(transform.InverseTransformPoint(foot.place) - rest, Quaternion.Euler(0f, turn, 0f) * Vector3.forward);
        }
        lastPlace = transform.position;
    }

    // ---- Hips, back and head ----

    private void PoseBody(float dt)
    {
        float speed = Speed, run = Running, quick = Mathf.InverseLerp(0.3f, player.walkSpeed, speed), ground = 1f - air, yaw = transform.eulerAngles.y;
        float turning = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        Vector3 own = transform.InverseTransformDirection(pace), pushed = transform.InverseTransformDirection(push);

        // Which leg carries him: -1 = left, 1 = right. Standing he slowly shifts from one to the other.
        float carries = steps[0].planted == steps[1].planted ? 0f : steps[1].planted ? 1f : -1f;
        if (!Walking && ground > 0.9f && steps[0].planted && steps[1].planted) carries = Mathf.Sin(Time.time * 0.55f) * 0.75f * (1f - pose) - pose;
        support.Move(carries * ground, Walking ? 15f : 3.2f, 0.7f, dt);
        float breathe = Mathf.Sin(Time.time * 1.7f) * (1f - 0.7f * quick);

        height.Move(-0.006f - 0.05f * quick - 0.03f * run - 0.01f * Mathf.Abs(support.place) * (1f - quick), 17f, 0.42f, dt);
        height.place = Mathf.Clamp(height.place, -0.3f, 0.03f);

        leanAhead.Move(Mathf.Clamp(own.z * 1.15f + pushed.z * 0.55f, -12f, 17f) * lean + 6f * air, 11f, 0.45f, dt);
        leanAside.Move(Mathf.Clamp(pushed.x * 0.45f + Mathf.Clamp(turning, -240f, 240f) * speed * 0.009f, -10f, 10f) * lean, 11f, 0.45f, dt);
        float ahead = steps[0].ahead - steps[1].ahead; // the left foot further than the right one
        twist.Move(Mathf.Clamp(ahead, -0.8f, 0.8f) * 20f * loose * ground * quick, 19f, 0.6f, dt);

        float roll = support.place * Mathf.Lerp(3.5f, 5f, quick) * loose;
        Quaternion hipTurn = Quaternion.Euler(leanAhead.place * 0.35f, turn + twist.place, roll - leanAside.place * 0.4f);
        Quaternion backTurn = Quaternion.Euler(leanAhead.place + 0.5f * breathe, turn * 0.25f - twist.place * 1.25f, -leanAside.place - roll * 0.55f);

        // The body hangs below the eyes: the neck keeps its place, and the hips swing under it.
        Vector3 toChest = hipTurn * Vector3.up * Spine, toNeck = toChest + backTurn * Vector3.up * NeckHigh;
        float behind = Mathf.Lerp(NeckBehindEyes, NeckLookingDown, LookingDown);
        Vector3 place = new Vector3(support.place * 0.022f * loose - toNeck.x, HipHigh + height.place, -behind - toNeck.z);
        if (!Walking) place.x += support.place * 0.02f;

        // Never higher than his legs are long.
        for (int i = 0; i < 2; i++)
        {
            if (!steps[i].planted) continue;
            Vector3 joint = place + hipTurn * new Vector3((i * 2 - 1) * HipWide, 0f, 0f), at = transform.InverseTransformPoint(AnkleOf(i));
            float flat = new Vector2(joint.x - at.x, joint.z - at.z).magnitude, reach = Thigh + Shin - 0.004f;
            float highest = at.y + Mathf.Sqrt(Mathf.Max(reach * reach - flat * flat, 0.09f));
            if (joint.y > highest) place.y -= joint.y - highest;
        }
        hips.localPosition = place;
        hips.localRotation = hipTurn;
        chest.localRotation = Quaternion.Inverse(hipTurn) * backTurn;
        chest.localScale = new Vector3(1f + 0.006f * breathe, 1f, 1f + 0.018f * breathe);
        float nod = view != null ? view.Pitch : 0f;
        head.localRotation = Quaternion.Inverse(backTurn) * Quaternion.Euler(Mathf.Clamp(nod, -50f, 60f) * 0.6f * (1f - 0.6f * pose), 0f, -leanAside.place * 0.3f);

        for (int i = 0; i < 2; i++)
        {
            Vector3 ankle = AnkleOf(i), forward = transform.rotation * Quaternion.Euler(0f, turn * 0.6f + Outward(i) * 0.6f, 0f) * Vector3.forward;
            Bend(thighs[i], shins[i], Thigh, Shin, ankle, Quaternion.FromToRotation(-transform.up, ankle - thighs[i].position) * forward, forward);
            feet[i].rotation = FootTurn(i);
        }

        // Hair and backpack stay behind when he goes up, and bounce on when he comes down.
        float hipSpeed = (hips.position.y - bouncedAt) / dt, jolt = Mathf.Clamp((hipSpeed - hipSpeedBefore) / dt, -60f, 60f);
        bouncedAt = hips.position.y;
        hipSpeedBefore = hipSpeed;
        hairBounce.speed -= jolt * 0.35f * dt * loose;
        hairBounce.Move(0f, 24f, 0.24f, dt);
        hairTilt.Move(Mathf.Clamp(-pushed.z * 0.8f - own.z * 0.5f, -14f, 14f) * loose, 16f, 0.25f, dt);
        packBounce.speed -= jolt * 0.4f * dt * loose;
        packBounce.Move(0f, 20f, 0.3f, dt);
        packTilt.Move(-twist.place * 0.35f, 12f, 0.35f, dt);
        hairBounce.place = Mathf.Clamp(hairBounce.place, -0.025f, 0.03f);
        packBounce.place = Mathf.Clamp(packBounce.place, -0.035f, 0.04f);
        hair.localPosition = Vector3.up * (0.13f + hairBounce.place);
        hair.localRotation = Quaternion.Euler(hairTilt.place, 0f, 0f);
        pack.localPosition = new Vector3(0f, -0.06f + packBounce.place, -0.21f - 0.25f * Mathf.Abs(packBounce.place));
        pack.localRotation = Quaternion.Euler(packBounce.place * 90f, 0f, packTilt.place);
    }

    private Quaternion FootTurn(int i) => Quaternion.FromToRotation(Vector3.up, steps[i].normal) * Quaternion.Euler(0f, steps[i].yaw, 0f) * Quaternion.Euler(steps[i].pitch, 0f, 0f);

    // The foot rolls over its ball or over its heel, so nothing goes through the ground.
    private Vector3 AnkleOf(int i)
    {
        Quaternion turned = FootTurn(i), flat = turned * Quaternion.Euler(-steps[i].pitch, 0f, 0f);
        Vector3 over = Vector3.forward * (steps[i].pitch > 0f ? Ball : -Heel);
        return steps[i].place + flat * over + turned * (Vector3.up * Ankle - over);
    }

    // Two bones from a joint to a place, with the knee or the elbow towards 'side'. The bones point down.
    private static void Bend(Transform upper, Transform lower, float upperLength, float lowerLength, Vector3 to, Vector3 side, Vector3 front)
    {
        Vector3 from = upper.position, way = to - from;
        float length = Mathf.Clamp(way.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.06f, upperLength + lowerLength - 0.001f);
        way.Normalize();
        float along = (upperLength * upperLength - lowerLength * lowerLength + length * length) / (2f * length);
        Vector3 out90 = (side - way * Vector3.Dot(side, way)).normalized;
        Vector3 middle = from + way * along + out90 * Mathf.Sqrt(Mathf.Max(upperLength * upperLength - along * along, 0f)), end = from + way * length;
        upper.rotation = PointDown(middle - from, front);
        lower.rotation = PointDown(end - middle, front);
    }

    private static Quaternion PointDown(Vector3 bone, Vector3 front)
    {
        Vector3 up = -bone.normalized;
        return Quaternion.LookRotation(front - up * Vector3.Dot(front, up), up);
    }

    // ---- Arms ----

    private void PoseArms(float dt)
    {
        float quick = Mathf.InverseLerp(0.3f, player.walkSpeed, Speed), run = Running, ground = 1f - air, breathe = Mathf.Sin(Time.time * 1.7f - 0.4f);
        Vector3 pushed = transform.InverseTransformDirection(push);
        float backYaw = turn * 0.25f - twist.place * 1.25f + turn + twist.place;
        Quaternion hangs = transform.rotation * Quaternion.Euler(leanAhead.place * 0.3f, (backYaw - turn - twist.place) * 0.6f, -leanAside.place * 0.5f);
        bool bagOpen = InventoryUI.IsOpen;

        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1, inHand = i == 1 ? holding : 0f;
            // Every arm goes along with the other leg, and hangs a little behind.
            float with = Mathf.Clamp(steps[1 - i].ahead / (FootTravel * 0.5f), -1.3f, 1.3f);
            float goal = with * Mathf.Lerp(24f, 31f, run) * quick * ground * armSwing + Mathf.Lerp(0f, 6f, run) - 4f * run;
            goal = Mathf.Lerp(goal, 20f + goal * 0.18f - 70f * (holder != null ? holder.Charge : 0f), inHand);
            if (bagOpen) goal = 32f;
            goal += air * 16f;
            float before = swing[i].speed;
            swing[i].speed -= pushed.z * 9f * dt * loose;
            swing[i].Move(goal, 13f, 0.42f, dt);

            // The forearm has weight too: it stays behind when the upper arm speeds up.
            float bend = Mathf.Lerp(Mathf.Lerp(12f, 34f, quick), 60f, run) + Mathf.Max(with, 0f) * 14f * quick + air * 22f;
            bend = Mathf.Lerp(bend, 68f, inHand);
            if (bagOpen) bend = 74f;
            elbow[i].speed -= (swing[i].speed - before) * 0.45f * loose;
            elbow[i].Move(bend, 15f, 0.42f, dt);
            elbow[i].place = Mathf.Clamp(elbow[i].place, 3f, 130f);
            spread[i].Move(6f + 1.2f * breathe * (1f - quick) + air * 40f + 3f * run, 10f, 0.4f, dt);
            wrist[i].Move(Mathf.Clamp(-elbow[i].speed * 0.05f - swing[i].speed * 0.04f, -28f, 28f) * loose, 20f, 0.4f, dt);

            arms[i].rotation = hangs * Quaternion.Euler(-swing[i].place, 0f, side * spread[i].place);
            forearms[i].localRotation = Quaternion.Euler(-elbow[i].place, 0f, -side * (4f + 3f * run));
            hands[i].localRotation = Quaternion.Euler(wrist[i].place - 6f, 0f, 0f);
        }

        if (pose > 0f) LogoPose(Mathf.SmoothStep(0f, 1f, pose));

        for (int i = 0; i < 2; i++)
        {
            // Never in the way: of what he holds, of the hand above the eyes, or of the view ahead.
            bool show = !bagOpen && pose < 0.02f && (view == null || view.Pitch > 42f) && (i == 0 || holding < 0.5f);
            foreach (Renderer part in seenArms[i]) if (part.enabled != show) part.enabled = show;
        }
    }

    // One hand on the hip and the other above the eyes, looking out over the land.
    private void LogoPose(float amount)
    {
        void Reach(int i, Vector3 hand, Vector3 to, Vector3 side, Vector3 palm)
        {
            Quaternion upper = arms[i].rotation, lower = forearms[i].rotation, end = hands[i].rotation;
            Bend(arms[i], forearms[i], UpperArm, Forearm, hand, side, transform.forward);
            Quaternion upperTo = arms[i].rotation, lowerTo = forearms[i].rotation, endTo = Quaternion.LookRotation(palm, -(to - hand).normalized);
            arms[i].rotation = Quaternion.Slerp(upper, upperTo, amount);
            forearms[i].rotation = Quaternion.Slerp(lower, lowerTo, amount);
            hands[i].rotation = Quaternion.Slerp(end, endTo, amount);
        }
        Vector3 right = chest.right, up = transform.up, front = transform.forward;
        Vector3 hip = hips.position - right * 0.17f + up * 0.13f + front * 0.03f;
        Reach(0, hip - right * 0.025f, hip + right * 0.06f + front * 0.05f, -right * 1f - front * 0.35f, front);
        Vector3 brow = head.position + up * 0.17f + front * 0.13f;
        Reach(1, brow + right * 0.15f + up * 0.005f, brow, right + up * 0.45f, up);
    }
}
