using UnityEngine;
using UnityEngine.InputSystem;

// Drives two always-playing looping "bed" sounds (a sheltered forest bed and an exposed wind
// bed) and crossfades between them based on how exposed the player currently is — mainly
// driven by altitude, optionally reduced when standing under tree cover.
//
// Put this on an "AmbienceSystem" GameObject. Nothing here hardcodes world positions — every
// threshold (valleyY, ridgeY, etc.) is a tunable Inspector field, since the map is still
// being built.
public class AmbienceDirector : MonoBehaviour
{
    [Header("Player")]
    [Tooltip("The player's Transform. If left empty, this auto-finds a GameObject tagged 'Player' in Awake.")]
    public Transform player;

    [Header("Beds")]
    [Tooltip("Looping bed sound for when the player is sheltered (e.g. forest, birds).")]
    public AudioClip shelteredBed;

    [Tooltip("Looping bed sound for when the player is exposed (e.g. open wind).")]
    public AudioClip exposedBed;

    [Tooltip("Volume the sheltered bed reaches at full sheltered exposure (before drift/master volume).")]
    public float shelteredMaxVolume = 0.35f;

    [Tooltip("Volume the exposed bed reaches at full exposed exposure (before drift/master volume).")]
    public float exposedMaxVolume = 0.30f;

    [Header("Exposure from altitude")]
    [Tooltip("World-space Y height at or below which the player is fully sheltered (exposure 0).")]
    public float valleyY = 0f;

    [Tooltip("World-space Y height at or above which the player is fully exposed (exposure 1).")]
    public float ridgeY = 25f;

    [Tooltip("How long (in seconds) exposure takes to catch up to its target. Smooths out brief altitude blips so walking under one tree doesn't flicker the mix.")]
    public float exposureSmoothTime = 2.0f;

    [Header("Exposure from sky cover (optional)")]
    [Tooltip("When on, a raycast straight up checks whether the player is under cover (e.g. tree canopy), pulling exposure toward sheltered even at ridge altitude.")]
    public bool useSkyCheck = false;

    [Tooltip("Layers the upward sky-check raycast can hit (set this to whatever layer your tree canopies are on).")]
    public LayerMask skyBlockers;

    [Tooltip("How far up the sky-check raycast reaches, in meters.")]
    public float skyCheckDistance = 30f;

    [Tooltip("How strongly being under cover pulls exposure toward sheltered. 0 = no effect, 1 = fully sheltered regardless of altitude.")]
    [Range(0f, 1f)]
    public float skyCheckWeight = 0.4f;

    [Header("Breathing / drift")]
    [Tooltip("How much each bed's volume gently rises and falls over time, as a fraction of its max volume.")]
    public float driftAmount = 0.18f;

    [Tooltip("Speed of the sheltered bed's volume drift. Deliberately slow — this is a gentle breathing effect, not a tremolo.")]
    public float driftSpeedSheltered = 0.045f;

    [Tooltip("Speed of the exposed bed's volume drift.")]
    public float driftSpeedExposed = 0.031f;

    [Header("Master")]
    [Tooltip("Overall volume multiplier applied to both beds.")]
    [Range(0f, 1f)]
    public float masterVolume = 1f;

    [Header("Debug")]
    [Tooltip("Shows an on-screen readout of exposure and volumes, for tuning valleyY/ridgeY while playing.")]
    public bool showDebugOverlay = false;

    [Tooltip("Key that toggles the debug overlay on/off.")]
    public Key toggleDebugKey = Key.F9;

    // The two always-on AudioSources this script creates in Awake — see CreateBedAudioSource.
    private AudioSource shelteredSource;
    private AudioSource exposedSource;

    // SmoothDamp needs a persistent velocity reference between calls; this is that.
    private float exposureVelocity;

    // The altitude/sky-based exposure, after smoothing but BEFORE any zone override is applied.
    private float smoothedAltitudeExposure;

    // The final exposure value everything (volumes, WindGustPlayer) actually uses — a blend
    // of smoothedAltitudeExposure and any active zone override. Backing field for Exposure.
    private float exposureResult;

    // --- Zone override state ---
    // overrideWeight is 0 when fully altitude-driven and 1 when fully overridden; it eases
    // toward overrideWeightTarget over time, which is what makes entering/exiting a zone a
    // smooth blend instead of a hard cut. See SetExposureOverride/ClearExposureOverride.
    private float overrideValue;
    private float overrideWeight;
    private float overrideWeightTarget;
    private float overrideBlendRate = 1f;

    // Raw (pre-smoothing) values, kept around only so the debug overlay can show them.
    private float lastRawExposure;
    private bool lastSkyBlocked;

    // The blended exposure (0 = fully sheltered, 1 = fully exposed) everything downstream —
    // volumes here, and WindGustPlayer elsewhere — should read.
    public float Exposure => exposureResult;

    private void Awake()
    {
        if (player == null)
        {
            player = FindPlayerByTag();
        }

        // Both beds are created here instead of being dragged into the Inspector by hand, and
        // both start playing immediately and never stop — from here on, ONLY their Volume is
        // ever touched. That's what makes the crossfade seamless: there's no Play()/Stop()
        // call to cause a pop or a restart-from-the-beginning glitch.
        shelteredSource = CreateBedAudioSource("Bed_Sheltered", shelteredBed);
        exposedSource = CreateBedAudioSource("Bed_Exposed", exposedBed);
    }

    private Transform FindPlayerByTag()
    {
        try
        {
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found == null)
            {
                Debug.LogWarning("AmbienceDirector: no GameObject tagged 'Player' found in the scene. Assign the Player field by hand, or tag your player GameObject 'Player'.");
                return null;
            }

            return found.transform;
        }
        catch (UnityException)
        {
            // FindGameObjectWithTag throws if the 'Player' tag doesn't exist in the project at
            // all (Project Settings > Tags and Layers). Extremely unlikely since it's one of
            // Unity's built-in tags, but guarded so a missing tag can't take down Awake().
            Debug.LogWarning("AmbienceDirector: the 'Player' tag doesn't exist in this project. Assign the Player field in the Inspector instead.");
            return null;
        }
    }

    private AudioSource CreateBedAudioSource(string childName, AudioClip clip)
    {
        GameObject go = new GameObject(childName);
        go.transform.SetParent(transform, false);

        AudioSource source = go.AddComponent<AudioSource>();
        source.SetKind(SoundKind.Nature);
        source.loop = true;
        source.playOnAwake = true;
        source.spatialBlend = 0f; // 2D — ambience should surround the player, not come from a point
        source.volume = 0f; // starts silent; Update() drives the real volume every frame

        if (clip != null)
        {
            source.clip = clip;
            source.Play();
        }
        else
        {
            Debug.LogWarning($"AmbienceDirector: no clip assigned for '{childName}' — that bed will stay silent until you assign one.");
        }

        return source;
    }

    private void Update()
    {
        HandleDebugToggle();

        if (player == null) return;

        UpdateExposure();
        UpdateVolumes();
    }

    private void HandleDebugToggle()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb[toggleDebugKey].wasPressedThisFrame)
        {
            showDebugOverlay = !showDebugOverlay;
        }
    }

    private void UpdateExposure()
    {
        float altitude01 = Mathf.InverseLerp(valleyY, ridgeY, player.position.y);

        float rawExposure;
        if (useSkyCheck)
        {
            lastSkyBlocked = Physics.Raycast(player.position, Vector3.up, skyCheckDistance, skyBlockers);
            // Being under cover pulls exposure DOWN toward sheltered, scaled by skyCheckWeight —
            // it doesn't override altitude entirely, since a gap in a thin canopy shouldn't feel
            // identical to standing in a cave.
            rawExposure = lastSkyBlocked ? altitude01 * (1f - skyCheckWeight) : altitude01;
        }
        else
        {
            lastSkyBlocked = false;
            rawExposure = altitude01;
        }

        lastRawExposure = rawExposure;

        // SmoothDamp (not Lerp) so short blips — like ducking under one tree — settle out
        // smoothly instead of yanking the crossfade back and forth every frame.
        smoothedAltitudeExposure = Mathf.SmoothDamp(smoothedAltitudeExposure, rawExposure, ref exposureVelocity, exposureSmoothTime);

        // Ease the override weight toward whatever SetExposureOverride/ClearExposureOverride
        // last requested, at the rate that call specified.
        overrideWeight = Mathf.MoveTowards(overrideWeight, overrideWeightTarget, overrideBlendRate * Time.deltaTime);

        exposureResult = Mathf.Lerp(smoothedAltitudeExposure, overrideValue, overrideWeight);
    }

    private void UpdateVolumes()
    {
        // Equal-power crossfade: using sqrt(1-x) and sqrt(x) (rather than plain 1-x and x)
        // keeps combined perceived loudness roughly constant through the middle of the fade.
        // A linear crossfade noticeably DIPS in loudness around the halfway point, because the
        // two beds are uncorrelated sounds rather than the same waveform fading into itself.
        float shelteredGain = Mathf.Sqrt(1f - exposureResult);
        float exposedGain = Mathf.Sqrt(exposureResult);

        // Slow volume "breathing" so each bed feels alive instead of a static drone. The two
        // beds use different phases (0 and half a cycle, i.e. Mathf.PI, apart) so they swell
        // and fade independently instead of pulsing in sync.
        float shelteredDrift = 1f + Mathf.Sin(Time.time * driftSpeedSheltered * 2f * Mathf.PI) * driftAmount;
        float exposedDrift = 1f + Mathf.Sin(Time.time * driftSpeedExposed * 2f * Mathf.PI + Mathf.PI) * driftAmount;

        float shelteredVolume = Mathf.Max(0f, shelteredGain * shelteredDrift) * shelteredMaxVolume * masterVolume;
        float exposedVolume = Mathf.Max(0f, exposedGain * exposedDrift) * exposedMaxVolume * masterVolume;

        if (shelteredSource != null) shelteredSource.volume = shelteredVolume;
        if (exposedSource != null) exposedSource.volume = exposedVolume;
    }

    // Forces exposure toward 'value' instead of the altitude calculation, easing in over
    // blendTime seconds. Intended for an AmbienceZone (or similar) to call on trigger enter.
    public void SetExposureOverride(float value, float blendTime)
    {
        overrideValue = Mathf.Clamp01(value);
        overrideWeightTarget = 1f;
        overrideBlendRate = ComputeBlendRate(blendTime);
    }

    // Releases the override, easing back to the altitude calculation over blendTime seconds.
    public void ClearExposureOverride(float blendTime)
    {
        overrideWeightTarget = 0f;
        overrideBlendRate = ComputeBlendRate(blendTime);
    }

    private static float ComputeBlendRate(float blendTime)
    {
        // "Rate" here means how fast overrideWeight moves per second (via MoveTowards) to
        // cover the full 0-to-1 (or 1-to-0) distance in exactly blendTime seconds.
        return blendTime > 0f ? 1f / blendTime : float.MaxValue;
    }

    private void OnGUI()
    {
        if (!showDebugOverlay) return;

        GUILayout.BeginArea(new Rect(10, 10, 360, 190), GUI.skin.box);
        GUILayout.Label("Ambience Director Debug (toggle: " + toggleDebugKey + ")");
        GUILayout.Label($"Player Y: {(player != null ? player.position.y.ToString("F1") : "no player assigned")}");
        GUILayout.Label($"Raw exposure: {lastRawExposure:F2}");
        GUILayout.Label($"Smoothed altitude exposure: {smoothedAltitudeExposure:F2}");
        GUILayout.Label($"Final exposure (incl. override): {exposureResult:F2}");
        GUILayout.Label($"Sheltered bed volume: {(shelteredSource != null ? shelteredSource.volume : 0f):F2}");
        GUILayout.Label($"Exposed bed volume: {(exposedSource != null ? exposedSource.volume : 0f):F2}");
        GUILayout.Label($"Zone override: {(overrideWeight > 0.001f ? $"active (weight {overrideWeight:F2}, value {overrideValue:F2})" : "inactive")}");
        GUILayout.Label($"Sky check: {(useSkyCheck ? (lastSkyBlocked ? "blocked (under cover)" : "clear") : "disabled")}");
        GUILayout.EndArea();
    }
}
