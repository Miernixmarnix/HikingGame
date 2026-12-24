using System.Collections;
using UnityEngine;

// One squirrel. It waits in the hollow of its oak, looks out, climbs around the trunk, searches for
// food in the grass and goes home again. It runs in short bursts and stands still in between. When
// the player comes close, or when it gets dark, it hurries back into the hollow. It is only ever
// switched on or off deep inside the hollow, where nobody can see it.
public class Squirrel : MonoBehaviour
{
    [Header("Parts of the model")]
    public Transform visual;
    public Transform body, head, tail, tailTip, frontLeft, frontRight, backLeft, backRight;

    private const float ClimbSpeed = 0.7f, FleeSpeed = 2f;       // times the normal speed
    private const float StepLength = 0.36f;                      // meters per hop, at size 1
    private const float LowestClimb = 0.3f;                      // meters above the ground
    private static readonly Vector3 Den = new Vector3(0f, 1.25f, 0.76f), Threshold = new Vector3(0f, 1.9f, 0.9f), Edge = new Vector3(0f, 1.92f, 1.14f);

    private enum Rest { Stand, Look, Nibble }

    public bool IsHome { get; private set; } = true;
    public bool InDoorway { get; private set; }
    public bool Fleeing { get; private set; }
    public bool OnTrunk { get; private set; }

    private Squirrels all;
    private OakTrunk trunk;
    private Renderer[] renderers;
    private Vector3 up = Vector3.up, forward = Vector3.forward;
    private float angle, height;                                 // on the trunk
    private float timeOutside;
    private int groundMask, solidMask, number;

    // What LateUpdate shows.
    private Rest rest;
    private Vector3 lastPosition;
    private float gait, phase, sit, nibble, lookSide, lookGoal, nextLook, flick, nextFlick, seed;

    private float Speed => all.speed * (Fleeing ? FleeSpeed : 1f);
    private bool MustGoHome => Fleeing || !all.IsDay || timeOutside <= 0f;
    private float PlayerDistance => Vector3.Distance(all.Player.position, transform.position);

    public void Live(Squirrels owner, OakTrunk oak, int index)
    {
        all = owner;
        trunk = oak;
        number = index;
        seed = Random.value * 100f;
        groundMask = LayerMask.GetMask("Ground");
        solidMask = Physics.DefaultRaycastLayers & ~groundMask;
        renderers = GetComponentsInChildren<Renderer>();
        transform.localScale = Vector3.one * all.size;
        Show(false);
        StartCoroutine(Days());
    }

    private void Show(bool on)
    {
        IsHome = !on;
        foreach (Renderer part in renderers) part.enabled = on;
    }

    // ------------------------------------------------------------------
    // What it does all day
    // ------------------------------------------------------------------
    private IEnumerator Days()
    {
        yield return new WaitForSeconds(Random.Range(1f, 5f) + number * 6f);
        while (true)
        {
            while (!all.IsDay || Vector3.Distance(all.Player.position, trunk.ToWorld(OakTrunk.Hole)) < all.fleeDistance * 1.5f || SomeoneInDoorway()) yield return new WaitForSeconds(Random.Range(0.5f, 1.5f));
            yield return ComeOut();
            if (IsHome)
            {
                yield return new WaitForSeconds(Random.Range(3f, 7f));
                continue;
            }

            timeOutside = Random.Range(35f, 80f);
            while (!MustGoHome)
            {
                if (OnTrunk && Random.value < 0.45f) yield return ClimbAround();
                else yield return SearchForFood();
                yield return Pause(Rest.Stand, 0.2f);
            }
            yield return GoHome();
            yield return new WaitForSeconds(Random.Range(6f, 20f));
        }
    }

    // Up from the den, a careful look outside, and then onto the bark. Back in if someone is there.
    private IEnumerator ComeOut()
    {
        InDoorway = true;
        Fleeing = false;
        Place(trunk.ToWorld(Den), trunk.WayToWorld(Vector3.back), trunk.WayToWorld(Vector3.up));
        lastPosition = transform.position;
        Show(true);
        yield return Slide(Threshold, Vector3.up, Vector3.forward, 0.55f);
        yield return Pause(Rest.Stand, Random.Range(1.2f, 3f));
        if (Fleeing || !all.IsDay)
        {
            yield return Slide(Den, Vector3.forward, Vector3.down, 0.3f);
            Show(false);
            InDoorway = false;
            yield break;
        }
        yield return Slide(Edge, Vector3.up, Vector3.forward, 0.2f);
        int side = Random.Range(0, 3);
        (angle, height) = Doors[side];
        Vector3 place = trunk.PointAt(angle, height, out Vector3 normal);
        Vector3 way = side == 0 ? trunk.WayToWorld(Vector3.down) : Vector3.Cross(normal, trunk.WayToWorld(Vector3.up)) * (side == 1 ? 1f : -1f);
        yield return Leap(place, normal, way, 0.24f, 0.05f);
        OnTrunk = true;
        InDoorway = false;
    }

    // Places on the bark right beside the hollow: below, right, left and above.
    private static readonly (float angle, float height)[] Doors = { (0f, 1.55f), (-0.5f, 2.05f), (0.5f, 2.05f), (0f, 2.62f) };

    private IEnumerator GoHome()
    {
        if (!OnTrunk)
        {
            angle = trunk.AngleOf(transform.position);
            if (Foot(angle, out Vector3 foot, out float start))
            {
                yield return Run(foot);
                yield return JumpOnTrunk(start);
            }
            else yield return JumpOnTrunk(0.6f);
        }
        (float angle, float height) door = Doors[0];
        float best = float.MaxValue;
        foreach (var d in Doors)
        {
            float far = Mathf.Abs(OakTrunk.Turn(angle, d.angle)) * 1.2f + Mathf.Abs(height - d.height) + (OakTrunk.CrossesHole(angle, height, d.angle, d.height) ? 5f : 0f);
            if (far < best) (best, door) = (far, d);
        }
        yield return Climb(door.angle, door.height);
        while (SomeoneInDoorway()) yield return null;
        InDoorway = true;
        yield return Leap(trunk.ToWorld(Edge), trunk.WayToWorld(Vector3.up), trunk.WayToWorld(Vector3.back), 0.2f, 0.04f);
        OnTrunk = false;
        yield return Slide(Threshold, Vector3.up, Vector3.back, 0.14f);
        yield return Slide(Den, Vector3.forward, Vector3.down, 0.3f);
        Show(false);
        InDoorway = false;
        Fleeing = false;
    }

    private bool SomeoneInDoorway()
    {
        foreach (Squirrel other in all.all) if (other != this && other.trunk == trunk && other.InDoorway) return true;
        return false;
    }

    private IEnumerator ClimbAround()
    {
        for (int tries = 0; tries < 12; tries++)
        {
            float a = angle + Random.Range(-1.5f, 1.5f), h = Random.Range(0.9f, OakTrunk.Top);
            if (Mathf.Abs(OakTrunk.Turn(angle, a)) + Mathf.Abs(h - height) < 0.6f || OakTrunk.CrossesHole(angle, height, a, h) || h < FootHeight(a) + 0.3f) continue;
            yield return Climb(a, h);
            yield return Pause(Rest.Stand, Random.Range(0.8f, 3f));
            yield break;
        }
        yield return Pause(Rest.Stand, 0.5f);
    }

    private IEnumerator SearchForFood()
    {
        if (OnTrunk)
        {
            float side = angle;
            for (int tries = 0; tries < 10; tries++)
            {
                side = angle + Random.Range(-0.9f, 0.9f);
                if (!OakTrunk.CrossesHole(angle, height, side, 0.8f)) break;
                if (tries == 9) { yield return ClimbAround(); yield break; }
            }
            if (!Foot(side, out Vector3 foot, out float start)) { yield return ClimbAround(); yield break; }
            yield return Climb(side, start);
            if (MustGoHome) yield break;
            OnTrunk = false;
            Vector3 away = Vector3.ProjectOnPlane(foot - transform.position, Vector3.up).normalized;
            Vector3 landing = foot + away * 0.15f;
            if (Ground(landing, out RaycastHit hit)) yield return Leap(hit.point, hit.normal, away, 0.22f, 0.05f);
        }
        for (int tries = 0; tries < 14 && !MustGoHome; tries++)
        {
            if (!FreeSpot(out Vector3 spot)) continue;
            yield return Run(spot);
            if (Fleeing) yield break;
            yield return Pause(Random.value < 0.6f ? Rest.Nibble : Rest.Look, Random.Range(1.4f, 4.5f));
            if (Random.value < 0.4f) yield return Pause(Rest.Look, Random.Range(0.8f, 2f));
            break;
        }
        if (Random.value > 0.25f || MustGoHome) yield break;

        // Up the tree again for a while.
        float at = trunk.AngleOf(transform.position);
        if (!Foot(at, out Vector3 base_, out float begin)) yield break;
        yield return Run(base_);
        angle = trunk.AngleOf(transform.position);
        yield return JumpOnTrunk(begin);
        yield return ClimbAround();
    }

    // ------------------------------------------------------------------
    // Moving
    // ------------------------------------------------------------------
    private IEnumerator Climb(float toAngle, float toHeight)
    {
        float burst = Random.Range(0.35f, 0.9f);
        bool home = MustGoHome;
        while (true)
        {
            Watch();
            if (MustGoHome && !home) yield break;
            float side = OakTrunk.Turn(angle, toAngle) * Mathf.Max(trunk.Radius(angle, height), 0.5f), rise = toHeight - height;
            float left = Mathf.Sqrt(side * side + rise * rise), step = Speed * ClimbSpeed * Time.deltaTime;
            if (left <= Mathf.Max(step, 0.01f)) break;
            angle += side / left * step / trunk.Radius(angle, height);
            height += rise / left * step;
            Vector3 place = trunk.PointAt(angle, height, out Vector3 normal);
            Vector3 way = trunk.WayToWorld(new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)) * side + Vector3.up * rise);
            Place(place, normal, way);
            burst -= Time.deltaTime;
            if (burst <= 0f && left > 0.4f && !MustGoHome)
            {
                yield return Pause(Rest.Stand, Random.Range(0.25f, 1.1f));
                burst = Random.Range(0.35f, 0.9f);
            }
            yield return null;
        }
    }

    private IEnumerator Run(Vector3 to)
    {
        float burst = Random.Range(0.4f, 1f), patience = 8f;
        bool home = MustGoHome;
        while (patience > 0f)
        {
            Watch();
            if (MustGoHome && !home) yield break; // GoHome finds the way from here
            Vector3 way = Vector3.ProjectOnPlane(to - transform.position, Vector3.up);
            float step = Speed * Time.deltaTime;
            if (way.magnitude <= Mathf.Max(step, 0.02f)) yield break;
            Vector3 next = transform.position + way.normalized * step;
            if (!Ground(next, out RaycastHit hit)) yield break;
            Place(hit.point, hit.normal, way);
            burst -= Time.deltaTime;
            patience -= Time.deltaTime;
            if (burst <= 0f && way.magnitude > 0.7f && !MustGoHome)
            {
                yield return Pause(Random.value < 0.3f ? Rest.Look : Rest.Stand, Random.Range(0.2f, 1f));
                burst = Random.Range(0.4f, 1f);
            }
            yield return null;
        }
    }

    private IEnumerator JumpOnTrunk(float start)
    {
        height = start;
        Vector3 place = trunk.PointAt(angle, height, out Vector3 normal);
        yield return Leap(place, normal, trunk.WayToWorld(Vector3.up), 0.2f, 0.06f);
        OnTrunk = true;
    }

    // A jump from one surface to another, turning on the way.
    private IEnumerator Leap(Vector3 to, Vector3 toUp, Vector3 toForward, float seconds, float arc)
    {
        Vector3 from = transform.position, bow = (up + toUp).normalized * arc;
        Quaternion start = transform.rotation, end = Quaternion.LookRotation(toForward, toUp);
        if (Fleeing) seconds *= 0.75f;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(t + Time.deltaTime / seconds, 1f);
            transform.SetPositionAndRotation(Vector3.Lerp(from, to, t) + bow * (4f * t * (1f - t)), Quaternion.Slerp(start, end, t));
            yield return null;
        }
        (up, forward) = (toUp, toForward);
    }

    // The same in the hollow, with places given in the model of the tree.
    private IEnumerator Slide(Vector3 to, Vector3 toUp, Vector3 toForward, float seconds) => Leap(trunk.ToWorld(to), trunk.WayToWorld(toUp), trunk.WayToWorld(toForward), seconds, 0f);

    private IEnumerator Pause(Rest kind, float seconds)
    {
        rest = kind;
        while (seconds > 0f)
        {
            Watch();
            if (Fleeing || (!all.IsDay && !IsHome)) break;
            seconds -= Time.deltaTime;
            yield return null;
        }
        rest = Rest.Stand;
    }

    private void Watch()
    {
        timeOutside -= Time.deltaTime;
        if (PlayerDistance < all.fleeDistance) Fleeing = true;
    }

    private void Place(Vector3 position, Vector3 toUp, Vector3 toForward)
    {
        float smooth = 1f - Mathf.Exp(-14f * Time.deltaTime);
        up = IsHome ? toUp : Vector3.Slerp(up, toUp, smooth).normalized;
        if (toForward.sqrMagnitude > 1e-6f) forward = toForward.normalized;
        Vector3 flat = Vector3.ProjectOnPlane(forward, up);
        if (flat.sqrMagnitude < 1e-6f) return;
        Quaternion turn = Quaternion.LookRotation(flat, up);
        transform.SetPositionAndRotation(position, IsHome ? turn : Quaternion.Slerp(transform.rotation, turn, smooth));
    }

    // ------------------------------------------------------------------
    // The ground around the tree
    // ------------------------------------------------------------------
    private bool Ground(Vector3 near, out RaycastHit hit) => Physics.Raycast(near + Vector3.up * 2f, Vector3.down, out hit, 5f, groundMask, QueryTriggerInteraction.Ignore);

    // How high the ground lies against the trunk on this side.
    private float FootHeight(float side) => Foot(side, out _, out float start) ? start - LowestClimb : 0f;

    private bool Foot(float side, out Vector3 place, out float start)
    {
        place = default;
        start = 0.6f;
        float low = 0f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 beside = trunk.ToWorld(OakTrunk.Outward(side) * (trunk.Radius(side, low) + 0.3f) + Vector3.up * low);
            if (!Ground(beside, out RaycastHit hit)) return false;
            place = hit.point;
            low = trunk.ToModel(hit.point).y;
        }
        start = Mathf.Clamp(low + LowestClimb, 0.15f, 1.6f);
        return true;
    }

    // Somewhere near that it can reach, and from where it can run straight to the trunk.
    private bool FreeSpot(out Vector3 spot)
    {
        spot = default;
        float side = trunk.AngleOf(transform.position) + Random.Range(-0.8f, 0.8f);
        Vector3 wish = trunk.ToWorld(OakTrunk.Outward(side) * Random.Range(3.2f, all.range));
        wish.y = transform.position.y;
        if (!Ground(wish, out RaycastHit hit) || hit.normal.y < 0.8f || (hit.point - transform.position).magnitude < 0.8f) return false;
        if (Vector3.Distance(hit.point, all.Player.position) < all.fleeDistance * 1.2f) return false;
        foreach (Squirrel other in all.all) if (other != this && (other.transform.position - hit.point).sqrMagnitude < 0.6f) return false;
        spot = hit.point;
        Vector3 lift = Vector3.up * 0.2f;
        if (Physics.CheckSphere(spot + Vector3.up * 0.3f, 0.22f, solidMask, QueryTriggerInteraction.Ignore)) return false;
        return Foot(side, out Vector3 foot, out _) && !Physics.Linecast(transform.position + lift, spot + lift, solidMask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(spot + lift, foot + lift, solidMask, QueryTriggerInteraction.Ignore);
    }

    // ------------------------------------------------------------------
    // How it looks
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (IsHome || dt <= 0f) return;
        float moved = (transform.position - lastPosition).magnitude;
        lastPosition = transform.position;
        gait = Mathf.MoveTowards(gait, moved / dt > 0.15f ? 1f : 0f, dt * 8f);
        phase += moved / (StepLength * all.size) * Mathf.PI * 2f;
        bool still = gait < 0.4f;
        bool flat = up.y > 0.8f && !InDoorway;
        sit = Mathf.MoveTowards(sit, still && flat && rest == Rest.Look ? 1f : 0f, dt * 5f);
        nibble = Mathf.MoveTowards(nibble, still && flat && rest == Rest.Nibble ? 1f : 0f, dt * 5f);

        nextLook -= dt;
        if (nextLook <= 0f)
        {
            lookGoal = still ? Random.Range(-60f, 60f) : 0f;
            nextLook = Random.Range(0.35f, 1.2f);
        }
        lookSide = Mathf.MoveTowards(lookSide, still && nibble < 0.5f ? lookGoal : 0f, dt * 420f);

        nextFlick -= dt;
        if (nextFlick <= 0f)
        {
            flick = 0.5f;
            nextFlick = Random.Range(1f, 4.5f);
        }
        flick = Mathf.Max(flick - dt, 0f);

        float swing = Mathf.Sin(phase) * gait, bounce = Mathf.Abs(Mathf.Sin(phase * 0.5f)) * gait;
        float chew = nibble * Mathf.Sin(Time.time * 19f + seed), tremble = Mathf.Sin(flick * 38f) * flick * 2f;
        float breath = Mathf.Sin(Time.time * 6f + seed);
        visual.localPosition = Vector3.up * (bounce * (OnTrunk ? 0.02f : 0.055f));
        body.localRotation = Quaternion.Euler(-54f * sit + 9f * nibble + 13f * Mathf.Cos(phase) * gait + breath * 0.8f, 0f, 0f);
        head.localRotation = Quaternion.Euler(44f * sit + 24f * nibble - 10f * Mathf.Cos(phase) * gait - (still && !flat ? 24f : 0f) + chew * 4f, lookSide, 0f);
        frontLeft.localRotation = Quaternion.Euler(-48f * sit - 42f * nibble - 48f * swing + chew * 9f, 0f, -8f * nibble);
        frontRight.localRotation = Quaternion.Euler(-48f * sit - 42f * nibble - 40f * swing - chew * 9f, 0f, 8f * nibble);
        backLeft.localRotation = Quaternion.Euler(44f * swing, 0f, 0f);
        backRight.localRotation = Quaternion.Euler(38f * swing, 0f, 0f);
        // Straight behind while running and in the hollow, curled up over the back while sitting.
        float raised = InDoorway ? 0f : Mathf.Lerp(OnTrunk ? 14f : 42f, 12f, gait) + 42f * Mathf.Max(sit, nibble * 0.8f);
        tail.localRotation = Quaternion.Euler(raised + tremble * 26f - 8f * swing, tremble * 14f, 0f);
        tailTip.localRotation = Quaternion.Euler((InDoorway ? 0f : 24f - 52f * sit) + tremble * 34f - 10f * swing, 0f, 0f);
    }
}
