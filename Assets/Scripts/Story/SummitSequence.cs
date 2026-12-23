using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// The end of the day: at the end of the trail the player can't catch their breath, everything goes
// black, and the next scene begins (see WakeUpSequence).
// Trailhead > Setup Summit Ending adds this object and fills in the references.
public class SummitSequence : MonoBehaviour
{
    [Header("When")]
    [Tooltip("Meters from the end of the trail at which it starts.")]
    public float triggerDistance = 3f;

    [Tooltip("Seconds the player can enjoy the view before it starts.")]
    public float calmBefore = 2.5f;

    [Header("Panic")]
    [Tooltip("Seconds from the first heavy breath until everything goes black.")]
    public float panicDuration = 9f;

    public AudioClip panicBreathing;
    [Range(0f, 1f)] public float panicVolume = 0.9f;

    [Tooltip("How fast the breathing is played at the start and right before the end.")]
    public Vector2 breathingSpeed = new Vector2(1f, 1.5f);

    [Tooltip("How strongly the view moves with every breath. 0 = not at all.")]
    [Range(0f, 2f)] public float shakiness = 1f;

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

    [Tooltip("Crosshair and stamina bar, hidden once the screen is black.")]
    public Canvas hud;

    private const float BreathsPerSecond = 0.73f; // how fast the view moves at normal breathing speed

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

        // The route is on the ground and the player's position is about a meter above it.
        Vector3 summit = trail.route[trail.route.Count - 1] + Vector3.up;
        while (!player.IsGrounded || Vector3.Distance(player.transform.position, summit) > triggerDistance) yield return null;

        yield return new WaitForSeconds(calmBefore);
        yield return Panic();

        // Snap: no fade, and every sound stops at once.
        vision.SetBlack();
        AudioListener.pause = true;
        if (hud != null) hud.enabled = false;
        saveSystem.SaveForScene(nextScene);
        yield return new WaitForSeconds(blackDuration);
        SceneManager.LoadScene(nextScene);
    }

    private IEnumerator Panic()
    {
        breathing.Muted = true;
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = panicBreathing;
        source.loop = true;
        source.volume = 0f;
        source.Play();

        float breath = 0f;
        for (float time = 0f; time < panicDuration; time += Time.deltaTime)
        {
            float progress = time / panicDuration;
            float strength = Mathf.SmoothStep(0f, 1f, progress);
            float speed = Mathf.Lerp(breathingSpeed.x, breathingSpeed.y, progress);
            source.volume = panicVolume * Mathf.Clamp01(progress * 3f);
            source.pitch = speed;

            // The legs give up first, looking around stays possible until the end.
            player.ControlFactor = Mathf.Clamp01(1f - progress * 3f) * 0.6f;

            breath += Time.deltaTime * speed * BreathsPerSecond * Mathf.PI * 2f;
            float inhale = Mathf.Sin(breath);
            float sway = Mathf.PerlinNoise(time * 0.8f, 3f) - 0.5f;
            float wobble = shakiness * strength;
            cameraController.EffectOffset = new Vector3(sway * 0.12f, inhale * 0.035f - 0.25f * strength, 0f) * wobble;
            cameraController.EffectAngles = new Vector3(inhale * 1.6f, sway * 4f, sway * 9f) * wobble;
            cameraController.EffectFieldOfView = (-14f * strength + inhale * 2f) * shakiness * strength;

            // Tunnel vision, pulsing with every breath.
            float open = Mathf.Lerp(1.6f, 0.5f, strength) + inhale * 0.08f * strength;
            vision.SetOpening(new Vector2(open, open));
            yield return null;
        }

        player.ControlFactor = 0f;
        cameraController.LookLocked = true;
    }
}
