using System.Collections.Generic;
using UnityEngine;

// Something the player can carry, and usually throw. Needs a Rigidbody and a Collider.
// PlayerInteraction picks it up with E, Inventory keeps it, and ItemHolder holds and throws it.
[RequireComponent(typeof(Rigidbody))]
public class ThrowableItem : MonoBehaviour
{
    [Tooltip("Used in the message on screen: \"Pick up ...\".")]
    public string itemName = "item";

    [Tooltip("Filled in automatically when the scene is saved (see PickupSaveIds).")]
    public string saveId;

    [Tooltip("Shown in the hotbar. Made by Trailhead > Setup Backpack And Items.")]
    public Sprite icon;

    [Tooltip("How large it is on the bag, compared with the others of its kind.")]
    [Range(0.2f, 1f)] public float sizeOnBag = 1f;

    [Tooltip("Off = it can be held and dropped, but not thrown.")]
    public bool canBeThrown = true;

    [Tooltip("Several of these fit in one slot of the hotbar.")]
    public bool stackable;

    [Tooltip("On = when the player goes to the next scene without it, it lies at its usual place there. Off = once picked up it never comes back there.")]
    public bool returnsToItsPlace = true;

    [Tooltip("Shown for a moment when it is taken in hand, for example \"Left mouse to open\". Empty for things that are thrown.")]
    public string useHelp = "";

    [Header("In hand")]
    [Tooltip("Meters from the camera: right, up, forward. An arm reaches about half a meter. The rest is on the Item Grip.")]
    public Vector3 holdPosition = new Vector3(0.25f, -0.22f, 0.4f);
    public Vector3 holdAngles;

    [Header("Throwing")]
    [Tooltip("Meters per second for a quick click and for a fully charged throw.")]
    public Vector2 throwSpeed = new Vector2(5f, 17f);

    [Tooltip("End over end, in degrees per second at full charge.")]
    public float spin = 500f;

    [Header("Landing")]
    [Tooltip("How quickly it slows down while it touches something. Higher = it stops sooner.")]
    public float landingDrag = 2f;

    [Tooltip("The same for rolling and tumbling.")]
    public float landingSpinDrag = 4f;

    [Tooltip("Part of the spin that a hard landing takes away at once.")]
    [Range(0f, 1f)] public float landingSpinLoss = 0.5f;

    [Tooltip("Part of the rebound that the landing swallows. 1 = it never jumps up again.")]
    [Range(0f, 1f)] public float landingSoftness = 0.4f;

    [Tooltip("Kicks it in a random direction on every hard bounce. 0 = predictable.")]
    public float wildness;

    [Tooltip("Can land with its point in the ground and stay upright, like a spear.")]
    public bool sticksInGround;

    [Tooltip("Meters from the middle to the point. Only used when it can stick in the ground.")]
    public float pointDistance = 0.75f;

    [Tooltip("Begins fixed in place, and nothing can move it until the player takes it.")]
    public bool startsStuck;

    public AudioClip[] impactClips;
    [Range(0f, 1f)] public float impactVolume = 0.6f;
    [Tooltip("On rock and on the road. Empty = the same as everywhere.")]
    public AudioClip[] hardImpactClips = new AudioClip[0];
    [Tooltip("On something hollow, like the jeep. Empty = as on rock.")]
    public AudioClip[] hollowImpactClips = new AudioClip[0];
    [Tooltip("Below 1 = lower, for something heavy.")]
    [Range(0.5f, 1.6f)] public float impactPitch = 1f;
    [Tooltip("Seconds after a sound before the next one, so it doesn't rattle while it rolls.")]
    public float impactPause = 0.12f;

    private const float SlowestSound = 1.2f;      // softer hits than this are silent, in m/s
    private const float SlowestStick = 7f;
    private const float SteepestStick = 55f;      // degrees from straight up
    private const float StickDelay = 0.25f;       // seconds after letting go before it can stick
    private const float StickDepth = 0.12f;
    private const float FallLimit = 60f;          // this far below its start it comes back
    private const float HardLanding = 2f;         // m/s
    private const float TouchMemory = 0.1f;       // seconds; small hops still count as touching
    private const float RestSpeed = 0.12f, RestSpin = 0.5f; // slower than this for RestTime, it lies still
    private const float RestTime = 0.4f;
    private const float CreepTime = 2.5f;        // seconds of rolling, after which it may stop from a higher speed

    private const float GrowSeconds = 0.25f;      // back to its own size after it was in the hand

    // How it is held. An item without one gets a first guess from its collider.
    public ItemGrip Grip
    {
        get
        {
            if (grip == null && !TryGetComponent(out grip))
            {
                grip = gameObject.AddComponent<ItemGrip>();
                grip.Fit();
            }
            return grip;
        }
    }

    private ItemGrip grip;
    private bool grows;
    private Renderer[] parts;
    private bool isShown = true;

    private Rigidbody body;
    private Collider[] colliders;
    private AudioSource audioSource;
    private AudioClip lastClip;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private float nextSound;
    private float releaseTime;
    private bool stuck;
    private float airDrag, airSpinDrag;
    private float lastTouch = -1f;
    private float restTimer;
    private float rollTime;       // seconds of touching the ground since it was let go or pushed
    private Vector3 touchNormal;

    // The player passes through it until it is clear of them, so a throw never bumps into them.
    private Collider thrower;

    // Everything that is not put away.
    public static readonly List<ThrowableItem> Out = new List<ThrowableItem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Out.Clear();

    private void OnEnable() => Out.Add(this);
    private void OnDisable() => Out.Remove(this);

    public bool IsLying => !Follows && (stuck || body.IsSleeping());
    public bool IsMoving => !stuck && !IsHeld && !Follows && !body.IsSleeping();
    public float Speed => body.linearVelocity.magnitude;
    public float LetGoAt => releaseTime;

    // True while it is in the player's hand or inventory.
    public bool IsHeld { get; private set; }

    // In a hike together: the game of the friend moves it, and here it is only shown. See CoopItems.
    public bool Follows { get; private set; }

    // True once the player has ever had it. SaveSystem remembers it.
    public bool WasTaken { get; set; }

    // True while it is still fixed where the game put it.
    public bool IsFixed => stuck && !IsHeld;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.maxAngularVelocity = 30f;
        airDrag = body.linearDamping;
        airSpinDrag = body.angularDamping;
        body.excludeLayers |= 1 << 2; // it flies over and through the invisible borders; LostItems brings it back
        colliders = GetComponentsInChildren<Collider>();
        audioSource = GetComponent<AudioSource>(); // the knife and the lighter use it too
        audioSource.SetKind(SoundKind.Objects);
        homePosition = transform.position;
        homeRotation = transform.rotation;
        SetStuck(startsStuck);
    }

    private void FixedUpdate()
    {
        if (IsHeld) return;
        if (grows)
        {
            float size = Mathf.Min(1f, transform.localScale.x + Time.fixedDeltaTime / GrowSeconds);
            transform.localScale = Vector3.one * size;
            grows = size < 1f;
        }
        if (Follows) return;

        if (!WasTaken && transform.position.y < homePosition.y - FallLimit) Place(homePosition, homeRotation, startsStuck);

        if (thrower != null && !Overlaps(thrower.bounds)) IgnoreThrower(false);
        if (!stuck && !body.IsSleeping()) SettleDown();
    }

    // The ground brakes it, so it lands with some weight and doesn't keep rolling.
    private void SettleDown()
    {
        bool touching = Time.time - lastTouch < TouchMemory;
        if (touching) rollTime += Time.fixedDeltaTime;

        // Braking harder the longer it rolls, or it would never stop on a slope.
        body.linearDamping = touching ? landingDrag * (1f + rollTime) : airDrag;
        body.angularDamping = touching ? landingSpinDrag * (1f + rollTime) : airSpinDrag;
        if (touching)
        {
            float rebound = Vector3.Dot(body.linearVelocity, touchNormal);
            if (rebound > 0f) body.linearVelocity -= touchNormal * (rebound * landingSoftness);
        }

        // Something round would creep down a slope for a long time.
        float creep = 1f + Mathf.Max(0f, rollTime - CreepTime);
        bool slow = touching && body.linearVelocity.magnitude < RestSpeed * creep && body.angularVelocity.magnitude < RestSpin * creep;
        restTimer = slow ? restTimer + Time.fixedDeltaTime : 0f;
        if (restTimer < RestTime) return;
        restTimer = 0f;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.Sleep();
    }

    private void OnCollisionStay(Collision collision) => Touch(collision);

    private void Touch(Collision collision)
    {
        lastTouch = Time.time;
        touchNormal = collision.GetContact(0).normal;
        if (collision.rigidbody != null) rollTime = 0f;
    }

    // Taken in hand: no physics, and nothing can bump into it.
    public void Hold()
    {
        Follow(false);
        IsHeld = true;
        WasTaken = true;
        stuck = false;
        IgnoreThrower(false);
        if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        foreach (Collider c in colliders) c.enabled = false;
    }

    // While it follows, nothing can bump into it, but it can still be seen and picked up.
    public void Follow(bool on)
    {
        if (on == Follows) return;
        Follows = on;
        if (on)
        {
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            IsHeld = stuck = false;
            WasTaken = true;
            IgnoreThrower(false);
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }
        foreach (Collider c in colliders)
        {
            c.isTrigger = on;
            c.enabled = true;
        }
    }

    public void FollowTo(Vector3 position, Quaternion rotation) => transform.SetPositionAndRotation(position, rotation);

    // On its way from the hand of the friend.
    public void GrowFrom(float size)
    {
        transform.localScale = Vector3.one * size;
        grows = size < 1f;
    }

    // The friend is gone while it was still flying: it falls down from here.
    public void Loose() => Release(transform.position, Vector3.zero, Vector3.zero, null);

    // Exactly as it lies in the game of the friend.
    public void LieAt(Vector3 position, Quaternion rotation, bool isStuck)
    {
        Follow(false);
        IsHeld = false;
        WasTaken = true;
        LeaveHand(false);
        IgnoreThrower(false);
        foreach (Collider c in colliders) c.enabled = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        Place(position, rotation, isStuck);
        releaseTime = Time.time;
        restTimer = rollTime = 0f;
        if (!isStuck) body.Sleep();
    }

    // Falls from where it was fixed.
    public void Loosen()
    {
        if (!IsFixed) return;
        body.position = transform.position;
        SetStuck(false);
    }

    // Out of the hand: at once back to its own size, or while it flies. Returns how large it is now.
    public float LeaveHand(bool slowly)
    {
        Show(true);
        grows = slowly;
        if (!slowly) transform.localScale = Vector3.one;
        return transform.localScale.x;
    }

    // Its light and sounds stay.
    public void Show(bool visible)
    {
        if (visible == isShown) return;
        isShown = visible;
        parts ??= GetComponentsInChildren<MeshRenderer>(true);
        foreach (Renderer part in parts) part.forceRenderingOff = !visible;
    }

    // Into the inventory, out of sight.
    public void PutAway()
    {
        Hold();
        LeaveHand(false);
        gameObject.SetActive(false);
    }

    public void Release(Vector3 position, Vector3 velocity, Vector3 angularVelocity, Collider player)
    {
        Follow(false);
        IsHeld = false;
        releaseTime = Time.time;
        lastTouch = -1f;
        rollTime = 0f;
        transform.position = position;
        body.position = position;
        body.rotation = transform.rotation;
        foreach (Collider c in colliders) c.enabled = true;
        thrower = player;
        IgnoreThrower(true);

        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = velocity;
        body.angularVelocity = angularVelocity;
    }

    public SaveData.ThrowableState GetState()
    {
        return new SaveData.ThrowableState { id = saveId, position = transform.position, rotation = transform.rotation, stuck = stuck };
    }

    public void Restore(SaveData.ThrowableState state)
    {
        Place(state.position, state.rotation, state.stuck);
    }

    private void Place(Vector3 position, Quaternion rotation, bool isStuck)
    {
        if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
        SetStuck(isStuck);
    }

    public float DistanceTo(Vector3 point)
    {
        float nearest = float.MaxValue;
        foreach (Collider c in colliders) if (c.enabled) nearest = Mathf.Min(nearest, Vector3.Distance(c.ClosestPoint(point), point));
        return nearest;
    }

    // Lies down on that ground at once, the way it would have come to rest, with a soft thud.
    public void ComeBack(Vector3 ground, Vector3 normal, float yaw, float loudness)
    {
        transform.localScale = Vector3.one;
        grows = false;
        IgnoreThrower(false);
        ItemGrip shape = Grip;
        // The long side along the ground. What is as long as it is wide keeps its bottom down.
        Quaternion lies = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
        Vector3 along = shape.to - shape.from;
        if (along.magnitude > shape.radius) lies *= Quaternion.FromToRotation(along, Vector3.forward);
        float high = along.magnitude + shape.radius * 2f + 0.2f;
        Place(ground + normal * high, lies, false);
        Physics.SyncTransforms();
        if (body.SweepTest(-normal, out RaycastHit hit, high + 0.3f, QueryTriggerInteraction.Ignore)) Place(ground + normal * (high - hit.distance + 0.004f), lies, false);
        releaseTime = Time.time;
        restTimer = rollTime = 0f;
        lastTouch = Time.time;
        body.Sleep();
        Thud(loudness);
    }

    public void Thud(float loudness)
    {
        lastClip = RandomAudioUtility.PickRandomExcluding(impactClips, lastClip);
        GameSound.PlayAt(lastClip, transform.position, impactVolume * loudness, SoundKind.Objects);
    }

    private void SetStuck(bool value)
    {
        stuck = value;
        body.isKinematic = value;
    }

    private void IgnoreThrower(bool ignore)
    {
        if (thrower == null) return;
        foreach (Collider c in colliders) Physics.IgnoreCollision(c, thrower, ignore);
        if (!ignore) thrower = null;
    }

    private bool Overlaps(Bounds bounds)
    {
        foreach (Collider c in colliders)
        {
            if (c.bounds.Intersects(bounds)) return true;
        }
        return false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        Touch(collision);
        float speed = collision.relativeVelocity.magnitude;
        if (IsHeld || stuck || speed < SlowestSound) return;
        PlayImpact(speed, collision.collider);

        // Walking into it is not a throw.
        if (collision.rigidbody != null) return;
        if (sticksInGround && speed >= SlowestStick && TryStick(collision)) return;

        if (speed > HardLanding) body.angularVelocity *= 1f - landingSpinLoss;

        if (wildness > 0f)
        {
            Vector2 kick = Random.insideUnitCircle * (wildness * Mathf.Min(speed, 12f));
            body.AddForce(new Vector3(kick.x, 0f, kick.y), ForceMode.VelocityChange);
            body.AddTorque(Random.insideUnitSphere * (wildness * speed * 2f), ForceMode.VelocityChange);
        }
    }

    private bool TryStick(Collision collision)
    {
        if (Time.time < releaseTime + StickDelay) return false;
        if (collision.gameObject.layer != LayerMask.NameToLayer("Ground")) return false;
        ContactPoint contact = collision.GetContact(0);
        Vector3 point = transform.position - transform.up * pointDistance;
        if (Vector3.Distance(point, contact.point) > 0.3f) return false;
        if (Vector3.Angle(transform.up, Vector3.up) > SteepestStick) return false;

        body.linearVelocity = body.angularVelocity = Vector3.zero;
        SetStuck(true);
        transform.position += contact.point - point - transform.up * StickDepth;
        return true;
    }

    private void PlayImpact(float speed, Collider on)
    {
        if (audioSource == null || Time.time < nextSound) return;
        int kind = 0; // 1 = hard, 2 = hollow
        SurfaceType surface = hardImpactClips.Length > 0 ? on.GetComponentInParent<SurfaceType>() : null;
        if (surface != null && surface.surface == SurfaceType.Surface.Rock) kind = surface.hollow && hollowImpactClips.Length > 0 ? 2 : 1;
        nextSound = Time.time + impactPause;
        PlayImpact(kind, Mathf.Clamp01(speed / 10f));
        CoopItems.Knocked(this, kind, Mathf.Clamp01(speed / 10f));
    }

    public void PlayImpact(int kind, float loudness)
    {
        AudioClip[] clips = kind == 2 ? hollowImpactClips : kind == 1 ? hardImpactClips : impactClips;
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(clips, lastClip);
        if (clip == null) return;
        lastClip = clip;
        audioSource.pitch = Random.Range(0.9f, 1.15f) * impactPitch;
        audioSource.PlayOneShot(clip, impactVolume * loudness);
    }
}
