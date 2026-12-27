using UnityEngine;

// The pocket knife: a click swings it, holding the button keeps swinging. It cuts at trees and logs:
// they shake, chips fly and a mark stays for a while, but nothing ever breaks. Insects do: they splat.
// Trailhead > Setup Lighter And Knife puts it on the prefab.
public class Knife : ItemAction
{
    [Header("Swing (seconds)")]
    public float windUp = 0.1f;
    public float strike = 0.075f;
    [Tooltip("The short stop when it hits something. This is what makes a hit feel heavy.")]
    public float hitPause = 0.055f;
    public float recover = 0.29f;

    [Header("Hitting")]
    [Tooltip("Meters from the eyes.")]
    public float reach = 2.3f;
    [Tooltip("A near miss within this many meters still counts.")]
    public float forgiveness = 0.1f;
    [Tooltip("How far the camera jolts, in degrees.")]
    public float cameraKick = 1.1f;
    [Tooltip("How far a tree leans over from a hit.")]
    public float treeShake = 0.028f;
    [Tooltip("Meters that a solid log shifts.")]
    public float logShake = 0.012f;
    [Tooltip("Push on loose logs and things, in meters per second.")]
    public float nudge = 0.35f;

    [Header("Marks")]
    [Tooltip("Seconds until a mark has faded away completely.")]
    public float markSeconds = 15f;
    public int maxMarks = 24;
    [Tooltip("Length and width in meters.")]
    public Vector2 markSize = new Vector2(0.27f, 0.085f);
    public Material markMaterial;

    [Header("Pieces")]
    public ParticleSystem chips;
    public int chipCount = 11;
    public ParticleSystem leaves;
    public int leafCount = 9;

    [Header("Sounds")]
    public AudioClip[] chopClips;
    public AudioClip[] swingClips, tapClips, rustleClips, splatClips;
    [Range(0f, 1f)] public float volume = 0.75f;

    // Where the hand is at the end of the wind-up and of the strike: right, up, forward and a turn.
    private static readonly Vector3 BackShift = new Vector3(0.1f, 0.15f, -0.12f), BackTurn = new Vector3(-38f, 18f, -22f);
    private static readonly Vector3 HitShift = new Vector3(-0.3f, 0.12f, 0.32f), HitTurn = new Vector3(38f, -38f, 42f);
    private static readonly Vector3 MissShift = new Vector3(-0.48f, -0.1f, 0.2f), MissTurn = new Vector3(62f, -52f, 62f);

    private static ParticleSystem chipsHere, leavesHere;

    private AudioSource source;
    private AudioClip lastChop, lastSwing, lastTap, lastSplat;
    private bool swinging, struck, hitSomething, again;
    private float time, pause;
    private byte swings;            // counts them, and the lowest bit is a hit

    public override bool IsBusy => swinging;
    public override byte State => swings;

    // A swing of somebody else. What it hits is up to him.
    public override void Show(byte state)
    {
        if (state == swings) return;
        bool isNew = state >> 1 != swings >> 1;
        swings = state;
        hitSomething = (state & 1) != 0;
        if (!isNew) return;
        time = pause = 0f;
        struck = false;
        shown = swinging = true;
        Play(swingClips, ref lastSwing, 0.45f);
    }

    private bool shown;

    private void Update()
    {
        if (!shown || !swinging) return;
        time += Time.deltaTime;
        if (time >= windUp + strike) struck = true;
        Pose();
        if (time >= windUp + strike + recover) PutAway();
    }

    private void Awake() => source = GetComponent<AudioSource>();

    public override void Use(ItemHolder holder, bool pressed, bool down)
    {
        if (!swinging)
        {
            if (!pressed && !(again && down)) { again = false; return; }
            swinging = true;
            struck = hitSomething = false;
            swings = (byte)((swings | 1) + 1); // the next even number
            time = pause = 0f;
        }
        else if (pressed) again = true;
        if (pressed || down) again = true; // keeps going while the button is held, or once for a quick second click

        if (pause > 0f) pause -= Time.deltaTime;
        else time += Time.deltaTime;

        if (!struck && time >= windUp * 0.8f && time - Time.deltaTime < windUp * 0.8f) Play(swingClips, ref lastSwing, 0.45f);
        if (!struck && time >= windUp + strike)
        {
            struck = true;
            time = windUp + strike;
            hitSomething = Strike(holder.transform);
            if (hitSomething) swings |= 1;
            // An insect is too small to stop the knife, so it doesn't change the swing.
            if (Insects.Current != null && Insects.Current.Swat(new Ray(holder.transform.position, holder.transform.forward)) > 0) Play(splatClips, ref lastSplat, 0.9f);
            if (hitSomething) pause = hitPause;
        }
        Pose();
        if (time < windUp + strike + recover) return;
        swinging = false;
        HandShift = Vector3.zero;
        HandTurn = Quaternion.identity;
        if (!down) again = false;
    }

    public override void PutAway()
    {
        swinging = again = false;
        HandShift = Vector3.zero;
        HandTurn = Quaternion.identity;
    }

    private void Pose()
    {
        Vector3 shift, turn;
        if (time < windUp)
        {
            float t = Mathf.Sin(time / windUp * Mathf.PI * 0.5f);
            (shift, turn) = (BackShift * t, BackTurn * t);
        }
        else if (!struck || pause > 0f)
        {
            float t = Mathf.Clamp01((time - windUp) / strike);
            t *= t;
            (shift, turn) = (Vector3.Lerp(BackShift, HitShift, t), Vector3.Lerp(BackTurn, HitTurn, t));
        }
        else
        {
            // After a miss the arm swings through; after a hit it bounces straight back.
            float t = Mathf.Clamp01((time - windUp - strike) / recover);
            float through = hitSomething ? 0f : Mathf.Sin(Mathf.Clamp01(t * 3f) * Mathf.PI * 0.5f);
            float back = Mathf.SmoothStep(0f, 1f, hitSomething ? t : Mathf.Clamp01((t - 0.2f) / 0.8f));
            shift = Vector3.Lerp(Vector3.Lerp(HitShift, MissShift, through), Vector3.zero, back);
            turn = Vector3.Lerp(Vector3.Lerp(HitTurn, MissTurn, through), Vector3.zero, back);
        }
        HandShift = shift;
        HandTurn = Quaternion.Euler(turn);
    }

    private bool Strike(Transform eyes)
    {
        Ray ray = new Ray(eyes.position, eyes.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !Physics.SphereCast(ray, forgiveness, out hit, reach - forgiveness, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

        eyes.GetComponent<CameraController>().Kick(new Vector3(cameraKick, -0.6f * cameraKick, 0.9f * cameraKick));
        Rigidbody body = hit.rigidbody;
        if (body != null && !body.isKinematic) body.AddForceAtPosition(Vector3.ProjectOnPlane(ray.direction, Vector3.up).normalized * (body.mass * nudge), hit.point, ForceMode.Impulse);

        Choppable wood = hit.collider.GetComponentInParent<Choppable>();
        if (wood == null)
        {
            SurfaceType surface = hit.collider.GetComponentInParent<SurfaceType>();
            bool hard = surface != null && surface.surface == SurfaceType.Surface.Rock;
            Play(tapClips, ref lastTap, hard ? 0.6f : 0.35f, hard ? 1f : 0.55f);
            return true;
        }

        Play(chopClips, ref lastChop, 1f);
        Vector3 push = Vector3.ProjectOnPlane(ray.direction, Vector3.up).normalized * (wood.isTree ? treeShake : logShake);
        if (wood.FindSurface(ray, hit, out Vector3 point, out Vector3 normal))
        {
            // The cut follows the swing, from the upper right to the lower left.
            Vector3 along = Quaternion.AngleAxis(Random.Range(12f, 38f), ray.direction) * eyes.right;
            float size = Random.Range(0.85f, 1.1f);
            CutMarks.Add(wood, point, normal, along, markSize * size, markSeconds, maxMarks, markMaterial);
            CoopItems.Cut(wood, point, normal, along, size, body == null ? push : Vector3.zero, true);
        }
        else
        {
            (point, normal) = (hit.point, hit.normal);
            CoopItems.Cut(wood, point, normal, Vector3.zero, 1f, body == null ? push : Vector3.zero, false);
        }

        if (body == null) WoodShake.Hit(wood, push);
        if (wood.isTree) HangingCone.OnHit(wood);
        if (Pieces(wood, point, normal) && rustleClips.Length > 0) source.PlayOneShot(rustleClips[Random.Range(0, rustleClips.Length)], volume * 0.4f);
        return true;
    }

    // What the friend did with his knife, in a hike together. Called on the prefab, so with sounds of its own.
    public void ShowHit(Choppable wood, Vector3 point, Vector3 normal, Vector3 along, float size, Vector3 push, bool marks)
    {
        if (marks) CutMarks.Add(wood, point, normal, along, markSize * size, markSeconds, maxMarks, markMaterial);
        if (push != Vector3.zero) WoodShake.Hit(wood, push);
        GameSound.PlayAt(RandomAudioUtility.PickRandomExcluding(chopClips, null), point, volume, SoundKind.Objects);
        if (Pieces(wood, point, normal)) GameSound.PlayAt(RandomAudioUtility.PickRandomExcluding(rustleClips, null), point, volume * 0.4f, SoundKind.Objects);
    }

    // Chips, and leaves from a tree that has them. Returns whether there were leaves.
    private bool Pieces(Choppable wood, Vector3 point, Vector3 normal)
    {
        Burst(ref chipsHere, chips, point + normal * 0.03f, Quaternion.LookRotation(normal + Vector3.up * 0.35f), chipCount, Color.white);
        if (!wood.isTree || wood.leafColor.a <= 0f) return false;
        float size = wood.transform.lossyScale.x;
        Vector3 crown = wood.transform.position + Vector3.up * (Mathf.Max(wood.crownHeight, 2.6f) * size + 0.8f);
        Burst(ref leavesHere, leaves, crown, Quaternion.identity, leafCount, wood.leafColor, wood.crownRadius * size, wood.needles ? 0.6f : 1f);
        return true;
    }

    // One particle system per scene makes all the pieces.
    private static void Burst(ref ParticleSystem here, ParticleSystem prefab, Vector3 place, Quaternion turn, int count, Color color, float radius = 0f, float size = 1f)
    {
        if (here == null) here = Instantiate(prefab);
        here.transform.SetPositionAndRotation(place, turn);
        ParticleSystem.ShapeModule shape = here.shape;
        if (radius > 0f) shape.scale = new Vector3(radius * 1.5f, 1.2f, radius * 1.5f);
        ParticleSystem.MainModule main = here.main;
        for (int i = 0; i < count; i++)
        {
            ParticleSystem.EmitParams one = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            if (color != Color.white)
            {
                one.startColor = Color.Lerp(color * Random.Range(0.75f, 1.2f), color, 0.3f);
                one.startSize = Random.Range(0.7f, 1.2f) * size * main.startSize.constantMax;
            }
            here.Emit(one, 1);
        }
    }

    private void Play(AudioClip[] clips, ref AudioClip last, float loudness, float pitch = 1f)
    {
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(clips, last);
        if (clip == null) return;
        last = clip;
        source.pitch = pitch * Random.Range(0.92f, 1.09f);
        source.PlayOneShot(clip, volume * loudness);
    }
}
