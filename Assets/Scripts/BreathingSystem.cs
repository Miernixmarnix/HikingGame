using UnityEngine;

// Attach this to the Player GameObject, alongside PlayerMovement.
// Crossfades between two ALWAYS-PLAYING looping AudioSources — Calm and Heavy breathing —
// based on whether the player is sprinting. Only their Volume is touched; neither source is
// ever started or stopped, which is what makes the fade smooth instead of a hard cut/pop.
public class BreathingSystem : MonoBehaviour
{
    [Header("Audio Sources")]
    // Drag two AudioSources here (see setup notes). Each needs its breathing clip assigned,
    // with Loop and Play On Awake both checked, so they're already looping quietly in the
    // background before this script ever touches them.
    public AudioSource calmSource;
    public AudioSource heavySource;

    [Header("Volumes")]
    // The volume each source fades TOWARD when it should be audible.
    public float calmVolume = 0.3f;
    public float heavyVolume = 0.6f;

    [Header("Crossfade")]
    // How fast volume moves toward its target, in volume-units per second.
    // Higher = snappier transition, lower = more gradual.
    public float fadeSpeed = 2f;

    // Fades both sounds out while a story moment plays its own breathing.
    public bool Muted { get; set; }

    // How out of breath the player is without sprinting, from 0 to 1. ClimbEffects uses it on the mountain.
    public float Strain { get; set; }

    private PlayerMovement playerMovement;

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();

        if (calmSource == null || heavySource == null)
        {
            Debug.LogError("BreathingSystem needs both Calm Source and Heavy Source assigned in the Inspector.");
        }
    }

    private void Update()
    {
        if (calmSource == null || heavySource == null) return;

        // Sprinting fades toward Heavy; walking or standing still both fade toward Calm.
        bool isSprinting = playerMovement.IsSprinting;
        float calmTarget = isSprinting || Muted ? 0f : calmVolume * (1f - Strain);
        float heavyTarget = Muted ? 0f : heavyVolume * (isSprinting ? 1f : Strain);

        // MoveTowards steps volume toward its target at a constant rate and stops exactly
        // there — unlike Lerp, it actually reaches the target instead of endlessly approaching it.
        calmSource.volume = Mathf.MoveTowards(calmSource.volume, calmTarget, fadeSpeed * Time.deltaTime);
        heavySource.volume = Mathf.MoveTowards(heavySource.volume, heavyTarget, fadeSpeed * Time.deltaTime);
    }
}
