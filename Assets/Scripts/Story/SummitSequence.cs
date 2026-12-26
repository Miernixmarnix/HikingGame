using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// The end of the day: at the top the player sees the view for a moment and faints, and the next scene
// begins (see WakeUpSequence). How tired the player gets on the way up is in ClimbEffects.
// Trailhead > Setup Summit Ending adds this object and fills in the references.
public class SummitSequence : MonoBehaviour
{
    [Header("When")]
    [Tooltip("Meters from the end of the trail at which it starts.")]
    public float triggerDistance = 4.5f;

    [Tooltip("Seconds the player sees the view before fainting.")]
    [Range(0f, 10f)] public float faintDelay = 0.6f;

    [Header("Fainting")]
    [Tooltip("Seconds from the first wobble until everything is black.")]
    [Range(0.2f, 5f)] public float fallSeconds = 0.9f;

    public AudioClip panicBreathing;
    [Range(0f, 1f)] public float panicVolume = 0.9f;

    [Header("Afterwards")]
    [Tooltip("Seconds of silence and darkness.")]
    public float blackDuration = 2.5f;

    [Tooltip("Must be in the build's scene list.")]
    public string nextScene = "NightHikingScene";

    [Header("References")]
    public PlayerMovement player;
    public CameraController cameraController;
    public BreathingSystem breathing;
    public SaveSystem saveSystem;
    public VisionMask vision;
    public ClimbEffects climb;

    [Tooltip("Crosshair and stamina bar, hidden once the screen is black.")]
    public Canvas hud;

    // Someone who continues a hike at the top gets a moment to look around first.
    private const float AfterLoading = 2f;

    private void Awake()
    {
        AudioListener.pause = false;
        vision.SetOpening(VisionMask.FullyOpen);
    }

    private IEnumerator Start()
    {
        // Looked up here, because Build Trail replaces this object every time.
        TrailOutput trail = FindAnyObjectByType<TrailOutput>();
        if (trail == null || trail.route.Count == 0)
        {
            Debug.LogWarning("SummitSequence: there is no trail, so the ending can't start.", this);
            yield break;
        }

        while (StartMenu.IsOpen) yield return null;
        yield return new WaitForSeconds(AfterLoading);

        // The route is on the ground and the player's position is about a meter above it.
        Vector3 summit = trail.route[trail.route.Count - 1] + Vector3.up;
        while (!player.IsGrounded || Vector3.Distance(player.transform.position, summit) > triggerDistance) yield return null;

        yield return Faint();

        // Every sound stops at once.
        vision.SetBlack();
        AudioListener.pause = true;
        if (hud != null) hud.enabled = false;
        saveSystem.SaveForScene(nextScene);
        yield return new WaitForSeconds(blackDuration);
        SceneManager.LoadScene(nextScene);
    }

    private IEnumerator Faint()
    {
        climb.Fainting = true;
        breathing.Muted = true;
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.SetKind(SoundKind.Effort);
        source.clip = panicBreathing;
        source.loop = true;
        source.volume = 0f;
        source.Play();

        // A blink that was busy opens again, and the legs already stop.
        Vector3 angles = cameraController.EffectAngles;
        for (float time = 0f; time < faintDelay; time += Time.deltaTime)
        {
            float t = time / faintDelay;
            source.volume = panicVolume * t;
            player.ControlFactor = 1f - 0.7f * t;
            ClimbEffects.SetEyelids(vision, 0f);
            yield return null;
        }

        cameraController.LookLocked = true;
        for (float time = 0f; time < fallSeconds; time += Time.deltaTime)
        {
            float t = time / fallSeconds, fall = t * t;
            source.pitch = 1f + 0.3f * t;
            player.ControlFactor = 0.3f * (1f - t);
            cameraController.EffectOffset = new Vector3(0.25f * fall, -0.95f * fall, 0f);
            cameraController.EffectAngles = Vector3.Lerp(angles, new Vector3(-6f, 5f, 38f), fall);
            ClimbEffects.SetEyelids(vision, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, t)));
            yield return null;
        }

        player.ControlFactor = 0f;
    }
}
