using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Small insects around the player, only to look at: ladybugs, beetles, lines of ants that disappear
// into a hole in a tree, butterflies or moths, and little clouds of gnats. They have no colliders and
// are never saved. They appear out of sight, live for a while, and leave by flying off, digging in or
// walking into the bark.
//
// The knife can hit them, see Swat; what is left of them is made by Splats.
//
// Trailhead > Setup Insects adds this object. Run it again after moving rocks, logs or trees.
public class Insects : MonoBehaviour
{
    private static readonly int PoseId = Shader.PropertyToID("_Pose"), TintId = Shader.PropertyToID("_Tint");

    [Header("How many at the same time")]
    [Range(0, 40)] public int ladybugs = 12;
    [Range(0, 20)] public int beetles = 5;
    [Range(0, 8)] public int antLines = 3;
    [Range(1, 20)] public int antsPerLine = 9;
    [Range(0, 15)] public int butterflies = 4;
    [Range(0, 15)] public int moths = 0;
    [Range(0, 6)] public int gnatClouds = 2;
    [Tooltip("Extra moths in the dark, only in a scene with the day and night cycle.")]
    [Range(0, 15)] public int nightMoths = 3;

    // 1 = day, 0 = night. Set by the day and night cycle. Insects that are already there finish
    // what they were doing; fewer new ones appear.
    public float Daylight { get; set; } = 1f;
    private int ByDay(int count) => Mathf.RoundToInt(count * Daylight);

    [Header("Look")]
    [Tooltip("1 = normal. They are drawn larger than real insects, or you would never see them.")]
    [Range(0.4f, 3f)] public float size = 1f;
    [Tooltip("Meters around the player where insects live.")]
    [Range(6f, 30f)] public float radius = 14f;

    [Header("Hitting them with the knife")]
    [Tooltip("Meters from the eyes. A little more than the knife itself reaches, because they are so small.")]
    [Range(1f, 4f)] public float hitReach = 2.7f;
    [Tooltip("An insect within this many meters of where you aim is hit.")]
    [Range(0.05f, 0.8f)] public float hitWidth = 0.26f;

    [Header("Set by Trailhead > Setup Insects")]
    public InsectSpots spots;
    public Material material;
    [Tooltip("Places without insects: x, y, z and the distance in meters.")]
    public Vector4[] quietPlaces = new Vector4[0];

    private const int Kinds = 7, MaxDrawn = 256, GnatsPerCloud = 12;
    private const float InView = 8f;            // nearer than this, nothing appears while you are looking
    private const float ScareDistance = 1.2f;

    private enum Kind { Ladybug, Beetle, Ant, Butterfly, Moth, Gnat, Knot }
    private enum State { Walk, Open, Fly, Rest, Leave }

    private class Insect
    {
        public Kind kind;
        public State state;
        public Vector3 position, normal, heading, velocity, target, targetNormal;
        public Vector3 from, to, fromNormal, toNormal;
        public Quaternion rotation;
        public float along, length;             // of the step from 'from' to 'to'
        public float speed, size, show, showSpeed, seed, age, life, timer, pause, ceiling;
        public float legs, wings, cover, sink, scared, lane;
        public bool goingDown, landing;
        public int blocked;
        public Line line;
        public Color tint;
    }

    // One tree with ants. They walk from the grass to the hole, and a few come back down.
    private class Line
    {
        public bool active;
        public Vector3 trunk, root, rootNormal, hole, holeNormal;
        public Quaternion holeRotation;
        public float show, timer, size;
        public int ants, prop;
    }

    private class Cloud
    {
        public bool active;
        public Vector3 center;
        public float show, life, seed;
        public int hit;     // one bit for every gnat that the knife got
    }

    private class Batch
    {
        public Mesh mesh;
        public int count;
        public readonly Matrix4x4[] places = new Matrix4x4[MaxDrawn];
        public readonly Vector4[] poses = new Vector4[MaxDrawn], tints = new Vector4[MaxDrawn];
        public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    }

    private readonly List<Insect> insects = new List<Insect>(128);
    private readonly Stack<Insect> unused = new Stack<Insect>(128);
    private readonly Line[] lines = new Line[8];
    private readonly Cloud[] clouds = new Cloud[6];
    private readonly Batch[] batches = new Batch[Kinds];
    private readonly int[] alive = new int[Kinds];
    private readonly List<int> near = new List<int>(256);
    private readonly Plane[] view = new Plane[6];

    public static Insects Current { get; private set; }

    private Splats splats;
    private PlayerMovement player;
    private Transform playerPlace;
    private Camera eye;
    private int ground;
    private Vector3 feet, nearFrom;
    private float nextSpawn;
    private int spawnTurn;

    private static readonly Color[] ButterflyColors =
    {
        new Color(0.95f, 0.42f, 0.1f), new Color(0.95f, 0.9f, 0.75f), new Color(0.3f, 0.52f, 0.85f), new Color(0.95f, 0.75f, 0.15f),
    };

    private void Awake()
    {
        Current = this;
        splats = GetComponent<Splats>();
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        eye = Camera.main;
        ground = LayerMask.GetMask("Ground");
        if (player == null || eye == null || spots == null || material == null)
        {
            Debug.LogWarning("Insects needs a player, a camera, its spots and its material. Run Trailhead > Setup Insects.", this);
            enabled = false;
            return;
        }
        playerPlace = player.transform;

        Mesh[] meshes = { InsectModels.Ladybug(), InsectModels.Beetle(), InsectModels.Ant(), InsectModels.Butterfly(), null, InsectModels.Gnat(), InsectModels.Knot() };
        meshes[(int)Kind.Moth] = meshes[(int)Kind.Butterfly];
        for (int i = 0; i < Kinds; i++) batches[i] = new Batch { mesh = meshes[i] };
        for (int i = 0; i < lines.Length; i++) lines[i] = new Line();
        for (int i = 0; i < clouds.Length; i++) clouds[i] = new Cloud();
        nearFrom = Vector3.positiveInfinity;
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        foreach (Batch batch in batches)
        {
            if (batch != null && batch.mesh != null) Destroy(batch.mesh);
        }
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        feet = playerPlace.position + Vector3.down;
        GeometryUtility.CalculateFrustumPlanes(eye, view);
        foreach (Batch batch in batches) batch.count = 0;

        if (dt > 0f)
        {
            if ((nearFrom - feet).sqrMagnitude > 4f) FindNearProps();
            // Nothing new while waking up or during the ending.
            if (Time.time >= nextSpawn && (player.ControlFactor >= 1f || StartMenu.IsOpen))
            {
                nextSpawn = Time.time + 0.06f;
                Spawn();
            }
        }

        for (int i = insects.Count - 1; i >= 0; i--)
        {
            Insect insect = insects[i];
            if (dt > 0f && !Live(insect, dt))
            {
                Remove(i);
                continue;
            }
            Vector3 place = insect.position - insect.normal * insect.sink;
            Draw(insect.kind, place, insect.rotation, insect.size * insect.show, insect.legs, insect.wings, insect.cover, insect.tint);
        }
        foreach (Line line in lines) LiveLine(line, dt);
        foreach (Cloud cloud in clouds) LiveCloud(cloud, dt);

        RenderParams how = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer, worldBounds = new Bounds(feet, Vector3.one * (radius * 6f)) };
        foreach (Batch batch in batches)
        {
            if (batch.count == 0) continue;
            batch.block.SetVectorArray(PoseId, batch.poses);
            batch.block.SetVectorArray(TintId, batch.tints);
            how.matProps = batch.block;
            Graphics.RenderMeshInstanced(how, batch.mesh, 0, batch.places, batch.count);
        }
    }

    private void Draw(Kind kind, Vector3 position, Quaternion rotation, float scale, float legs, float wings, float cover, Color tint)
    {
        Batch batch = batches[(int)kind];
        if (batch.count >= MaxDrawn || scale <= 0.0001f) return;
        // On a tree that shakes, they shake along.
        position += WoodShake.OffsetAt(position);
        batch.places[batch.count] = Matrix4x4.TRS(position, rotation, Vector3.one * (scale * size));
        batch.poses[batch.count] = new Vector4(legs, wings, cover, 0f);
        batch.tints[batch.count] = tint.linear;
        batch.count++;
    }

    private void Remove(int index)
    {
        Insect insect = insects[index];
        alive[(int)insect.kind]--;
        if (insect.line != null) insect.line.ants--;
        insects[index] = insects[insects.Count - 1];
        insects.RemoveAt(insects.Count - 1);
        unused.Push(insect);
    }

    // ------------------------------------------------------------------
    // The knife
    // ------------------------------------------------------------------
    private const float FlyerExtra = 0.12f;     // flying ones are harder to hit
    private const int GnatsPerSwing = 5;

    // Splats every insect close to where the player aims, and says how many that were. New ones come
    // out of sight, like always.
    public int Swat(Ray aim)
    {
        if (!enabled || splats == null || !splats.isActiveAndEnabled) return 0;
        int hits = 0;
        for (int i = insects.Count - 1; i >= 0; i--)
        {
            Insect insect = insects[i];
            bool flying = IsFlying(insect);
            if (insect.show < 0.35f || !IsHit(aim, insect.position, hitWidth + (flying ? FlyerExtra : 0f))) continue;
            Color color = InsideOf(insect.kind, insect.tint);
            float width = insect.size * size * (insect.kind == Kind.Moth || insect.kind == Kind.Butterfly ? 4.4f : 4f);
            if (flying) Pop(aim, insect.position, color, width);
            else
            {
                splats.Add(insect.position, insect.normal, color, width);
                splats.Burst(insect.position + insect.normal * 0.02f, insect.normal, color, width, 5);
            }
            Remove(i);
            hits++;
        }

        foreach (Cloud cloud in clouds)
        {
            if (cloud == null || !cloud.active) continue;
            int left = GnatsPerSwing;
            for (int i = 0; i < GnatsPerCloud && left > 0; i++)
            {
                Vector3 place = GnatPlace(cloud, i, Time.time);
                if ((cloud.hit & 1 << i) != 0 || GnatShow(cloud, i) < 0.35f || !IsHit(aim, place, hitWidth)) continue;
                cloud.hit |= 1 << i;
                Pop(aim, place, InsideOf(Kind.Gnat, Color.white), 0.085f * size);
                left--;
                hits++;
            }
            if (cloud.hit == (1 << GnatsPerCloud) - 1) cloud.active = false;
        }
        return hits;
    }

    private static bool IsFlying(Insect insect) => insect.state == State.Fly || insect.state == State.Leave && insect.cover > 0.5f;

    private bool IsHit(Ray aim, Vector3 place, float width)
    {
        Vector3 to = place - aim.origin;
        float ahead = Vector3.Dot(to, aim.direction);
        if (ahead < 0.15f || ahead > hitReach || (to - aim.direction * ahead).sqrMagnitude > width * width) return false;
        // Not through a tree. The colliders are a bit thicker than what you see, so the last piece doesn't count.
        float far = to.magnitude;
        return far < 0.35f || !Physics.Raycast(aim.origin, to / far, far - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // In the air: a puff of drops, and a smaller blob on whatever is right behind or below.
    private void Pop(Ray aim, Vector3 place, Color color, float width)
    {
        splats.Burst(place, aim.direction * 0.5f + Vector3.up * 0.4f, color, width, 9);
        if (Cast(place, aim.direction * 0.7f, out Vector3 point, out Vector3 normal)) splats.Add(point, normal, color, width * 0.8f, 0.06f);
        else if (Cast(place, Vector3.down * 3f, out point, out normal)) splats.Add(point, normal, color, width * 0.8f, Mathf.Sqrt((place.y - point.y) * 0.2f));
    }

    // Funny colors, and nothing that looks like blood.
    private static Color InsideOf(Kind kind, Color tint)
    {
        switch (kind)
        {
            case Kind.Ladybug: return new Color(0.98f, 0.66f, 0.12f);
            case Kind.Beetle: return new Color(0.56f, 0.8f, 0.24f);
            case Kind.Ant: return new Color(0.72f, 0.55f, 0.24f);
            case Kind.Butterfly: return Color.Lerp(tint, new Color(1f, 0.92f, 0.6f), 0.35f);
            case Kind.Moth: return new Color(0.88f, 0.82f, 0.62f);
            default: return new Color(0.6f, 0.68f, 0.36f);
        }
    }

    // ------------------------------------------------------------------
    // Appearing
    // ------------------------------------------------------------------
    private void Spawn()
    {
        spawnTurn = (spawnTurn + 1) % 7;
        switch (spawnTurn)
        {
            case 0: case 1: if (alive[(int)Kind.Ladybug] < ByDay(ladybugs)) SpawnCrawler(Kind.Ladybug); break;
            case 2: if (alive[(int)Kind.Beetle] < beetles) SpawnCrawler(Kind.Beetle); break;
            case 3: if (alive[(int)Kind.Butterfly] < ByDay(butterflies)) SpawnFlyer(Kind.Butterfly); break;
            case 4: if (alive[(int)Kind.Moth] < moths + nightMoths - ByDay(nightMoths)) SpawnFlyer(Kind.Moth); break;
            case 5: StartLine(); break;
            case 6: StartCloud(); break;
        }
    }

    private void SpawnCrawler(Kind kind)
    {
        Vector3 point = default, normal = default;
        float ceiling = float.PositiveInfinity;
        InsectSpots.Kind want = kind == Kind.Beetle ? InsectSpots.Kind.Path : (InsectSpots.Kind)Random.Range(0, 4);
        int prop = RandomProp(want);
        if (prop < 0) return;
        spots.RandomPoint(prop, out point, out normal);
        if (want == InsectSpots.Kind.Trunk)
        {
            ceiling = Mathf.Min(spots.props[prop].top, spots.props[prop].bounds.min.y + 2.2f);
            if (point.y > ceiling) return;
        }
        else if (normal.y < 0.25f) return;
        if (!CanAppear(point, 2.5f) || IsBuried(point)) return;

        Insect insect = New(kind, point, normal);
        insect.ceiling = ceiling;
        insect.speed = kind == Kind.Beetle ? Random.Range(0.1f, 0.16f) : Random.Range(0.045f, 0.075f);
        insect.size = kind == Kind.Beetle ? Random.Range(0.068f, 0.09f) : Random.Range(0.054f, 0.07f);
        insect.life = Random.Range(25f, 65f);
        insect.timer = Random.Range(1f, 5f);
        float shade = Random.Range(0.85f, 1.1f);
        insect.tint = new Color(shade, shade * Random.Range(0.9f, 1.05f), shade);
    }

    private void SpawnFlyer(Kind kind)
    {
        float turn = Random.Range(0f, Mathf.PI * 2f), away = Random.Range(5f, radius);
        Vector3 place = feet + new Vector3(Mathf.Sin(turn) * away, 0f, Mathf.Cos(turn) * away);
        if (!GroundBelow(place, out Vector3 floor)) return;
        place = floor + Vector3.up * Random.Range(0.6f, 1.8f);
        if (!CanAppear(place, 4f) || Physics.CheckSphere(place, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;

        Insect insect = New(kind, place, Vector3.up);
        insect.state = State.Fly;
        insect.speed = kind == Kind.Moth ? Random.Range(0.9f, 1.3f) : Random.Range(0.7f, 1.1f);
        insect.size = kind == Kind.Moth ? Random.Range(0.04f, 0.05f) : Random.Range(0.055f, 0.075f);
        insect.life = Random.Range(35f, 80f);
        insect.cover = 1f;
        insect.tint = kind == Kind.Moth ? Color.Lerp(new Color(0.75f, 0.7f, 0.6f), new Color(0.55f, 0.5f, 0.48f), Random.value) : ButterflyColors[Random.Range(0, ButterflyColors.Length)];
        ChooseTarget(insect);
    }

    private Insect New(Kind kind, Vector3 point, Vector3 normal)
    {
        Insect insect = unused.Count > 0 ? unused.Pop() : new Insect();
        Vector3 heading = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
        if (heading.sqrMagnitude < 0.01f) heading = Vector3.ProjectOnPlane(Vector3.right, normal);
        insect.kind = kind;
        insect.state = State.Walk;
        insect.position = insect.from = insect.to = point;
        insect.normal = insect.fromNormal = insect.toNormal = normal;
        insect.heading = heading.normalized;
        insect.velocity = Vector3.zero;
        insect.rotation = Quaternion.LookRotation(insect.heading, normal);
        insect.along = insect.length = 0f;
        insect.show = 0f;
        insect.showSpeed = 1.6f;
        insect.seed = Random.Range(0f, 500f);
        insect.age = insect.legs = insect.wings = insect.cover = insect.sink = insect.scared = insect.pause = insect.lane = 0f;
        insect.goingDown = insect.landing = false;
        insect.blocked = 0;
        insect.ceiling = float.PositiveInfinity;
        insect.line = null;
        insect.tint = Color.white;
        insects.Add(insect);
        alive[(int)kind]++;
        return insect;
    }

    // ------------------------------------------------------------------
    // Living. Returns false once the insect is gone.
    // ------------------------------------------------------------------
    private bool Live(Insect insect, float dt)
    {
        insect.age += dt;
        float away = (insect.position - feet).magnitude;
        if (away > radius * 2f) return false;
        if (away > radius * 1.35f && insect.state != State.Leave) Leave(insect, 2.5f);

        insect.show = Mathf.MoveTowards(insect.show, insect.state == State.Leave ? 0f : 1f, insect.showSpeed * dt);
        if (insect.state == State.Leave && insect.show <= 0f) return false;

        bool close = away < ScareDistance;
        switch (insect.state)
        {
            case State.Walk:
                if (insect.kind == Kind.Ladybug && (close && insect.age > 1f || insect.age > insect.life)) { insect.state = State.Open; insect.timer = 0f; break; }
                if (insect.kind == Kind.Beetle)
                {
                    if (close && insect.scared <= 0f)
                    {
                        insect.scared = 1.5f;
                        insect.pause = 0f;
                        Vector3 flee = Vector3.ProjectOnPlane(insect.position - feet, insect.normal);
                        if (flee.sqrMagnitude > 0.001f) insect.heading = flee.normalized;
                    }
                    insect.scared -= dt;
                    if (insect.age > insect.life && insect.normal.y > 0.7f) { Leave(insect, 1.1f); break; }
                }
                if (insect.kind == Kind.Ant && insect.age > insect.life) { Leave(insect, 2f); break; }
                Walk(insect, dt);
                break;

            case State.Open:
                insect.timer += dt;
                insect.cover = Mathf.Clamp01(insect.timer / 0.35f);
                if (insect.timer < 0.55f) break;
                insect.state = State.Fly;
                insect.velocity = insect.normal * 0.5f + Vector3.up * 0.3f;
                insect.target = insect.position + insect.normal * 2f + Vector3.up * Random.Range(2f, 3.5f) + Horizontal(Random.Range(2f, 4f));
                insect.life = insect.age + Random.Range(2.2f, 3.2f);
                insect.speed = 1.5f;
                break;

            case State.Fly:
                Fly(insect, dt);
                if (insect.age > insect.life && !insect.landing)
                {
                    insect.target = insect.position + Vector3.up * 4f + insect.velocity * 3f;
                    Leave(insect, 0.7f);
                }
                break;

            case State.Rest:
                insect.timer -= dt;
                // Wings slowly open and close, mostly held up.
                insect.wings = 0.75f + 0.6f * Mathf.Sin(insect.age * 1.7f + insect.seed) * Mathf.PerlinNoise(insect.seed, insect.age * 0.5f);
                if (insect.timer <= 0f || away < 1.7f)
                {
                    insect.state = State.Fly;
                    insect.velocity = insect.normal * 0.8f;
                    ChooseTarget(insect);
                }
                break;

            case State.Leave:
                if (insect.kind == Kind.Ant || insect.kind == Kind.Beetle) insect.sink += dt * insect.size * 0.35f;
                if (insect.kind == Kind.Beetle) insect.legs += dt * 22f;
                if (insect.cover > 0.5f) Fly(insect, dt);
                break;
        }
        return true;
    }

    private static void Leave(Insect insect, float speed)
    {
        insect.state = State.Leave;
        insect.showSpeed = speed;
    }

    private void Walk(Insect insect, float dt)
    {
        // Turn first, then walk, so nobody slides sideways.
        Quaternion facing = Quaternion.LookRotation(insect.heading, insect.normal);
        float off = Quaternion.Angle(insect.rotation, facing);
        insect.rotation = Quaternion.RotateTowards(insect.rotation, facing, dt * Mathf.Max(200f, off * 9f));
        if (off > 50f)
        {
            insect.legs += dt * 14f;
            return;
        }

        if (insect.pause > 0f)
        {
            insect.pause -= dt;
            return;
        }
        insect.timer -= dt;
        if (insect.timer <= 0f && insect.scared <= 0f)
        {
            bool ant = insect.kind == Kind.Ant;
            insect.pause = ant ? Random.Range(0.1f, 0.5f) : Random.Range(0.4f, 2.4f);
            insect.timer = ant ? Random.Range(2f, 9f) : Random.Range(1.5f, 6f);
        }

        float pace = 0.55f + 0.9f * Mathf.PerlinNoise(insect.seed + 40f, insect.age * 0.8f);
        if (insect.scared > 0f) pace = 3.2f;
        float distance = insect.speed * pace * dt;
        insect.legs += distance / (insect.size * size) * 9f;
        insect.along += distance;
        if (insect.along >= insect.length)
        {
            float extra = insect.along - insect.length;
            if (!NextStep(insect)) return;
            insect.along = Mathf.Min(extra, insect.length);
        }
        float t = insect.length > 0f ? insect.along / insect.length : 1f;
        insect.position = Vector3.Lerp(insect.from, insect.to, t);
        insect.normal = Vector3.Slerp(insect.fromNormal, insect.toNormal, t).normalized;
        // Keep looking along the surface while it bends.
        Vector3 ahead = Vector3.ProjectOnPlane(insect.heading, insect.normal);
        if (ahead.sqrMagnitude > 0.001f) insect.heading = ahead.normalized;
    }

    private bool NextStep(Insect insect)
    {
        insect.position = insect.from = insect.to;
        insect.normal = insect.fromNormal = insect.toNormal;
        insect.along = insect.length = 0f;

        float noise = (Mathf.PerlinNoise(insect.seed, insect.age * (insect.kind == Kind.Ant ? 0.9f : 0.6f)) - 0.5f) * 2f;
        Vector3 way = insect.heading;
        if (insect.kind == Kind.Ant)
        {
            Vector3 goal = insect.goingDown ? insect.target : insect.line.hole;
            Vector3 aim = goal - insect.position;
            float left = aim.magnitude;
            // Coming down, the foot of the trunk is good enough too.
            if (left < 0.045f || insect.goingDown && insect.normal.y < 0.6f && aim.y > -0.06f)
            {
                Leave(insect, 3f);
                return false;
            }
            // On the ground, go to the foot of the tree first. Aiming at the hole would lead uphill instead.
            if (insect.normal.y > 0.6f)
            {
                if (!insect.goingDown) aim = insect.line.trunk - insect.position;
                aim.y = 0f;
            }
            Vector3 flat = Vector3.ProjectOnPlane(aim, insect.normal);
            if (flat.sqrMagnitude > 0.0004f) way = Quaternion.AngleAxis((noise * 75f + insect.lane) * Mathf.Clamp01((left - 0.05f) * 4f), insect.normal) * flat.normalized;
        }
        else if (insect.scared <= 0f) way = Quaternion.AngleAxis(noise * 34f, insect.normal) * way;

        float step = insect.kind == Kind.Ant ? 0.03f : 0.05f, side = noise > 0f ? 1f : -1f;
        for (int i = 0; i < 6; i++)
        {
            float turn = (i + 1) / 2 * 38f * (i % 2 == 0 ? -side : side);
            if (!TryStep(insect, Quaternion.AngleAxis(turn, insect.normal) * way, step)) continue;
            insect.blocked = 0;
            return true;
        }

        insect.heading = -insect.heading;
        if (++insect.blocked > 4) Leave(insect, 1.5f);
        return false;
    }

    private bool TryStep(Insect insect, Vector3 way, float step)
    {
        Vector3 up = insect.normal;
        // Look from a little behind, or an insect right against the bark would miss it and walk into the tree.
        if (Cast(insect.position + up * 0.015f - way * 0.03f, way * (step + 0.045f), out Vector3 point, out Vector3 normal))
        {
            // Something in front: climb it, unless it hangs over or a beetle finds it too steep.
            if (Vector3.Dot(normal, up) < (insect.kind == Kind.Ant ? -0.7f : -0.3f) || insect.kind == Kind.Beetle && normal.y < 0.6f) return false;
        }
        else if (!Cast(insect.position + way * step + up * 0.04f, up * -0.16f, out point, out normal) || Vector3.Dot(normal, up) < 0.1f) return false;

        if (insect.kind != Kind.Ant && normal.y < -0.15f || point.y > insect.ceiling || IsQuiet(point)) return false;
        if (insect.kind == Kind.Ant && normal.y > 0.6f && IsInTrunk(insect.line, point)) return false;
        float length = Vector3.Distance(point, insect.position);
        if (length < 0.003f) return false;
        insect.to = point;
        insect.toNormal = normal;
        insect.length = length;
        insect.heading = way;
        return true;
    }

    private bool IsInTrunk(Line line, Vector3 point)
    {
        Vector3 outward = point - line.trunk;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.0001f) return true;
        outward = outward.normalized * 0.8f;
        point.y += 0.05f;
        return CastProp(line.prop, point + outward, -outward, out _, out _);
    }

    private void Fly(Insect insect, float dt)
    {
        Vector3 aim = insect.target - insect.position;
        float left = aim.magnitude;
        bool ladybug = insect.kind == Kind.Ladybug;
        float calm = insect.landing ? Mathf.Clamp01(left / 1.2f) : 1f;

        // Flutter around the straight line instead of following it.
        float t = insect.age;
        Vector3 wobble = new Vector3(Mathf.PerlinNoise(insect.seed, t * 0.9f) - 0.47f, (Mathf.PerlinNoise(insect.seed + 90f, t * 1.6f) - 0.47f) * 1.3f, Mathf.PerlinNoise(insect.seed + 180f, t * 0.9f) - 0.47f);
        Vector3 wanted = aim / Mathf.Max(left, 0.001f) * (insect.speed * Mathf.Lerp(0.2f, 1f, calm)) + wobble * (insect.speed * (ladybug ? 1.4f : 3.2f) * calm);
        insect.velocity = Vector3.Lerp(insect.velocity, wanted, 1f - Mathf.Exp(-dt * (insect.landing ? 5f : 3f)));

        float beat = Mathf.Sin(t * (ladybug ? 130f : insect.kind == Kind.Moth ? 75f : 48f) + insect.seed);
        insect.wings = ladybug ? 0.15f + beat * 0.7f : 0.3f + beat * 0.85f;
        insect.position += insect.velocity * dt;
        if (!ladybug) insect.position += Vector3.up * (-beat * 0.12f * calm * dt * 6f);

        Vector3 flat = new Vector3(insect.velocity.x, insect.velocity.y * 0.35f, insect.velocity.z);
        Vector3 up = insect.landing ? Vector3.Slerp(insect.targetNormal, Vector3.up, Mathf.Clamp01(left * 2f)) : Vector3.up;
        insect.normal = Vector3.Slerp(insect.normal, up, dt * 6f).normalized;
        if (new Vector2(flat.x, flat.z).sqrMagnitude > 0.01f)
        {
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(flat, insect.landing ? insect.normal : Vector3.zero), insect.normal);
            insect.rotation = Quaternion.Slerp(insect.rotation, facing, 1f - Mathf.Exp(-dt * 7f));
        }
        if (ladybug || insect.state == State.Leave) return;

        if (insect.landing && left < 0.03f)
        {
            insect.position = insect.target;
            insect.normal = insect.targetNormal;
            insect.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(insect.rotation * Vector3.forward, insect.normal), insect.normal);
            insect.state = State.Rest;
            insect.landing = false;
            insect.timer = Random.Range(4f, 11f);
            return;
        }
        insect.timer -= dt;
        if (!insect.landing && left < 0.6f || insect.timer <= 0f) ChooseTarget(insect);
    }

    // The next place to fly to: sometimes a rock or log to rest on, otherwise somewhere above the grass.
    private void ChooseTarget(Insect insect)
    {
        insect.landing = false;
        insect.timer = Random.Range(3f, 6f);
        insect.target = insect.position + Horizontal(1.5f) + Vector3.up * 0.3f;

        if (Random.value < 0.4f)
        {
            int prop = RandomProp(Random.value < 0.6f ? InsectSpots.Kind.Rock : InsectSpots.Kind.Log);
            if (prop >= 0)
            {
                spots.RandomPoint(prop, out Vector3 point, out Vector3 normal);
                bool free = normal.y > 0.55f && !IsBuried(point) && !IsQuiet(point) && (point - feet).sqrMagnitude > 4f;
                if (free && !Physics.Linecast(insect.position, point + normal * 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    insect.landing = true;
                    insect.target = point;
                    insect.targetNormal = normal;
                    insect.timer = 12f;
                    return;
                }
            }
        }

        for (int i = 0; i < 3; i++)
        {
            Vector3 place = insect.position + Horizontal(Random.Range(1.5f, 5f));
            if ((place - feet).magnitude > radius || !GroundBelow(place, out Vector3 floor)) continue;
            place = floor + Vector3.up * Random.Range(0.5f, 2.1f);
            if (IsQuiet(place) || Physics.Linecast(insect.position, place, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            insect.target = place;
            return;
        }
    }

    // ------------------------------------------------------------------
    // Ants
    // ------------------------------------------------------------------
    private void StartLine()
    {
        Line line = null;
        int active = 0;
        foreach (Line l in lines)
        {
            if (l.active) active++;
            else if (l.ants == 0) line = l;
        }
        if (line == null || active >= antLines) return;

        int prop = RandomProp(InsectSpots.Kind.Trunk);
        if (prop < 0) return;
        Matrix4x4 place = spots.props[prop].place;
        Vector3 trunk = place.GetColumn(3);
        foreach (Line l in lines) if (l.active && (l.hole - trunk).sqrMagnitude < 9f) return;

        // On the side of the trunk that faces the player, more or less.
        float turn = Mathf.Atan2(feet.x - trunk.x, feet.z - trunk.z) + Random.Range(-1.1f, 1.1f);
        Vector3 outward = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
        if (!GroundBelow(trunk + outward * 0.6f, out Vector3 floor)) return;
        float highest = Mathf.Min(spots.props[prop].top, floor.y + 1.6f);
        float height = Random.Range(floor.y + 0.85f, highest);
        if (highest < floor.y + 0.95f) return;

        // The hole needs a flat bit of bark.
        Vector3 start = new Vector3(trunk.x, height, trunk.z) + outward, side = Vector3.Cross(Vector3.up, outward);
        if (!CastProp(prop, start, -outward, out Vector3 hole, out Vector3 normal)) return;
        for (int i = 0; i < 4; i++)
        {
            Vector3 shift = i < 2 ? side * (i * 0.07f - 0.035f) : Vector3.up * (i * 0.09f - 0.225f);
            if (!CastProp(prop, start + shift, -outward, out _, out Vector3 other) || Vector3.Dot(other, normal) < 0.995f) return;
        }

        // On a slope some trunks end just above the ground, and ants would walk underneath.
        for (int i = -1; i <= 1; i++)
        {
            Vector3 way = Quaternion.AngleAxis(i * 45f, Vector3.up) * outward;
            if (!GroundBelow(trunk + way * 0.3f, out Vector3 low) || !CastProp(prop, new Vector3(trunk.x, low.y - 0.03f, trunk.z) + way, -way, out _, out _)) return;
        }

        Vector3 foot = trunk + Quaternion.AngleAxis(Random.Range(-35f, 35f), Vector3.up) * normal.normalized * Random.Range(0.45f, 0.7f);
        if (!Cast(new Vector3(foot.x, floor.y + 0.5f, foot.z), Vector3.down * 1.2f, out Vector3 root, out Vector3 rootNormal) || rootNormal.y < 0.5f) return;
        if (!CanAppear(hole, 2.5f) || IsQuiet(root)) return;

        line.active = true;
        line.prop = prop;
        line.trunk = trunk;
        line.hole = hole;
        line.holeNormal = normal;
        line.holeRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, normal), normal);
        line.root = root;
        line.rootNormal = rootNormal;
        line.show = 0f;
        line.timer = 0f;
        line.size = Random.Range(0.09f, 0.12f);
    }

    private void LiveLine(Line line, float dt)
    {
        if (!line.active && line.show <= 0f) return;
        float away = (line.hole - feet).magnitude;
        if (away > radius * 1.35f) line.active = false;
        line.show = Mathf.MoveTowards(line.show, line.active || line.ants > 0 ? 1f : 0f, dt * 2f);
        Draw(Kind.Knot, line.hole, line.holeRotation, line.size * line.show, 0f, 0f, 0f, Color.white);

        line.timer -= dt;
        if (!line.active || line.timer > 0f || line.ants >= antsPerLine || dt <= 0f) return;
        line.timer = Random.Range(0.5f, 2.6f);

        bool down = Random.value < 0.25f;
        Vector3 point = line.hole, normal = line.holeNormal;
        if (!down && !Cast(line.root + line.rootNormal * 0.2f + Horizontal(Random.Range(0f, 0.15f)), line.rootNormal * -0.5f, out point, out normal)) return;
        Vector3 end = line.root + Horizontal(0.12f);
        if (down && Cast(end + Vector3.up * 0.3f, Vector3.down * 0.8f, out Vector3 floor, out _)) end = floor;
        Insect ant = New(Kind.Ant, point, normal);
        ant.line = line;
        line.ants++;
        ant.goingDown = down;
        ant.target = end;
        ant.lane = down ? -14f : 14f;
        ant.speed = Random.Range(0.07f, 0.115f);
        ant.size = Random.Range(0.042f, 0.052f);
        ant.showSpeed = 2.5f;
        ant.timer = Random.Range(1f, 8f);
        ant.life = 45f;
        Vector3 aim = Vector3.ProjectOnPlane((down ? ant.target : line.hole) - point, normal);
        if (aim.sqrMagnitude > 0.0001f) ant.heading = aim.normalized;
        ant.rotation = Quaternion.LookRotation(ant.heading, normal);
        ant.tint = Color.white * Random.Range(0.8f, 1.15f);
    }

    // ------------------------------------------------------------------
    // Gnats
    // ------------------------------------------------------------------
    private void StartCloud()
    {
        Cloud cloud = null;
        int active = 0;
        foreach (Cloud c in clouds)
        {
            if (c.active) active++;
            else cloud = c;
        }
        if (cloud == null || active >= ByDay(gnatClouds)) return;

        float turn = Random.Range(0f, Mathf.PI * 2f), away = Random.Range(4f, radius * 0.9f);
        if (!GroundBelow(feet + new Vector3(Mathf.Sin(turn) * away, 0f, Mathf.Cos(turn) * away), out Vector3 floor)) return;
        Vector3 center = floor + Vector3.up * Random.Range(1.1f, 1.9f);
        if (!CanAppear(center, 3.5f) || Physics.CheckSphere(center, 0.7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        cloud.active = true;
        cloud.center = center;
        cloud.show = 0f;
        cloud.hit = 0;
        cloud.life = Random.Range(25f, 60f);
        cloud.seed = Random.Range(0f, 100f);
    }

    private void LiveCloud(Cloud cloud, float dt)
    {
        if (!cloud.active) return;
        cloud.life -= dt;
        float away = (cloud.center - feet).magnitude;
        bool stay = cloud.life > 0f && away < radius * 1.3f;
        cloud.show = Mathf.MoveTowards(cloud.show, stay ? 1f : 0f, dt * 0.7f);
        if (!stay && cloud.show <= 0f || away > radius * 2f)
        {
            cloud.active = false;
            return;
        }
        for (int i = 0; i < GnatsPerCloud; i++)
        {
            if ((cloud.hit & 1 << i) != 0) continue;
            float show = GnatShow(cloud, i);
            Vector3 place = GnatPlace(cloud, i, Time.time), before = GnatPlace(cloud, i, Time.time - 0.03f);
            Vector3 way = place - before;
            Quaternion facing = way.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(way) : Quaternion.identity;
            Draw(Kind.Gnat, place, facing, 0.017f * show, 0f, Mathf.Sin(Time.time * 140f + i) * 0.8f, 1f, Color.white);
        }
    }

    // They come and go one by one.
    private static float GnatShow(Cloud cloud, int i) => Mathf.Clamp01(cloud.show * 3f - i * 2f / GnatsPerCloud);

    private static Vector3 GnatPlace(Cloud cloud, int i, float time)
    {
        float s = cloud.seed + i * 7.31f, t = time * (0.8f + i % 5 * 0.13f);
        Vector3 loop = new Vector3(Mathf.Sin(t * 1.7f + s) + 0.6f * Mathf.Sin(t * 4.1f + s * 2f), Mathf.Sin(t * 2.3f + s * 3f) + 0.5f * Mathf.Sin(t * 5.3f + s), Mathf.Cos(t * 1.9f + s * 1.3f) + 0.6f * Mathf.Sin(t * 3.7f + s * 4f));
        Vector3 drift = new Vector3(Mathf.Sin(time * 0.23f + cloud.seed), 0.3f * Mathf.Sin(time * 0.31f + cloud.seed), Mathf.Cos(time * 0.19f + cloud.seed)) * 0.3f;
        return cloud.center + drift + Vector3.Scale(loop, new Vector3(0.2f, 0.17f, 0.2f)) * (0.6f + i % 4 * 0.2f);
    }

    // ------------------------------------------------------------------
    // Places
    // ------------------------------------------------------------------
    private void FindNearProps()
    {
        nearFrom = feet;
        near.Clear();
        float reach = radius * 1.4f + 3f;
        for (int i = 0; i < spots.props.Length; i++)
        {
            if (spots.props[i].bounds.SqrDistance(feet) < reach * reach) near.Add(i);
        }
    }

    // A random one of this kind that is near enough, or -1.
    private int RandomProp(InsectSpots.Kind kind)
    {
        int found = -1, count = 0;
        foreach (int i in near)
        {
            if (spots.props[i].kind != kind || spots.props[i].bounds.SqrDistance(feet) > radius * radius) continue;
            if (Random.Range(0, ++count) == 0) found = i;
        }
        return found;
    }

    // The first surface you can see on this line: the land, or anything in the spots file.
    private bool Cast(Vector3 origin, Vector3 way, out Vector3 point, out Vector3 normal)
    {
        float nearest = 1f, length = way.magnitude;
        normal = default;
        bool found = false;
        if (Physics.Raycast(origin, way, out RaycastHit hit, length, ground, QueryTriggerInteraction.Ignore))
        {
            nearest = hit.distance / length;
            normal = hit.normal;
            found = true;
        }
        float margin = (length + 0.01f) * (length + 0.01f);
        foreach (int i in near)
        {
            if (spots.props[i].bounds.SqrDistance(origin) < margin && spots.Cast(i, origin, way, ref nearest, ref normal)) found = true;
        }
        point = origin + way * nearest;
        return found;
    }

    private bool CastProp(int prop, Vector3 origin, Vector3 way, out Vector3 point, out Vector3 normal)
    {
        float nearest = 1f;
        normal = default;
        bool found = spots.Cast(prop, origin, way, ref nearest, ref normal);
        point = origin + way * nearest;
        return found;
    }

    private bool GroundBelow(Vector3 place, out Vector3 floor)
    {
        bool found = Physics.Raycast(place + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, ground, QueryTriggerInteraction.Ignore);
        floor = hit.point;
        return found;
    }

    private bool IsBuried(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 3f, Vector3.down, 3f - 0.005f, ground, QueryTriggerInteraction.Ignore);
    }

    private bool IsQuiet(Vector3 point)
    {
        foreach (Vector4 place in quietPlaces)
        {
            if ((point - (Vector3)place).sqrMagnitude < place.w * place.w) return true;
        }
        return false;
    }

    // Not right next to the player, and not where they are looking unless it is too far to notice.
    private bool CanAppear(Vector3 point, float distance)
    {
        float away = (point - feet).magnitude;
        if (away < distance || away > radius || IsQuiet(point)) return false;
        if (away > InView) return true;
        foreach (Plane plane in view)
        {
            if (plane.GetDistanceToPoint(point) < -0.1f) return true;
        }
        return false;
    }

    private static Vector3 Horizontal(float distance)
    {
        float turn = Random.Range(0f, Mathf.PI * 2f);
        return new Vector3(Mathf.Sin(turn) * distance, 0f, Mathf.Cos(turn) * distance);
    }
}
