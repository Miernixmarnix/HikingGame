using UnityEngine;

// Attach this to the Player GameObject, alongside PlayerMovement and an AudioSource.
// Plays randomized, surface-aware footstep sounds while the player walks or runs on the ground.
[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(PlayerMovement))]
public class FootstepSystem : MonoBehaviour
{
    // One entry per surface: which clips to play for it, separately for walking and running.
    // To add a new surface later: add a value to SurfaceType.Surface, then add one of these
    // entries for it in the Inspector with its clips — no code changes required.
    [System.Serializable]
    public class SurfaceFootstepSet
    {
        public SurfaceType.Surface surface;
        public AudioClip[] walkClips;
        // Optional: if left empty, the walk clips are used while running too (at the faster
        // run interval), so a surface without dedicated run recordings is never silent.
        public AudioClip[] runClips;

        // Loudness of this surface's steps. The recordings come from different packs with very
        // different levels (the stone clips are far louder than the dirt ones), so this evens
        // them out without editing the audio files.
        [Range(0f, 1f)]
        public float volume = 1f;
    }

    [Header("Audio Source")]
    // The AudioSource steps play from. Should be one that nothing else uses, because its
    // Volume scales every step. If left empty, the first AudioSource on the player is used.
    public AudioSource audioSource;

    [Header("Surfaces")]
    // Must include at least one entry with Surface = Default. That entry is used whenever
    // the ground below has no SurfaceType component, or has a surface with no matching
    // entry here yet (e.g. you haven't recorded Rock clips as a specific case).
    public SurfaceFootstepSet[] surfaceSets;

    [Header("Timing")]
    // Seconds between footstep sounds while walking.
    public float walkStepInterval = 0.5f;
    // Seconds between footstep sounds while sprinting — shorter, for a faster pace.
    public float runStepInterval = 0.35f;

    [Header("Ground Detection")]
    // Extra distance below the player's collider the surface-detection ray checks, beyond
    // the collider's actual bottom. Same idea as PlayerMovement's groundCheckBuffer.
    public float surfaceCheckBuffer = 0.15f;

    private PlayerMovement playerMovement;
    private Collider col;

    // Counts up toward the current step interval; a step plays and this resets once it's reached.
    private float stepTimer;

    // Remembered so RandomAudioUtility can avoid picking the same clip twice in a row.
    private AudioClip lastClipPlayed;

    private void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        audioSource.SetKind(SoundKind.Steps);
        playerMovement = GetComponent<PlayerMovement>();
        col = GetComponent<Collider>();
    }

    private void Update()
    {
        // No footsteps while standing still or in the air.
        if (!playerMovement.IsMoving || !playerMovement.IsGrounded)
        {
            // Reset the timer so the next step plays right away once you start moving again,
            // rather than waiting out whatever was left on the interval from before you stopped.
            stepTimer = 0f;
            return;
        }

        bool isSprinting = playerMovement.IsSprinting;
        float interval = isSprinting ? runStepInterval : walkStepInterval;

        stepTimer += Time.deltaTime * playerMovement.Tempo; // slower legs take slower steps
        if (stepTimer >= interval)
        {
            stepTimer = 0f;
            PlayFootstep(isSprinting);
        }
    }

    // The feet that push off for a jump, softer than a step.
    public void PlayTakeOff() => PlayFootstep(false, 0.6f);

    // The same for somebody else, who has no player: a step on that surface from his own source.
    public void PlayFor(AudioSource source, SurfaceType.Surface surface, bool isRunning, float loudness, ref AudioClip last)
    {
        SurfaceFootstepSet set = FindSurfaceSet(surface);
        if (set == null) return;
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(isRunning && set.runClips != null && set.runClips.Length > 0 ? set.runClips : set.walkClips, last);
        if (clip == null) return;
        last = clip;
        source.PlayOneShot(clip, set.volume * loudness);
    }

    // Detects the surface under the player and plays a random clip from its Walk or Run array.
    private void PlayFootstep(bool isSprinting, float loudness = 1f)
    {
        SurfaceType.Surface surface = DetectSurface();
        SurfaceFootstepSet set = FindSurfaceSet(surface);
        if (set == null) return;

        bool hasRunClips = set.runClips != null && set.runClips.Length > 0;
        AudioClip[] clips = isSprinting && hasRunClips ? set.runClips : set.walkClips;
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(clips, lastClipPlayed);
        if (clip == null) return;

        lastClipPlayed = clip;

        // PlayOneShot layers this clip on top of anything already playing on this AudioSource,
        // instead of cutting off/restarting — matters if steps land close together while sprinting.
        audioSource.PlayOneShot(clip, set.volume * loudness);
    }

    // Fires a ray straight down from the player and checks whether whatever it hits has a
    // SurfaceType component. Reads the collider's real height, same approach as
    // PlayerMovement's ground check, so it keeps working if the player's collider changes size.
    // JumpSounds uses it too, for landings.
    public SurfaceType.Surface DetectSurface()
    {
        float distanceToColliderBottom = col != null ? col.bounds.extents.y : 0.5f;
        float rayDistance = distanceToColliderBottom + surfaceCheckBuffer;

        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, rayDistance))
        {
            SurfaceType surfaceType = hit.collider.GetComponent<SurfaceType>();
            if (surfaceType != null)
            {
                return surfaceType.surface;
            }
        }

        // Nothing hit, or whatever we hit has no SurfaceType — treat it as Default ground.
        return SurfaceType.Surface.Default;
    }

    // Looks up the entry matching 'surface'; falls back to the Default entry if there's no
    // exact match, so a surface you haven't recorded clips for yet still makes SOME sound.
    private SurfaceFootstepSet FindSurfaceSet(SurfaceType.Surface surface)
    {
        SurfaceFootstepSet fallback = null;

        foreach (SurfaceFootstepSet set in surfaceSets)
        {
            if (set.surface == surface) return set;
            if (set.surface == SurfaceType.Surface.Default) fallback = set;
        }

        return fallback;
    }
}
