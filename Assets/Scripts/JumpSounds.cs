using UnityEngine;

// A short "oomph" when the player jumps, and a landing that fits the ground and the height of the
// fall. Lives on the "Jump Sounds" object under the Player, which Trailhead > Setup Jump Sounds makes.
//
// To use your own voice: drag your recordings into Jump Voices. One of them is picked for every jump.
public class JumpSounds : MonoBehaviour
{
    [Header("Jumping")]
    [Tooltip("The sounds of effort. Drag your own recordings in here. Never plays the same one twice in a row.")]
    public AudioClip[] jumpVoices;
    [Range(0f, 1f)] public float jumpVolume = 0.3f;
    [Tooltip("How much higher or lower each oomph can sound. 0.06 = 6 percent.")]
    [Range(0f, 0.3f)] public float pitchChange = 0.06f;

    [Header("Landing")]
    [Range(0f, 1f)] public float landingVolume = 0.7f;
    [Tooltip("The landing sounds per surface. Default is used for any ground that is not in the list.")]
    public LandingSet[] landings;
    [Tooltip("A low thump that comes on top after a bigger fall.")]
    public AudioClip[] thuds;

    [Tooltip("Without a jump, a landing softer than a straight fall of this many meters makes no sound, so bumps and running downhill stay silent.")]
    public float minFall = 1f;
    [Tooltip("Seconds in the air before touching the ground counts as a landing.")]
    public float minAirTime = 0.22f;
    [Tooltip("From this many meters on, a landing sounds as heavy as it gets.")]
    public float heavyFall = 6f;

    [Header("References")]
    public PlayerMovement player;
    public FootstepSystem footsteps;
    public AudioSource voiceSource, landingSource;

    [System.Serializable]
    public class LandingSet
    {
        public SurfaceType.Surface surface;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
    }

    // The fall of a normal jump on level ground, which is a light landing.
    private const float JumpHeight = 1.3f;

    // Moving further than this in one physics step is not falling but being put somewhere else.
    private const float TeleportDistance = 2f;

    private AudioClip lastVoice, lastLanding, lastThud;
    private bool ready, jumped;
    private float airTime, lastJump = -1f;
    private Vector3 lastPosition, fallSpeed;
    private Rigidbody body;

    private void OnEnable()
    {
        body = player.GetComponent<Rigidbody>();
        player.Jumped += OnJump;
        Forget();
    }

    private void OnDisable() => player.Jumped -= OnJump;

    // Waits for the feet to be on the ground before listening for a landing.
    private void Forget()
    {
        ready = jumped = false;
        airTime = 0f;
        lastPosition = player.transform.position;
    }

    private void OnJump()
    {
        if (Time.time - lastJump < 0.2f) return;
        lastJump = Time.time;
        jumped = true;
        PlayerThoughts mouth = player.GetComponentInChildren<PlayerThoughts>();
        if (mouth != null && mouth.IsBusy) return; // one mouth: he is panting or talking
        lastVoice = Play(voiceSource, jumpVoices, lastVoice, jumpVolume, 1f);
    }

    private void FixedUpdate()
    {
        Vector3 position = player.transform.position;
        bool moved = (position - lastPosition).magnitude > TeleportDistance;
        lastPosition = position;

        // Loading a save, fainting and waking up are not landings.
        if (moved || player.ControlFactor < 1f)
        {
            Forget();
            return;
        }

        if (!player.IsGrounded)
        {
            airTime += Time.fixedDeltaTime;
            fallSpeed = body.linearVelocity;
            return;
        }

        if (ready && airTime >= minAirTime)
        {
            float fall = Fall();
            if (jumped || fall >= minFall) Land(fall);
        }
        // Right after taking off the feet still count as on the ground for a moment.
        if (airTime > 0f || Time.time - lastJump > 0.2f) jumped = false;
        ready = true;
        airTime = 0f;
    }

    // How hard the feet hit the ground, as the height of a straight fall that would feel the same.
    // Only the speed down and into the ground counts, whichever is less: running down a slope hardly
    // hits it at all, and running up against one isn't a fall.
    private float Fall()
    {
        Vector3 normal = Physics.Raycast(player.transform.position, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.normal : Vector3.up;
        float speed = Mathf.Max(0f, Mathf.Min(-Vector3.Dot(fallSpeed, normal), -fallSpeed.y));
        return speed * speed / (2f * -Physics.gravity.y);
    }

    private void Land(float fall)
    {
        float weight = Mathf.InverseLerp(JumpHeight, heavyFall, fall);
        LandingSet set = FindLanding(footsteps.DetectSurface());
        if (set != null) lastLanding = Play(landingSource, set.clips, lastLanding, landingVolume * set.volume * Mathf.Lerp(0.5f, 1f, weight), Mathf.Lerp(1.05f, 0.85f, weight));
        if (weight > 0.12f) lastThud = Play(landingSource, thuds, lastThud, landingVolume * Mathf.Lerp(0.2f, 1f, weight), 0f);
    }

    private LandingSet FindLanding(SurfaceType.Surface surface)
    {
        LandingSet fallback = null;
        foreach (LandingSet set in landings)
        {
            if (set.surface == surface) return set;
            if (set.surface == SurfaceType.Surface.Default) fallback = set;
        }
        return fallback;
    }

    // A pitch of 0 keeps the one that the sound before it got.
    private AudioClip Play(AudioSource source, AudioClip[] clips, AudioClip last, float volume, float pitch)
    {
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(clips, last);
        if (clip == null || source == null) return last;
        if (pitch > 0f) source.pitch = pitch * Random.Range(1f - pitchChange, 1f + pitchChange);
        source.PlayOneShot(clip, volume);
        return clip;
    }
}
