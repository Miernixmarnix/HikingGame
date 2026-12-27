using UnityEngine;

// The body of the player: the figure of the HIXZ logo. Looking down the player sees the chest, the legs and the arms; the
// head is only in the shadow, which is always complete, and wears the backpack once it is found. PlayerMovement makes him
// when a scene starts, so he is in every scene. Somebody else has the same body, seen from outside: it only knows the Hiker. Which figure he is, is set in Assets/Resources/Player Body.
//
// Nothing here is a recorded animation. The feet really stand on the ground and take steps when the body moves on, and
// the hips, the back, the arms, the hair and the backpack hang on springs. It doesn't change how the player moves.
// The body hangs below the camera: whatever he does, his neck stays just behind the eyes.
// How the walk feels can be tried out during Play on "Player Body" below the player; the values here are the real ones.
[DefaultExecutionOrder(60)]
public class PlayerBody : MonoBehaviour
{
    [Tooltip("Can be switched during Play to compare them. What the game starts with is set in Assets/Resources/Player Body.")]
    public PlayerSettings.Figure figure;

    [Header("Feel")]
    [Tooltip("1 = normal, 0 = stiff, more = everything on him swings further.")]
    [Range(0f, 2f)] public float loose = 1f;
    [Tooltip("How far the arms swing.")]
    [Range(0f, 2f)] public float armSwing = 1f;
    [Tooltip("How irregular the arms are: every step a little different, sometimes inward, sometimes outward. 0 = always the same.")]
    [Range(0f, 2f)] public float armWander = 1f;
    [Tooltip("How far he leans into speed and turns.")]
    [Range(0f, 2f)] public float lean = 1f;
    [Tooltip("Seconds of standing still with empty hands until he stands like in the logo.")]
    public float poseAfter = 10f;

    private const float SeesFrom = 0.08f;
    private const float NeckBehindEyes = 0.17f, NeckLookingDown = 0.34f;
    private const float MostTwisted = 45f;      // degrees that a standing foot may stay behind when he turns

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

    private Hiker who;
    private HikerState now;                                 // of him, in this frame
    private ItemHand inHand;                                // null as long as he can't hold anything
    private PlayerFigure shown;
    private PlayerSettings.Figure shownFigure;
    private PlayerFigure.Measures m;
    private Transform hips, chest, head, hair, pack;
    private Transform[] thighs, shins, feet, arms, forearms, hands;
    private readonly Foot[] steps = new Foot[2];
    private readonly Spring[] swing = new Spring[2], elbow = new Spring[2], spread = new Spring[2], wrist = new Spring[2], aim = new Spring[2];
    private readonly float[] apart = new float[2], bow = new float[2], clear = new float[2], stepSize = { 1f, 1f }, stepAim = new float[2];
    private Spring height, leanAhead, leanAside, twist, support, hairBounce, hairTilt, packBounce, packTilt;
    private Vector3 pace, paceBefore, push;
    private Vector3 lastPlace;
    private Vector3 shoulderAt, elbowWay;                   // where his right shoulder belongs, and where that elbow points
    private readonly Quaternion[] held = new Quaternion[3];    // how that arm last held something, as seen from the body
    private float reaching, thrown;                         // 1 to 0, after he let go of it
    private float phase, rhythm, turn, lag, offGround, air, stillFor, pose, holding, lastYaw, fall, bouncedAt, hipSpeedBefore;
    private bool wasOnGround = true, started;

    // How far the body moves over a foot that stands.
    private float FootTravel => (m.thigh + m.shin) * 0.835f;

    public static void AddTo(PlayerMovement player)
    {
        MeshRenderer capsule = player.GetComponent<MeshRenderer>();
        if (capsule == null) return;
        capsule.enabled = false;
        LocalHiker hiker = LocalHiker.Of(player);
        // His arms are closer to the eyes than anything else, and shouldn't look cut off.
        if (hiker.Eyes.TryGetComponent(out Camera camera)) camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, SeesFrom);
        AddTo(hiker, PlayerSettings.Current.figure);
    }

    public static PlayerBody AddTo(Hiker hiker, PlayerSettings.Figure figure)
    {
        PlayerBody made = new GameObject("Player Body").AddComponent<PlayerBody>();
        made.transform.SetParent(hiker.transform, false);
        made.who = hiker;
        made.figure = figure;
        made.Wear();
        return made;
    }

    // A foot comes down while he walks. True = he runs.
    public event System.Action<bool> Stepped;
    // He comes down from a jump or a fall.
    public event System.Action Landed;

    private void OnEnable() => PlayerSettings.ColorChanged += Paint;
    private void OnDisable() => PlayerSettings.ColorChanged -= Paint;
    public void Paint() { if (shown != null) shown.SetColor(who.Color); }

    // Puts the chosen figure on the joints that move.
    private void Wear()
    {
        if (shown != null) Destroy(shown.gameObject);
        shownFigure = figure;
        PlayerSettings all = PlayerSettings.Current;
        shown = Instantiate(figure == PlayerSettings.Figure.LowPolyHiker ? all.lowPolyHiker : all.hixzFigure, transform);
        shown.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        if (shown is HixzFigure hixz) hixz.SeenFrom(who.IsSeenFromInside);
        m = shown.size;
        hips = shown.hips; chest = shown.chest; head = shown.head; hair = shown.hair; pack = shown.pack;
        thighs = shown.thighs; shins = shown.shins; feet = shown.feet; arms = shown.arms; forearms = shown.forearms; hands = shown.hands;
        shoulderAt = arms[1].localPosition;
        reaching = 0f;
        pack.gameObject.SetActive(false);
        Paint();
        started = false;
    }

    // ------------------------------------------------------------------
    // Moving
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        if (figure != shownFigure) Wear();
        who.Read();
        now = who.now;
        inHand = who.Hand;
        bool there = now.isThere;
        if (shown.gameObject.activeSelf != there)
        {
            shown.gameObject.SetActive(there);
            started = false;
        }
        if (!there) return;
        if (pack.gameObject.activeSelf != now.hasBackpack) pack.gameObject.SetActive(now.hasBackpack);

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        transform.localPosition = Vector3.down * who.FeetBelow;
        if (!started) Begin();

        // Another place all at once: after loading, or falling out of the world.
        if ((steps[0].place - transform.position).sqrMagnitude > 9f && now.onGround) Begin();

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
        phase = turn = lag = air = stillFor = pose = 0f;
        apart[0] = apart[1] = bow[0] = bow[1] = clear[0] = clear[1] = 0f;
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
    // Jogging he is loose and upright; the slower he runs, the smaller the swing of his arms and the lift of his feet.
    private float Running => Mathf.InverseLerp(PlayerSettings.Current.walkSpeed * 1.05f, PlayerSettings.Current.sprintSpeed * 0.95f, Speed);
    // The body goes back then, so he sees his feet. From outside he just stands there.
    private float LookingDown => who.IsSeenFromInside ? Smooth(25f, 72f, now.pitch) : 0f;
    private bool OnFeet => offGround < 0.13f && (offGround == 0f || now.velocity.y < 2.5f);
    private bool Walking => Speed > 0.35f;

    // How fast and which way he really goes; pushing against a wall is standing still.
    private void Feel(float dt)
    {
        Vector3 speed = now.velocity;
        float rises = speed.y;
        speed.y = 0f;
        pace = Vector3.Lerp(pace, speed, Follow(16f, dt));
        push = Vector3.Lerp(push, Vector3.ClampMagnitude((pace - paceBefore) / dt, 40f), Follow(14f, dt));
        paceBefore = pace;

        // Running over a bump is not a jump yet.
        offGround = now.onGround ? 0f : offGround + dt;
        bool onGround = OnFeet;
        if (!onGround) fall = Mathf.Min(rises, 0f);
        else if (!wasOnGround && air > 0.3f)
        {
            height.speed += Mathf.Max(fall * 0.34f, -2.4f) * loose; // the knees catch his weight
            Landed?.Invoke();
        }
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
        turn = Mathf.Lerp(turn, Mathf.Clamp(side, -65f, 65f), Follow(9f, dt));

        bool empty = inHand == null || inHand.Item == null;
        holding = Mathf.MoveTowards(holding, empty ? 0f : 1f, dt * 5f);
        bool still = Speed < 0.12f && onGround && empty && !now.bagOpen && now.inControl && Mathf.Abs(Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y)) < 90f * dt;
        stillFor = still ? stillFor + dt : 0f;
        pose = Mathf.MoveTowards(pose, stillFor > poseAfter ? 1f : 0f, dt * (stillFor > poseAfter ? 1.3f : 6f));
    }

    // ---- Feet ----

    // Below his hips, as seen from the body.
    private Vector3 RestPlace(int i)
    {
        float side = i * 2 - 1, wide = Mathf.Lerp(m.stepsApart, m.stepsApartRunning, Running);
        if (pose > 0f) wide = Mathf.Lerp(wide, Mathf.Abs(HixzFigure.LogoAnkle(1, i == 0).x), pose);
        Vector3 place = Quaternion.Euler(0f, turn, 0f) * new Vector3(side * wide, 0f, 0f);
        place.z += -0.15f - 0.05f * LookingDown;
        return place;
    }

    private Vector3 OnGround(Vector3 place, out Vector3 normal)
    {
        normal = Vector3.up;
        Vector3 from = place;
        from.y = transform.position.y + 0.75f;
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(who.transform))
        {
            place.y = transform.position.y;
            return place;
        }
        if (hit.normal.y > 0.6f) normal = hit.normal;
        return hit.point;
    }

    private void MoveFeet(float dt)
    {
        float speed = Speed, stride = PlayerMovement.StrideAt(speed), stands = Mathf.Min(FootTravel / stride, 0.6f);
        bool walking = Walking && OnFeet;
        if (walking) phase = Mathf.Repeat(phase + speed * dt / stride, 1f);
        rhythm += walking ? speed * dt / stride : dt * 0.12f;
        Vector3 way = speed > 0.01f ? transform.InverseTransformDirection(pace) / speed : Vector3.forward;
        float yaw = transform.eulerAngles.y;

        for (int i = 0; i < 2; i++)
        {
            ref Foot foot = ref steps[i];
            if (foot.planted) KeepUp(ref foot, i, yaw, walking);
            float own = Mathf.Repeat(phase + i * 0.5f, 1f);
            Vector3 rest = RestPlace(i), here = transform.InverseTransformPoint(foot.place);

            if (!OnFeet)
            {
                here += transform.InverseTransformVector(transform.position - lastPlace); // they fly along with him
                // In the air: one knee up and the other leg behind, and both stretch for the landing.
                float rises = now.velocity.y, tuck = Smooth(-7f, 1f, rises);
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
                else lift = steps[1 - i].planted && (off.magnitude > (pose > 0f ? 0.03f : 0.11f) || apart[i] > 0.02f || Mathf.Abs(Mathf.DeltaAngle(foot.yaw, yaw + Outward(i))) > 28f);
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
                float eased = Mathf.SmoothStep(0f, 1f, t), quick = Mathf.InverseLerp(1f, PlayerMovement.FullSprint, speed);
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
                    foot.place += transform.right * ((i * 2 - 1) * apart[i]);
                    apart[i] = 0f;
                    // The other arm swings along with the next step, and never quite like the last time.
                    stepSize[1 - i] = Random.Range(0.86f, 1.14f);
                    stepAim[1 - i] = Random.Range(-6f, 6f);
                    if (!foot.timed)
                    {
                        height.speed -= 0.12f * loose * Mathf.Lerp(1f, 2f, quick);
                        Stepped?.Invoke(Running > 0.5f);
                    }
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

    // When he turns quicker than he can step, the foot that stands turns along on its toes.
    private void KeepUp(ref Foot foot, int i, float yaw, bool walking)
    {
        float behind = Mathf.DeltaAngle(foot.yaw, yaw + turn + Outward(i)), more = behind - Mathf.Clamp(behind, -MostTwisted, MostTwisted);
        if (more == 0f) return;
        foot.place = transform.position + Quaternion.Euler(0f, more, 0f) * (foot.place - transform.position);
        foot.yaw += more;
        foot.planted = false;
        foot.timed = !walking;
        foot.from = transform.InverseTransformPoint(foot.place);
        foot.fromYaw = foot.yaw;
        foot.fromPitch = foot.pitch;
        foot.step = foot.begunAt = 0f;
    }

    // ---- Hips, back and head ----

    private void PoseBody(float dt)
    {
        float speed = Speed, run = Running, quick = Mathf.InverseLerp(0.3f, PlayerSettings.Current.walkSpeed, speed), ground = 1f - air, yaw = transform.eulerAngles.y;
        float turning = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        Vector3 own = transform.InverseTransformDirection(pace), pushed = transform.InverseTransformDirection(push);

        // Which leg carries him: -1 = left, 1 = right. Standing he slowly shifts from one to the other.
        float carries = steps[0].planted == steps[1].planted ? 0f : steps[1].planted ? 1f : -1f;
        if (!Walking && ground > 0.9f && steps[0].planted && steps[1].planted) carries = Mathf.Sin(Time.time * 0.55f) * 0.75f * (1f - pose);
        support.Move(carries * ground, Walking ? 15f : 3.2f, 0.7f, dt);
        float breathe = Mathf.Sin(Time.time * 1.7f) * (1f - 0.7f * quick);

        height.Move(-0.006f - 0.05f * quick - 0.03f * run - 0.01f * Mathf.Abs(support.place) * (1f - quick), 17f, 0.42f, dt);
        height.place = Mathf.Clamp(height.place, -0.3f, 0.03f);

        leanAhead.Move(Mathf.Clamp(own.z * 1.15f + pushed.z * 0.55f, -12f, 17f) * lean + 6f * air, 11f, 0.45f, dt);
        leanAside.Move(Mathf.Clamp(pushed.x * 0.45f + Mathf.Clamp(turning, -240f, 240f) * speed * 0.009f, -10f, 10f) * lean, 11f, 0.45f, dt);
        float ahead = (steps[0].ahead - steps[1].ahead) * 0.66f / FootTravel; // the left foot further than the right one
        twist.Move(Mathf.Clamp(ahead, -0.8f, 0.8f) * 20f * loose * ground * quick, 19f, 0.6f, dt);

        // The hips stay halfway between the feet that stand and where he looks.
        float late = 0f;
        int standing = 0;
        for (int i = 0; i < 2; i++)
        {
            if (!steps[i].planted) continue;
            late += Mathf.DeltaAngle(steps[i].yaw, yaw + turn + Outward(i));
            standing++;
        }
        lag = Mathf.Lerp(lag, standing > 0 && ground > 0.5f ? -0.45f * late / standing : 0f, Follow(18f, dt));

        float free = 1f - pose, roll = support.place * Mathf.Lerp(3.5f, 5f, quick) * loose * free;
        Quaternion hipTurn = Quaternion.Euler(leanAhead.place * 0.35f, turn + twist.place + lag, roll - leanAside.place * 0.4f);
        Quaternion backTurn = Quaternion.Euler(leanAhead.place + 0.5f * breathe, turn * 0.25f - twist.place * 1.25f, -leanAside.place - roll * 0.55f);

        // The body hangs below the eyes: the neck keeps its place, and the hips swing under it.
        Vector3 toChest = hipTurn * Vector3.up * m.spine, toNeck = toChest + backTurn * Vector3.up * m.neckHigh;
        float behind = Mathf.Lerp(NeckBehindEyes, NeckLookingDown, LookingDown);
        Vector3 place = new Vector3(support.place * 0.022f * loose - toNeck.x, m.hipHigh + height.place, -behind - toNeck.z);
        if (!Walking) place.x += support.place * 0.02f;

        // Never higher than his legs are long.
        for (int i = 0; i < 2; i++)
        {
            if (!steps[i].planted) continue;
            Vector3 joint = place + hipTurn * new Vector3((i * 2 - 1) * m.hipWide, 0f, 0f), at = transform.InverseTransformPoint(AnkleOf(i));
            float flat = new Vector2(joint.x - at.x, joint.z - at.z).magnitude, reach = m.thigh + m.shin - 0.004f;
            float highest = at.y + Mathf.Sqrt(Mathf.Max(reach * reach - flat * flat, 0.06f));
            if (joint.y > highest) place.y -= joint.y - highest;
        }
        hips.localPosition = place;
        hips.localRotation = hipTurn;
        chest.localRotation = Quaternion.Inverse(hipTurn) * backTurn;
        chest.localScale = new Vector3(1f + 0.006f * breathe, 1f, 1f + 0.018f * breathe);
        float nod = now.pitch;
        head.localRotation = Quaternion.Inverse(backTurn) * Quaternion.Euler(Mathf.Clamp(nod, -50f, 60f) * 0.6f * (1f - 0.6f * pose), 0f, -leanAside.place * 0.3f + HixzFigure.LogoHeadTilt * pose);

        PoseLegs(dt);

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
        hair.localPosition = Vector3.up * (m.hairHigh + hairBounce.place);
        hair.localRotation = Quaternion.Euler(hairTilt.place, 0f, 0f);
        pack.localPosition = new Vector3(0f, m.pack.x + packBounce.place, m.pack.y - 0.25f * Mathf.Abs(packBounce.place));
        pack.localRotation = Quaternion.Euler(packBounce.place * 90f, 0f, packTilt.place);
    }

    private Quaternion FootTurn(int i) => Quaternion.FromToRotation(Vector3.up, steps[i].normal) * Quaternion.Euler(0f, steps[i].yaw, 0f) * Quaternion.Euler(steps[i].pitch, 0f, 0f);

    // The foot rolls over its ball or over its heel, so nothing goes through the ground.
    private Vector3 AnkleOf(int i)
    {
        Quaternion turned = FootTurn(i), flat = turned * Quaternion.Euler(-steps[i].pitch, 0f, 0f);
        Vector3 over = Vector3.forward * (steps[i].pitch > 0f ? m.ball : -m.heel);
        return steps[i].place + flat * over + turned * (Vector3.up * m.ankle - over);
    }

    // The legs reach for the feet, and there is always air between them: the leg that is in the air goes round the other one.
    private void PoseLegs(float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            apart[i] = Mathf.MoveTowards(apart[i], 0f, dt * 0.35f);
            bow[i] = Mathf.MoveTowards(bow[i], 0f, dt * 1.5f);
        }
        for (int round = 0; ; round++)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 ankle = AnkleOf(i) + hips.right * ((i * 2 - 1) * apart[i]);
                Vector3 forward = transform.rotation * Quaternion.Euler(0f, turn * 0.6f + lag * 0.5f + Outward(i) * 0.6f, 0f) * Vector3.forward;
                Vector3 knee = forward + hips.right * ((i * 2 - 1) * bow[i]);
                HixzFigure.Bend(thighs[i], shins[i], m.thigh, m.shin, ankle, Quaternion.FromToRotation(-transform.up, ankle - thighs[i].position) * knee, forward);
                feet[i].rotation = FootTurn(i);
            }
            float missing = m.legGap - BetweenLegs();
            if (missing <= 0f || round >= 20) return;
            bool both = steps[0].planted == steps[1].planted || round >= 6;
            for (int i = 0; i < 2; i++)
            {
                bow[i] = Mathf.Min(bow[i] + missing * 3f, 1f);
                if (both || !steps[i].planted) apart[i] = Mathf.Min(apart[i] + missing * (both ? 0.7f : 1.2f) + 0.002f, 0.4f);
            }
        }
    }

    // The air between the two legs in meters, from halfway the thighs down to the toes. Below 0 they would go through each other.
    public float BetweenLegs()
    {
        float least = float.MaxValue;
        for (int a = 0; a < 3; a++)
        {
            for (int b = 0; b < 3; b++)
            {
                Part(0, a, out Vector3 a0, out Vector3 a1, out float aWide);
                Part(1, b, out Vector3 b0, out Vector3 b1, out float bWide);
                least = Mathf.Min(least, Distance(a0, a1, b0, b1) - aWide - bWide);
            }
        }
        return least;

        void Part(int i, int part, out Vector3 from, out Vector3 to, out float wide)
        {
            Vector3 knee = shins[i].position, ankle = feet[i].position;
            if (part == 0) { from = Vector3.Lerp(thighs[i].position, knee, 0.45f); to = knee; wide = Mathf.Lerp(m.thighWide, m.ankleWide, 0.65f); }
            else if (part == 1) { from = knee; to = ankle; wide = m.ankleWide; }
            else { from = ankle - feet[i].up * (m.ankle - m.footWide); to = from + feet[i].forward * m.ball; wide = m.footWide; }
        }
    }

    // Between two lines with an end.
    private static float Distance(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
    {
        Vector3 u = a1 - a0, v = b1 - b0, w = a0 - b0;
        float a = Vector3.Dot(u, u), b = Vector3.Dot(u, v), c = Vector3.Dot(v, v), d = Vector3.Dot(u, w), e = Vector3.Dot(v, w), wide = a * c - b * b;
        float s = wide > 1e-7f ? Mathf.Clamp01((b * e - c * d) / wide) : 0f, t = Mathf.Clamp01((b * s + e) / c);
        s = Mathf.Clamp01((b * t - d) / a);
        return (w + u * s - v * t).magnitude;
    }

    // ---- Arms ----

    // Wanders slowly between -1 and 1, and never comes back in the same way.
    private static float Wander(float at, int number) => Mathf.Clamp((Mathf.PerlinNoise(at + number * 31.7f, number * 7.3f + at * 0.13f) - 0.5f) * 2.6f, -1f, 1f);

    private void PoseArms(float dt)
    {
        float quick = Mathf.InverseLerp(0.3f, PlayerSettings.Current.walkSpeed, Speed), run = Running, ground = 1f - air, breathe = Mathf.Sin(Time.time * 1.7f - 0.4f);
        Vector3 pushed = transform.InverseTransformDirection(push);
        Quaternion hangs = transform.rotation * Quaternion.Euler(leanAhead.place * 0.3f, (turn * 0.25f - twist.place * 1.25f) * 0.6f, -leanAside.place * 0.5f);
        bool bagOpen = now.bagOpen;

        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1;

            // Every arm has a rhythm, a size and a direction of its own, and they all change slowly. Now and then it almost hangs still.
            int number = i * 10 + 3;
            float wander = armWander;
            float size = 1f + (0.42f * Wander(rhythm * 0.31f, number) + stepSize[i] - 1f) * wander;
            size *= 1f - 0.8f * Mathf.Min(wander, 1f) * Smooth(0.35f, 0.75f, Wander(rhythm * 0.13f, number + 1)) * (1f - 0.7f * run);
            float late = 0.035f + 0.075f * Wander(rhythm * 0.23f, number + 2) * wander;
            // Above 0 = inward, across the front of his body, and below 0 = outward.
            float inward = 9f + (30f * Wander(rhythm * 0.27f, number + 3) + stepAim[i]) * wander;
            if (i == 0 && holding > 0f) inward = Mathf.Min(inward, Mathf.Lerp(inward, 4f, holding)); // not in front of what he holds
            aim[i].Move(Mathf.Clamp(inward, -26f, 38f) * Mathf.Lerp(0.35f, 1f, quick) * (1f - 0.45f * run), 5f, 0.8f, dt);

            // It goes along with the other leg.
            float with = Mathf.Cos((phase + (1 - i) * 0.5f - late) * Mathf.PI * 2f) * quick * ground;
            float goal = with * Mathf.Lerp(23f, Mathf.Lerp(20f, 33f, PlayerMovement.SprintingPart), run) * size * armSwing + 5f * run + 5f * Wander(rhythm * 0.37f, number + 4) * wander * quick;
            goal += 2.2f * Wander(Time.time * 0.21f, number + 5) * wander * (1f - quick) + 1f;
            if (bagOpen) goal = 32f;
            goal += air * 16f;
            float before = swing[i].speed;
            swing[i].speed -= pushed.z * 7f * dt * loose;
            swing[i].Move(goal, 12.5f, 0.55f, dt);

            // The forearm has weight too: it stays behind when the upper arm speeds up, and the hand behind the forearm.
            float bend = Mathf.Lerp(Mathf.Lerp(13f, 24f, quick), 64f, run) + (Mathf.Max(with, 0f) * 20f * size + 9f * Wander(rhythm * 0.41f, number + 6) * wander) * quick + air * 22f;
            if (bagOpen) bend = 74f;
            elbow[i].speed -= (swing[i].speed - before) * 0.5f * loose;
            elbow[i].Move(bend, 10.5f, 0.5f, dt);
            elbow[i].place = Mathf.Clamp(elbow[i].place, 4f, 130f);
            spread[i].Move(7.5f + 1.2f * breathe * (1f - quick) + 3f * Wander(rhythm * 0.29f, number + 7) * wander + Mathf.Max(-aim[i].place, 0f) * 0.25f + air * 34f + 3f * run, 8f, 0.6f, dt);
            wrist[i].Move(Mathf.Clamp(-elbow[i].speed * 0.06f - swing[i].speed * 0.045f, -30f, 30f) * loose, 15f, 0.45f, dt);

            // The swing itself points inward or outward, and the bent forearm turns in a little further.
            Quaternion plane = Quaternion.Euler(0f, -side * aim[i].place, 0f), turnsIn = Quaternion.Euler(0f, -side * (Mathf.Lerp(10f, 2f, run) + 0.5f * aim[i].place), 0f);
            forearms[i].localRotation = Quaternion.Euler(-elbow[i].place, 0f, 0f);
            hands[i].localRotation = Quaternion.Euler(wrist[i].place - 6f, 0f, -side * 4f);
            clear[i] = Mathf.MoveTowards(clear[i], 0f, dt * 40f);
            for (int round = 0; ; round++)
            {
                arms[i].rotation = hangs * plane * Quaternion.Euler(-swing[i].place, 0f, side * (spread[i].place + clear[i])) * turnsIn;
                if (round >= 12 || !InBody(i)) break;
                clear[i] += 2f; // round his body and not through it
            }
        }

        if (pose > 0f) LogoPose(Mathf.SmoothStep(0f, 1f, pose));

        bool holds = HoldItem(dt);

        // Never in the way: of the hand above the eyes, or of the view ahead. The arm that holds something is always there.
        bool show = !who.IsSeenFromInside || !bagOpen && pose < 0.02f && now.pitch > 42f;
        shown.Follow(show, show || holds || reaching > 0f && !bagOpen);
    }

    // ---- What he holds ----

    private const float InPalm = 0.045f;                    // from the wrist to the middle of the hand
    private const float ShoulderGives = 0.05f;              // meters that the shoulder comes along when the arm is too short
    private const float LetsGo = 0.28f, ThrowSeconds = 0.3f;
    private const float MostCurled = 1.95f;                 // radians

    // The right arm goes to the item in hand, and the end of it closes around it. ItemHand says where the item is, and
    // the item goes nowhere the arm can't follow. Returns true while there is something in the hand.
    private bool HoldItem(float dt)
    {
        arms[1].localPosition = shoulderAt;
        shown.curl[1] = Vector3.zero;
        if (inHand == null) return false;
        if (inHand.Item != null)
        {
            Vector3 hanging = hands[1].position - hands[1].up * InPalm;
            if (reaching < 1f) elbowWay = (forearms[1].position - (arms[1].position + hands[1].position) * 0.5f).normalized;
            HeldShape.Player me = new HeldShape.Player { bodyTop = head.position, bodyBottom = hips.position, bodyWide = m.bodyDeep + 0.03f, legs = Legs() };
            inHand.Walk = new HikingPole.Walk
            {
                feet = transform.position, velocity = pace, faces = transform.rotation, phase = phase, stride = PlayerMovement.StrideAt(Speed),
                running = Running, walking = Walking && OnFeet, onFeet = OnFeet,
            };
            if (inHand.Place(arms[1], hanging, m.upperArm + m.forearm + 0.02f, me, m.armWide, dt, out ItemHand.Grasp grasp))
            {
                Hold(grasp, dt);
                for (int i = 0; i < 3; i++) held[i] = Quaternion.Inverse(transform.rotation) * Joint(i).rotation;
                reaching = 1f;
                thrown = 0f;
                return true;
            }
        }
        else if (reaching == 1f && inHand.JustThrown) thrown = 1f;

        // Back to how it was hanging. After a throw it goes on in that direction first.
        if (reaching <= 0f) return false;
        if (thrown > 0f)
        {
            thrown = Mathf.Max(0f, thrown - dt / ThrowSeconds);
            Vector3 way = who.Eyes.forward * 0.9f - transform.up * 0.25f - transform.right * 0.12f;
            Quaternion ahead = HixzFigure.PointDown(way, transform.up);
            for (int i = 0; i < 3; i++) held[i] = Quaternion.Slerp(held[i], Quaternion.Inverse(transform.rotation) * ahead, Follow(thrown > 0.35f ? 22f : 5f, dt));
        }
        else reaching = Mathf.Max(0f, reaching - dt / LetsGo);
        float still = Mathf.SmoothStep(0f, 1f, reaching);
        for (int i = 0; i < 3; i++) Joint(i).rotation = Quaternion.Slerp(Joint(i).rotation, transform.rotation * held[i], still);
        return false;

        Transform Joint(int i) => i == 0 ? arms[1] : i == 1 ? forearms[1] : hands[1];
    }

    private readonly HeldShape.Leg[] legs = new HeldShape.Leg[8];

    // Where his legs are now, for what he holds.
    private HeldShape.Leg[] Legs()
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 hip = thighs[i].position, knee = shins[i].position, ankle = feet[i].position, middle = Vector3.Lerp(hip, knee, 0.5f), sole = ankle - feet[i].up * (m.ankle - m.footWide);
            legs[i * 4] = new HeldShape.Leg { from = hip, to = middle, wide = m.thighWide };
            legs[i * 4 + 1] = new HeldShape.Leg { from = middle, to = knee, wide = Mathf.Lerp(m.thighWide, m.ankleWide, 0.5f) };
            legs[i * 4 + 2] = new HeldShape.Leg { from = knee, to = ankle, wide = m.ankleWide };
            legs[i * 4 + 3] = new HeldShape.Leg { from = sole - feet[i].forward * m.heel, to = sole + feet[i].forward * m.ball, wide = m.footWide };
        }
        return legs;
    }

    private void Hold(in ItemHand.Grasp grasp, float dt)
    {
        Vector3 along = grasp.along, right = transform.right, up = transform.up, ahead = transform.forward;
        Vector3 palm = grasp.palm.sqrMagnitude > 0.01f ? grasp.palm : right - ahead * 0.35f - up * 0.2f;
        palm = Vector3.ProjectOnPlane(palm, along).normalized;
        if (palm.sqrMagnitude < 0.5f) palm = Vector3.ProjectOnPlane(-up, along).normalized;
        float around = grasp.thickness + m.armWide * 0.92f;
        Vector3 middle = grasp.at + palm * around, elbow = arms[1].position, hint = (right * 0.6f - up * 0.8f - ahead * 0.3f).normalized;
        elbowWay = Vector3.Slerp(elbowWay, hint, Follow(9f, dt)).normalized;

        Vector3 across = Vector3.Cross(along, palm).normalized, hand = across, wrist = middle;
        for (int round = 0; round < 3; round++)
        {
            // The hand lies across the item, but turns along with the forearm a little.
            Vector3 comes = (middle - elbow).normalized;
            if (Vector3.Dot(across, comes) < 0f) across = -across;
            hand = (across * 0.6f + Vector3.ProjectOnPlane(comes, palm) * 0.4f).normalized;
            wrist = middle - hand * InPalm;

            arms[1].localPosition = shoulderAt;
            float longest = m.upperArm + m.forearm - 0.012f;
            Vector3 far = wrist - arms[1].position;
            if (far.magnitude > longest) arms[1].position += far.normalized * Mathf.Min(far.magnitude - longest, ShoulderGives);
            HixzFigure.Bend(arms[1], forearms[1], m.upperArm, m.forearm, wrist, elbowWay, ahead);
            elbow = forearms[1].position;
        }
        // The elbow goes outward until the arm is clear of his body and the backpack.
        for (int k = 1; k <= 9 && InBody(1); k++)
        {
            Vector3 aside = Quaternion.AngleAxis(12f * k, (wrist - arms[1].position).normalized) * elbowWay, other = Quaternion.AngleAxis(-12f * k, (wrist - arms[1].position).normalized) * elbowWay;
            HixzFigure.Bend(arms[1], forearms[1], m.upperArm, m.forearm, wrist, Vector3.Dot(aside, right) > Vector3.Dot(other, right) ? aside : other, ahead);
        }
        hands[1].rotation = HixzFigure.PointDown(hand, -palm);
        shown.curl[1] = Vector3.Cross(hand, -palm).normalized * Mathf.Min((m.hand + m.armWide - 0.03f) / around, MostCurled);

        // What the arm really can't reach comes to the hand.
        Vector3 left = hands[1].position - wrist;
        if (left.sqrMagnitude > 1e-8f) inHand.Nudge(left);
    }

    // Is a part of this arm inside his chest, his belly or the backpack?
    private bool InBody(int i)
    {
        Vector3 bend = chest.InverseTransformPoint(forearms[i].position), end = chest.InverseTransformPoint(hands[i].position);
        Vector3 tip = chest.InverseTransformPoint(hands[i].position - hands[i].up * m.hand);
        for (int k = 0; k < 6; k++)
        {
            Vector3 p = k < 3 ? Vector3.Lerp(bend, end, k / 3f) : Vector3.Lerp(end, tip, (k - 3) / 2f);
            float wide = m.bodyWide + m.armWide + 0.012f, deep = m.bodyDeep + m.armWide + 0.012f;
            if (p.x * p.x / (wide * wide) + p.z * p.z / (deep * deep) < 1f) return true;
            if (pack.gameObject.activeSelf && p.z < m.pack.y + 0.12f && Mathf.Abs(p.x) < 0.155f + m.armWide) return true;
        }
        return false;
    }

    // One hand on the hip and the other above the eyes, looking out over the land.
    private void LogoPose(float amount)
    {
        // As the player sees his own shadow, it is the right arm that is raised.
        Vector3 ground = hips.localPosition - Vector3.up * m.hipHigh;
        for (int i = 0; i < 2; i++)
        {
            HixzFigure.Logo(1, i == 0, out Vector3 bend, out Vector3 end, out Vector3 tip);
            // For arms of another length the shoulder is where the pose begins.
            Vector3 from = arms[i].position, at = transform.TransformPoint(ground + bend);
            Quaternion lower = forearms[i].rotation, last = hands[i].rotation;
            arms[i].rotation = Quaternion.Slerp(arms[i].rotation, HixzFigure.PointDown(at - from, transform.forward), amount);
            forearms[i].rotation = Quaternion.Slerp(lower, HixzFigure.PointDown(transform.TransformVector(end - bend), transform.forward), amount);
            hands[i].rotation = Quaternion.Slerp(last, HixzFigure.PointDown(transform.TransformVector(tip - end), transform.forward), amount);
        }
    }
}
