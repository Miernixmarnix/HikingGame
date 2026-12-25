using System.Collections;
using UnityEngine;

// The beginning of a scene, seen through the player's eyes: darkness, a few heavy blinks while
// lying on the ground, then sitting up and getting to their feet. The player starts wherever the
// Player object stands in the scene, and wakes up looking the way it faces.
//
// It only plays when the player arrives here for the first time, not when a save is continued.
// Trailhead > Create Night Scene adds this object and fills in the references.
public class WakeUpSequence : MonoBehaviour
{
    [Tooltip("Seconds of darkness before the eyes open.")]
    public float darkness = 2f;

    [Tooltip("1 = normal. 2 gets up twice as fast.")]
    [Range(0.3f, 3f)] public float speed = 1f;

    [Header("References")]
    public PlayerMovement player;
    public CameraController cameraController;
    public SaveSystem saveSystem;
    public VisionMask vision;

    [Tooltip("Crosshair and stamina bar, hidden until the player is on their feet.")]
    public Canvas hud;

    // How far the eyelids are open at a moment in seconds. 0 = closed, 1 = wide open.
    private static readonly Vector2[] Blinks =
    {
        new Vector2(0f, 0f), new Vector2(0.7f, 0.16f), new Vector2(1.1f, 0.12f), new Vector2(1.5f, 0f),
        new Vector2(2.1f, 0f), new Vector2(2.9f, 0.38f), new Vector2(3.4f, 0.32f), new Vector2(3.75f, 0f),
        new Vector2(4.1f, 0f), new Vector2(4.8f, 0.6f), new Vector2(5.4f, 0.55f), new Vector2(5.55f, 0f),
        new Vector2(5.7f, 0f), new Vector2(6.4f, 1f),
    };

    private struct Pose
    {
        public float time, height, nod, turn, tilt;

        // height: meters below standing eye level. nod: degrees, negative looks up.
        public Pose(float time, float height, float nod, float turn, float tilt)
        {
            this.time = time; this.height = height; this.nod = nod; this.turn = turn; this.tilt = tilt;
        }
    }

    private static readonly Pose[] GettingUp =
    {
        new Pose(0f, -1.1f, -62f, 0f, 14f),     // on their back, looking at the sky
        new Pose(5.8f, -1.1f, -58f, 4f, 10f),
        new Pose(7.6f, -0.75f, 6f, 0f, -4f),    // sits up
        new Pose(8.6f, -0.75f, 2f, -24f, -2f),  // looks around, confused
        new Pose(9.9f, -0.75f, 4f, 20f, 2f),
        new Pose(10.7f, -0.7f, 24f, 4f, 5f),    // leans forward to push off
        new Pose(11.8f, -0.25f, 20f, 0f, -5f),  // one knee
        new Pose(12.7f, 0.03f, 4f, 0f, 1.5f),
        new Pose(13.3f, 0f, 0f, 0f, 0f),        // standing
    };

    private void Awake()
    {
        AudioListener.pause = false;
        vision.SetBlack();
    }

    private IEnumerator Start()
    {
        // The save is loaded in this same frame, so look at the result in the next one.
        saveSystem.Suspended = true;
        yield return null;

        if (!saveSystem.RestoredPosition) yield return WakeUp();
        Finish();
        if (saveSystem.RestoredPosition) yield return FadeIn();
    }

    // Continuing a hike: the player can already move while the black fades away.
    private IEnumerator FadeIn()
    {
        Color black = vision.color;
        vision.SetBlack();
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.deltaTime, 0.05f) / 1.2f)
        {
            vision.color = new Color(black.r, black.g, black.b, 1f - Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        vision.SetOpening(VisionMask.FullyOpen);
        vision.color = black;
    }

    private IEnumerator WakeUp()
    {
        player.ControlFactor = 0f;
        cameraController.LookLocked = true;
        cameraController.Pitch = 0f;
        if (hud != null) hud.enabled = false;
        ApplyPose(0f);

        // The sounds of the night come first.
        for (float time = 0f; time < darkness; time += Time.deltaTime)
        {
            AudioListener.volume = GameSettings.MasterVolume * GameSettings.MasterVolume * time / darkness;
            yield return null;
        }
        GameSettings.ApplyVolume();

        float end = GettingUp[GettingUp.Length - 1].time;
        for (float time = 0f; time < end; time += Time.deltaTime * speed)
        {
            // Eyelids: a very wide oval, so only the top and bottom come together.
            float lids = EyesOpen(time);
            vision.SetOpening(lids >= 1f ? VisionMask.FullyOpen : new Vector2(Mathf.Lerp(1.3f, 3f, lids), lids * 1.8f));
            ApplyPose(time);
            yield return null;
        }
    }

    private void Finish()
    {
        vision.SetOpening(VisionMask.FullyOpen);
        cameraController.EffectOffset = Vector3.zero;
        cameraController.EffectAngles = Vector3.zero;
        cameraController.LookLocked = false;
        player.ControlFactor = 1f;
        if (hud != null) hud.enabled = true;
        saveSystem.Suspended = false;
    }

    private static float EyesOpen(float time)
    {
        for (int i = 1; i < Blinks.Length; i++)
        {
            if (time < Blinks[i].x) return Mathf.SmoothStep(Blinks[i - 1].y, Blinks[i].y, Mathf.InverseLerp(Blinks[i - 1].x, Blinks[i].x, time));
        }
        return 1f;
    }

    private void ApplyPose(float time)
    {
        int next = 1;
        while (next < GettingUp.Length - 1 && time > GettingUp[next].time) next++;
        Pose a = GettingUp[next - 1], b = GettingUp[next];
        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.time, b.time, time));

        cameraController.EffectOffset = Vector3.up * Mathf.Lerp(a.height, b.height, t);
        cameraController.EffectAngles = new Vector3(Mathf.Lerp(a.nod, b.nod, t), Mathf.Lerp(a.turn, b.turn, t), Mathf.Lerp(a.tilt, b.tilt, t));
    }
}
