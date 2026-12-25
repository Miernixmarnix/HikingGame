using UnityEngine;

// The higher the player climbs, the more they feel it: a dark halo with drifting dots, slow blinking,
// heavier breathing and slower legs. It only looks at the height, so it goes away again on the way down.
// On the SummitEnding object, next to SummitSequence, which lets the player faint at the top.
// Trailhead > Setup Summit Ending adds it and fills in the references.
public class ClimbEffects : MonoBehaviour
{
    [Header("When")]
    [Tooltip("How far up the mountain it begins. 0 = the start of the trail, 1 = the top.")]
    [Range(0f, 0.95f)] public float startHeight = 0.42f;

    [Tooltip("Above 1 it grows slowly at first and faster near the top.")]
    [Range(0.5f, 3f)] public float curve = 1.25f;

    [Tooltip("Seconds until the player feels a change in height completely.")]
    [Range(0.1f, 10f)] public float easeSeconds = 2.5f;

    [Header("How strong, at the top")]
    [Range(0f, 1f)] public float halo = 0.8f;
    [Range(0f, 1f)] public float dots = 0.9f;
    [Range(0f, 1f)] public float heavyBreathing = 0.8f;
    [Tooltip("How much of the normal walking and sprinting speed is left.")]
    [Range(0.5f, 1f)] public float slowestSpeed = 0.68f;
    [Tooltip("Degrees that the view sways.")]
    [Range(0f, 3f)] public float sway = 0.7f;

    [Header("Blinking")]
    [Tooltip("Seconds between two blinks, when it just begins and at the top.")]
    public Vector2 blinkEvery = new Vector2(14f, 5f);
    [Tooltip("Seconds that one blink takes, when it just begins and at the top.")]
    public Vector2 blinkSeconds = new Vector2(0.35f, 0.75f);
    [Tooltip("How far the eyes close. 1 = completely.")]
    [Range(0f, 1f)] public float blinkDepth = 0.85f;

    [Header("References")]
    public PlayerMovement player;
    public CameraController cameraController;
    public BreathingSystem breathing;
    public ClimbVision haloImage;
    [Tooltip("The eyelids. Shared with SummitSequence.")]
    public VisionMask eyelids;

    // 0 = nothing, 1 = as bad as it gets.
    public float Strength { get; private set; }

    // SummitSequence takes over the eyes and the camera, and the halo clears so the view can be seen.
    public bool Fainting { get; set; }

    private float bottom, top;
    private bool hasTrail, started;
    private float time, nextBlink, blink = 1f, haloLeft = 1f;

    private void Start()
    {
        TrailOutput trail = FindAnyObjectByType<TrailOutput>();
        hasTrail = trail != null && trail.route.Count > 1;
        if (!hasTrail) return;
        bottom = trail.route[0].y;
        top = trail.route[trail.route.Count - 1].y;
    }

    private void Update()
    {
        if (!hasTrail || StartMenu.IsOpen) return;

        // The player's position is about a meter above the ground.
        float height = Mathf.InverseLerp(bottom, top, player.transform.position.y - 1f);
        float target = Mathf.Pow(Mathf.InverseLerp(startHeight, 1f, height), curve);

        // A saved game on the mountain starts with the right strength.
        Strength = started ? Mathf.MoveTowards(Mathf.Lerp(Strength, target, 1f - Mathf.Exp(-3f * Time.deltaTime / easeSeconds)), target, 0.01f * Time.deltaTime) : target;
        if (!started) nextBlink = blinkEvery.y;
        started = true;
        time += Time.deltaTime;

        player.SpeedFactor = Mathf.Lerp(1f, slowestSpeed, Strength);
        breathing.Strain = Strength * heavyBreathing;

        haloLeft = Mathf.MoveTowards(haloLeft, Fainting ? 0.3f : 1f, Time.deltaTime * 2.5f);
        float pulse = 1f + 0.06f * Mathf.Sin(time * 2.4f);
        haloImage.Show(Mathf.Clamp01(Strength * halo * pulse) * haloLeft, Strength * dots * haloLeft, time);
        if (Fainting) return;

        cameraController.EffectAngles = new Vector3(Mathf.Sin(time * 1.15f), Mathf.Sin(time * 0.7f + 1f), Mathf.Sin(time * 0.53f)) * (sway * Strength);
        Blink();
    }

    // Slow, and never two right after each other.
    private void Blink()
    {
        if (blink >= 1f)
        {
            if (Strength > 0.04f) nextBlink -= Time.deltaTime;
            if (nextBlink > 0f) return;
            nextBlink = Mathf.Lerp(blinkEvery.x, blinkEvery.y, Strength) * Random.Range(0.75f, 1.3f);
            blink = 0f;
        }

        blink = Mathf.Min(1f, blink + Time.deltaTime / Mathf.Lerp(blinkSeconds.x, blinkSeconds.y, Strength));
        float closed = Mathf.Sin(blink * Mathf.PI);
        SetEyelids(eyelids, closed * closed * Mathf.Lerp(blinkDepth * 0.6f, blinkDepth, Strength));
    }

    // 0 = wide open, 1 = closed. The lids come from above and below, so the oval is very wide.
    public static void SetEyelids(VisionMask lids, float closed)
    {
        lids.SetOpening(closed <= 0.001f ? VisionMask.FullyOpen : new Vector2(3f, Mathf.Lerp(1.5f, 0f, closed)));
    }
}
