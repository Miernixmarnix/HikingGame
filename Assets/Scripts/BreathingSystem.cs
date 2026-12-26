using UnityEngine;

// Attach this to the Player GameObject, alongside PlayerMovement.
// At rest a calm breath loops quietly. Who runs until the stamina gets low is out of breath: then the recordings of
// Assets/Resources/Player Voice play, in and out by turns, fast and strong when exhausted and slower while recovering.
// High on the mountain (Strain) the heavy loop fades in, because that goes on for minutes.
public class BreathingSystem : MonoBehaviour
{
    [Header("Audio Sources")]
    // Both loop all the time (Loop and Play On Awake checked). Only their volume changes, so nothing pops.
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

    // Fades every breath out while a story moment plays its own breathing.
    public bool Muted { get; set; }

    // How out of breath the player is without sprinting, from 0 to 1. ClimbEffects uses it on the mountain.
    public float Strain { get; set; }

    // Out of breath from running, from 0 to 1.
    public float Tired { get; private set; }

    private PlayerMovement playerMovement;
    private PlayerThoughts mouth;
    private AudioClip lastIn, lastOut;
    private float nextBreath;
    private bool breatheOut;

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();

        if (calmSource == null || heavySource == null)
        {
            Debug.LogError("BreathingSystem needs both Calm Source and Heavy Source assigned in the Inspector.");
            return;
        }

        calmSource.SetKind(SoundKind.Effort);
        heavySource.SetKind(SoundKind.Effort);

        // Nobody arrives out of breath.
        heavySource.volume = 0f;
    }

    private void Update()
    {
        if (calmSource == null || heavySource == null) return;

        PlayerVoice voice = PlayerVoice.Current;
        bool recorded = voice != null && voice.breathIn != null && voice.breathIn.Length > 0 && voice.breathOut != null && voice.breathOut.Length > 0;
        if (recorded) Pant(voice);
        else Tired = playerMovement.IsSprinting ? 1f : 0f;

        // One mouth: the loops are silent while the player pants, yawns or says something.
        bool quiet = Muted || recorded && (Tired > 0.01f || mouth != null && mouth.IsBusy);
        float heavy = recorded ? Strain : Mathf.Max(Strain, Tired);
        calmSource.volume = Mathf.MoveTowards(calmSource.volume, quiet ? 0f : calmVolume * (1f - heavy), fadeSpeed * Time.deltaTime);
        heavySource.volume = Mathf.MoveTowards(heavySource.volume, quiet ? 0f : heavyVolume * heavy, fadeSpeed * Time.deltaTime);
    }

    private void Pant(PlayerVoice voice)
    {
        // Running builds it up, and it goes away with the stamina that comes back.
        float left = playerMovement.CurrentStamina / playerMovement.maxStamina;
        float goal = playerMovement.IsSprinting ? Mathf.InverseLerp(voice.staminaLeft.x, voice.staminaLeft.y, left) : Mathf.Min(Tired, Mathf.InverseLerp(0.97f, voice.staminaLeft.y, left));
        Tired = Mathf.MoveTowards(Tired, goal, Time.deltaTime * (goal > Tired ? 1.2f : 0.7f));

        if (Muted)
        {
            if (mouth != null) mouth.Hush();
            return;
        }
        if (Tired <= 0.04f)
        {
            breatheOut = false;
            return;
        }
        if (Time.time < nextBreath) return;

        if (mouth == null) mouth = PlayerThoughts.Of(playerMovement);
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(breatheOut ? voice.breathOut : voice.breathIn, breatheOut ? lastOut : lastIn);
        float seconds = Mathf.Lerp(voice.breathSeconds.x, voice.breathSeconds.y, Tired) * Random.Range(0.93f, 1.07f) * (breatheOut ? 1.06f : 0.94f);
        float volume = voice.breathVolume * Mathf.Lerp(0.18f, 1f, Tired) * Random.Range(0.88f, 1.08f);
        if (!mouth.Play(clip, PlayerThoughts.Rank.Breath, volume, Mathf.Lerp(0.94f, 1.07f, Tired) * Random.Range(0.965f, 1.035f), seconds))
        {
            nextBreath = Time.time + 0.25f;
            breatheOut = false;
            return;
        }
        if (breatheOut) lastOut = clip;
        else lastIn = clip;
        nextBreath = Time.time + seconds + (breatheOut ? Mathf.Lerp(0.6f, 0.08f, Tired) : 0.05f) * Random.Range(0.8f, 1.25f) + 0.03f;
        breatheOut = !breatheOut;
    }

    // The start menu switches this off.
    private void OnDisable()
    {
        Tired = 0f;
        if (mouth != null) mouth.Hush();
    }
}
