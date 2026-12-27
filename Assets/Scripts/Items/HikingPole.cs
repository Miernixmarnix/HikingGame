using UnityEngine;

// On an item that the player leans on while walking, like the hiking stick. The tip lands on the ground ahead of him and next
// to his lane, together with his left foot, and stays on that spot while he walks past. Then it swings to the next one. When he
// stands still it rests on the ground beside him. Jogging, jumping, throwing and walking backward he only carries it.
//
// ItemHolder asks where it is every frame, with the steps of PlayerBody. All settings are here, on the prefab of the item.
[RequireComponent(typeof(ItemGrip))]
public class HikingPole : MonoBehaviour
{
    // How the player moves at this moment. PlayerBody fills it in.
    public struct Walk
    {
        public Vector3 feet, velocity;  // in the world
        public Quaternion faces;
        public float phase, stride;     // 0 to 1 for two steps, 0 = the left foot lands. Stride = the meters of those two steps
        public float running;           // 0 = walking, 1 = as fast as he can
        public bool walking, onFeet;
    }

    [Header("Walking with it")]
    [Tooltip("Off = he only carries it.")]
    public bool leansOnIt = true;
    [Tooltip("Meters from the middle of the player to where the tip lands beside him. His legs need about 0.25.")]
    [Range(0.25f, 0.7f)] public float outward = 0.44f;
    [Tooltip("The same for his hand.")]
    [Range(0.2f, 0.5f)] public float handOutward = 0.35f;
    [Tooltip("How far his hand swings to the front and to the back, in meters.")]
    [Range(0f, 0.2f)] public float handSwing = 0.07f;
    [Tooltip("Part of the two steps that the tip stands on the ground.")]
    [Range(0.2f, 0.6f)] public float planted = 0.42f;
    [Tooltip("How high the tip is lifted on its way to the next place, in meters.")]
    [Range(0.02f, 0.3f)] public float lift = 0.07f;
    [Tooltip("How much the hand gives when the tip lands, in meters. 0 = not at all.")]
    [Range(0f, 0.05f)] public float landing = 0.012f;

    [Header("Carrying it")]
    [Tooltip("The hand holds it this much lower then, in meters, so the tip stays off the ground.")]
    [Range(0f, 0.4f)] public float carriedLower = 0.14f;
    [Tooltip("How far it moves along with the arm while he jogs, in meters.")]
    [Range(0f, 0.1f)] public float jogSwing = 0.035f;

    [Header("Sound of the tip on the ground")]
    public bool tapSound = true;
    [Range(0f, 1f)] public float tapVolume = 0.2f;
    [Tooltip("On sand, gravel and grass.")]
    public AudioClip[] softTaps;
    [Tooltip("On rock.")]
    public AudioClip[] hardTaps;

    private const float HandAhead = 0.23f;              // from the eyes, as his shoulders are behind them
    private const float LowestHand = 0.72f, HighestHand = 1.2f; // above his feet
    private const float MostLower = 0.3f, MostHigher = 0.1f;    // how far the hand goes along the stick on a slope
    private const float FastestHand = 1.8f;             // meters per second, as seen from him
    private const float RestAhead = 0.3f, RestSeconds = 0.32f;
    private const float Calm = 5f;                      // how quickly he begins to lean on it, and to carry it

    private ItemGrip grip;
    private AudioSource source;
    private AudioClip lastTap;
    private Vector3 tip;                // on the ground, in the world
    private Vector3 swingFrom, swingAt; // as seen from the player
    private bool stands;                // the tip is on the ground now
    private bool timed;                 // a swing to rest beside him, not one of walking
    private float begun, swung;         // where in the two steps the swing began, and how far it is
    private Vector3 goal;               // where it is going to land, as seen from him
    private Vector3 handNow;            // the same for the hand
    private bool follows;
    private float slide, slideTo, shown;
    private float carried = 1f, phaseBefore, blocked, gives;

    // 0 = he leans on it, 1 = he only carries it.
    public float Carried => carried;
    public bool IsPlanted => stands && carried <= 0f;
    public Vector3 Tip => tip;

    private void Awake()
    {
        grip = GetComponent<ItemGrip>();
        source = GetComponent<AudioSource>();
    }

    // Just taken in hand.
    public void Begin()
    {
        carried = 1f;
        stands = false;
        timed = true;
        swung = 0f;
        follows = false;
        shown = slide = -carriedLower;
        swingFrom = swingAt = new Vector3(outward, 0.15f, 0.1f);
    }

    // Something solid pushed it away from where it stood.
    public void Bumped() => blocked = 0.35f;

    // How far along the stick the hand is from its normal place, in meters. Below 0 = lower.
    public float Slide => Mathf.Lerp(shown, -carriedLower, Mathf.SmoothStep(0f, 1f, carried));

    // Where the hand and the item are. 'hand' and 'turn' come in as how it is carried.
    public void Move(in Walk walk, bool free, float size, Vector3 shoulder, float reach, Transform player, float dt, ref Vector3 hand, ref Quaternion turn)
    {
        Quaternion back = Quaternion.Inverse(walk.faces);
        Vector3 own = back * walk.velocity;
        own.y = 0f;
        float speed = own.magnitude;
        blocked = Mathf.Max(0f, blocked - dt);
        // Forward, or standing still. To the side and backward it would only be in the way.
        bool leans = leansOnIt && free && blocked <= 0f && walk.onFeet && walk.running < 0.3f && (speed < 0.35f || own.z > speed * 0.75f);
        carried = Mathf.MoveTowards(carried, leans ? 0f : 1f, dt * Calm * (free ? 1f : 1.6f));

        // Jogging, it moves along with the arm a little.
        float along = Mathf.Cos(walk.phase * Mathf.PI * 2f);
        if (walk.walking && walk.onFeet) hand += walk.faces * new Vector3(0f, 0.4f * Mathf.Abs(along) - 0.2f, along) * (jogSwing * Mathf.InverseLerp(0.3f, 3f, speed));

        if (carried >= 1f)
        {
            // Wherever it is carried, that is where it swings to the ground from.
            stands = follows = false;
            timed = !walk.walking;
            begun = walk.phase;
            swung = 0f;
            shown = slide = -carriedLower;
            swingFrom = back * (hand - turn * Vector3.up * Length(size, slide) - walk.feet);
            swingAt = swingFrom;
            phaseBefore = walk.phase;
            return;
        }

        float handAhead = HandAhead + (walk.walking ? handSwing * along : 0f);
        Swing(walk, back, size, handAhead, speed, player, dt);

        Vector3 end = stands ? back * (tip - walk.feet) : swingAt;
        Vector3 at = Hold(end, handAhead, Length(size, slide));
        // An arm is only so long: closer to the body then, with the tip where it is.
        Vector3 from = back * (shoulder - walk.feet);
        if ((at - from).sqrMagnitude > reach * reach)
        {
            float near = handAhead - 0.35f, far = handAhead;
            for (int i = 0; i < 12; i++)
            {
                float middle = (near + far) * 0.5f;
                if ((Hold(end, middle, Length(size, slide)) - from).sqrMagnitude > reach * reach) far = middle;
                else near = middle;
            }
            at = Hold(end, near, Length(size, slide));
        }
        gives = Mathf.MoveTowards(gives, 0f, dt * landing * 6f);

        // When he steps up onto something, the hand doesn't jump: it glides along the stick, and the tip stays where it is.
        handNow = follows ? Vector3.MoveTowards(handNow, at, dt * FastestHand) : at;
        follows = true;
        at = handNow;
        shown = Mathf.Clamp((at - end).magnitude - Length(size, 0f), -MostLower - 0.1f, MostHigher + 0.12f);

        float amount = 1f - Mathf.SmoothStep(0f, 1f, carried);
        Quaternion leansTo = Quaternion.FromToRotation(Vector3.up, at - end);
        hand = Vector3.Lerp(hand, walk.feet + walk.faces * at, amount);
        turn = Quaternion.Slerp(turn, walk.faces * leansTo, amount);
        phaseBefore = walk.phase;
    }

    private float Length(float size, float slid) => (grip.grip.y - grip.from.y + grip.radius) * size + slid;

    // The hand above the tip, as high as the stick is long.
    private Vector3 Hold(Vector3 end, float ahead, float length)
    {
        float x = handOutward - end.x, z = ahead - end.z, flat = Mathf.Min(x * x + z * z, length * length * 0.75f);
        return new Vector3(handOutward, end.y + Mathf.Sqrt(length * length - flat) - gives, ahead);
    }

    // ---- The tip ----

    private void Swing(in Walk walk, Quaternion back, float size, float handAhead, float speed, Transform player, float dt)
    {
        if (stands)
        {
            Vector3 at = back * (tip - walk.feet);
            float high = Hold(at, handAhead, Length(size, slide)).y, far = new Vector2(at.x - handOutward, at.z - handAhead).magnitude;
            bool wrong = at.x < outward - 0.1f || at.x > outward + 0.35f || far > 0.68f || high < LowestHand - 0.08f || high > HighestHand + 0.12f;
            bool goesOn = walk.walking ? walk.phase >= planted && walk.phase < 0.9f : Mathf.Abs(at.z - RestAhead) > 0.3f;
            if (!wrong && !goesOn) return;
            stands = false;
            timed = !walk.walking;
            swingFrom = swingAt = at;
            begun = walk.phase;
            swung = 0f;
            return;
        }

        if (timed == walk.walking)
        {
            // He begins or stops walking in the middle of it.
            timed = !walk.walking;
            swingFrom = swingAt;
            begun = walk.phase;
            swung = 0f;
        }

        bool lands;
        float seconds;
        if (timed)
        {
            swung += dt / RestSeconds;
            lands = swung >= 1f;
            seconds = RestSeconds;
        }
        else
        {
            bool over = walk.phase < phaseBefore - 0.5f;
            float left = 1f - begun;
            // Too late for this step: the one after it.
            if (over && left < 0.3f && swung < 0.5f)
            {
                begun -= 1f;
                over = false;
            }
            left = 1f - begun;
            swung = over ? 1f : Mathf.Max(swung, (walk.phase - begun) / left);
            lands = over;
            seconds = left * walk.stride / Mathf.Max(speed, 0.5f);
        }
        float t = Mathf.Clamp01(swung), rest = (1f - t) * seconds;

        // Where it is going to land, as seen from the player when he is there.
        float travel = timed ? 0f : planted * walk.stride, ahead = timed ? RestAhead : HandAhead + 0.02f + 0.5f * travel;
        Vector3 soon = walk.feet + new Vector3(walk.velocity.x, 0f, walk.velocity.z) * rest;
        bool good = Land(soon, walk.faces, ahead, 3, size, player, out Vector3 to, out slideTo, out RaycastHit ground);
        if (!good) to = new Vector3(outward, 0.12f, ahead);
        else if (IsBlocked(soon, walk.faces, to, handAhead, size, player))
        {
            // A tree or a rock next to him: he only carries it there.
            good = false;
            blocked = 0.35f;
        }
        // Not all at once when the ground there suddenly is something else.
        goal = t == 0f || swung <= dt * 1.5f / seconds ? to : Vector3.MoveTowards(goal, to, dt * 2.5f);
        to = goal;

        // It leaves the ground and comes down again as quickly as he walks, so it never drags.
        float t2 = t * t, t3 = t2 * t;
        Vector3 pass = new Vector3(0f, 0f, timed ? 0f : -speed * seconds);
        float mine = 2f * t3 - 3f * t2 + 1f;
        swingAt = swingFrom * mine + to * (1f - mine) + pass * (t3 - 2f * t2 + t + t3 - t2);
        swingAt.y = Mathf.Lerp(swingFrom.y, to.y, Mathf.SmoothStep(0f, 1f, t)) + lift * Mathf.Sin(t * Mathf.PI);
        if (good) slide = Mathf.MoveTowards(slide, slideTo, dt * 1.2f);

        // Over what lies on the way.
        Vector3 now = walk.feet + walk.faces * swingAt;
        if (Ground(now, player, out RaycastHit below)) swingAt.y = Mathf.Max(swingAt.y, below.point.y - walk.feet.y + 0.004f + 0.05f * Mathf.Sin(t * Mathf.PI));

        if (!lands) return;
        if (!good || !Land(walk.feet, walk.faces, swingAt.z, 1, size, player, out to, out slideTo, out ground))
        {
            // Nothing to stand on: it goes on to the next step.
            swingFrom = swingAt;
            begun = walk.walking ? walk.phase : 0f;
            swung = 0f;
            return;
        }
        stands = true;
        tip = ground.point;
        if (carried > 0.5f) return;
        gives = timed ? 0f : landing;
        Tap(ground.collider, timed ? 0.6f : 1f);
    }

    // On the ground beside him, closer when it goes up steeply and further away when it goes down. The hand moves along the stick
    // when that isn't enough. False when there is no good place.
    private bool Land(Vector3 feet, Quaternion faces, float ahead, int tries, float size, Transform player, out Vector3 to, out float slid, out RaycastHit hit)
    {
        to = default;
        slid = 0f;
        float level = Ground(feet, player, out hit) ? hit.point.y : feet.y;
        for (int i = 0; i < tries; i++)
        {
            if (!Ground(feet + faces * new Vector3(outward, 0f, ahead), player, out hit) || hit.normal.y < 0.5f) return false;
            to = new Vector3(outward, hit.point.y - level, ahead);
            float high = Hold(to, HandAhead + handSwing, Length(size, 0f)).y;
            slid = Mathf.Clamp(high > HighestHand ? HighestHand - high : high < LowestHand + 0.15f ? LowestHand + 0.15f - high : 0f, -MostLower, MostHigher);
            high += slid;
            if (high > HighestHand + 0.03f && i < tries - 1) ahead -= 0.17f;
            else if (high > HighestHand + 0.15f) return false;
            else if (high < LowestHand) return false;
            else
            {
                to.y = hit.point.y - feet.y;
                return true;
            }
        }
        return false;
    }

    private static readonly RaycastHit[] hits = new RaycastHit[12];
    private static readonly Collider[] touching = new Collider[12];

    // Would the stick go through something solid there? The lowest part doesn't count, that is on the ground.
    private bool IsBlocked(Vector3 feet, Quaternion faces, Vector3 end, float handAhead, float size, Transform player)
    {
        Vector3 top = Hold(end, handAhead, Length(size, slideTo)), low = Vector3.Lerp(end, top, 0.3f);
        int count = Physics.OverlapCapsuleNonAlloc(feet + faces * low, feet + faces * top, grip.radius * size + 0.05f, touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (HeldShape.IsSolid(touching[i], player)) return true;
        return false;
    }

    private static bool Ground(Vector3 at, Transform player, out RaycastHit first)
    {
        first = default;
        bool any = false;
        int count = Physics.RaycastNonAlloc(at + Vector3.up * 0.95f, Vector3.down, hits, 1.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (any && hits[i].distance >= first.distance || !HeldShape.IsSolid(hits[i].collider, player)) continue;
            first = hits[i];
            any = true;
        }
        return any;
    }

    private void Tap(Collider on, float loudness)
    {
        if (!tapSound || source == null || tapVolume <= 0f) return;
        SurfaceType surface = on.GetComponentInParent<SurfaceType>();
        bool hard = surface != null && surface.surface == SurfaceType.Surface.Rock;
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(hard ? hardTaps : softTaps, lastTap);
        if (clip == null) return;
        lastTap = clip;
        source.pitch = Random.Range(0.9f, 1.12f);
        source.PlayOneShot(clip, tapVolume * loudness * Random.Range(0.7f, 1f));
    }
}
