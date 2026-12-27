using UnityEngine;

// Attach this to the Player GameObject, alongside PlayerMovement.
// At rest a calm breath loops quietly, also while running. Once in a few times that the stamina is completely gone the
// player is softly out of breath, with the recordings of Assets/Resources/Player Voice. How often is set there too.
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

    // How far he still is in those breaths, from 1 to 0.
    public float Tired { get; private set; }

    private PlayerMovement playerMovement;
    private PlayerThoughts mouth;
    private AudioClip lastIn, lastOut;
    private float nextBreath;
    private int breathsToGo, breathsAtStart = 1;
    private bool rested = true;

    // Goes on in the next scene.
    private static int timesEmpty, emptyNeeded;
    private static float quietUntil;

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

    // He is a hiker, and in good shape: only once in a few times that the stamina is completely gone he is heard.
    private void OnRanOut()
    {
        if (!rested || !CoopGame.HasOwnVoice) return;
        rested = false;
        timesEmpty++;
        PlayerVoice voice = PlayerVoice.Current;
        if (voice == null) return;
        if (emptyNeeded == 0) emptyNeeded = Random.Range(voice.breathEvery.x, voice.breathEvery.y + 1);
        if (timesEmpty < emptyNeeded || Time.time < quietUntil || Muted) return;
        if (mouth == null) mouth = PlayerThoughts.Of(playerMovement);
        if (mouth.IsBusy || mouth.IsSpeaking || SignLook.IsLooking) return; // another time

        breathsToGo = breathsAtStart = voice.breaths * 2;
        nextBreath = Time.time;
        timesEmpty = emptyNeeded = 0;
        quietUntil = Time.time + voice.breathPause;
    }

    private void Pant(PlayerVoice voice)
    {
        if (playerMovement.CurrentStamina >= playerMovement.maxStamina * voice.restedAt) rested = true;
        Tired = breathsToGo > 0 ? (float)breathsToGo / breathsAtStart : Mathf.MoveTowards(Tired, 0f, Time.deltaTime * 0.7f);
        if (breathsToGo == 0 || Time.time < nextBreath) return;
        if (Muted)
        {
            Stop();
            return;
        }

        bool breatheOut = breathsToGo % 2 == 1;
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(breatheOut ? voice.breathOut : voice.breathIn, breatheOut ? lastOut : lastIn);
        float seconds = Mathf.Lerp(voice.breathSeconds.y, voice.breathSeconds.x, Tired) * Random.Range(0.93f, 1.07f) * (breatheOut ? 1.06f : 0.94f);
        float volume = voice.breathVolume * Mathf.Lerp(0.5f, 1f, Tired) * Random.Range(0.9f, 1.05f);
        if (!mouth.Play(clip, PlayerThoughts.Rank.Breath, volume, Random.Range(0.965f, 1.035f), seconds))
        {
            breathsToGo = 0; // something more important is said, and it doesn't go on after that
            return;
        }
        if (breatheOut) lastOut = clip;
        else lastIn = clip;
        nextBreath = Time.time + seconds + (breatheOut ? 0.3f : 0.05f) * Random.Range(0.8f, 1.25f) + 0.03f;
        breathsToGo--;
    }

    private void Stop()
    {
        breathsToGo = 0;
        if (mouth != null) mouth.Hush();
    }

    private void OnEnable() => playerMovement.RanOut += OnRanOut;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        timesEmpty = emptyNeeded = 0;
        quietUntil = 0f;
    }

    // The start menu switches this off.
    private void OnDisable()
    {
        playerMovement.RanOut -= OnRanOut;
        Tired = 0f;
        Stop();
    }
}
