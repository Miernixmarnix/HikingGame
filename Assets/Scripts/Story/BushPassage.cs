using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// A way through dense bushes to another scene. The player just walks in: leaves brush past, it gets dark for a
// moment, and they come out of the bushes on the other side. It looks into the bushes, from where the leaves begin.
// Trailhead > Aruba > Build Parking Lot and Build Spooky Trail place one on each side.
[DefaultExecutionOrder(50)] // after PlayerMovement
public class BushPassage : MonoBehaviour
{
    [Header("Where to")]
    [Tooltip("Must be in the build's scene list.")]
    public string nextScene;
    [Tooltip("The name of the passage there.")]
    public string nextEntrance;

    [Header("How")]
    [Tooltip("Meters into the leaves at which it begins.")]
    public float depth = 0.9f;
    [Tooltip("Seconds until it is dark.")]
    [Range(0.2f, 3f)] public float seconds = 0.55f;
    [Tooltip("The bushes slow the player down to this part of their speed.")]
    [Range(0.1f, 1f)] public float slowdown = 0.5f;
    [Tooltip("The other scene is made ready in the background when the player is this near, in meters. So there is no waiting in the dark.")]
    public float prepareWithin = 9f;
    [Range(0f, 1f)] public float volume = 0.55f;

    [Header("On the way to the trail")]
    [Tooltip("Closed until the player has the backpack. The Gear Gate in front of it stops them and tells why.")]
    public bool needsBackpack;
    [Tooltip("What the player says on the other side, the first time in a hike that they go through.")]
    public ThoughtBorder.Line firstTime;
    [Tooltip("The save remembers it under this name.")]
    public string onceAs;

    [Header("References")]
    public PlayerMovement player;
    public CameraController cameraController;
    public SaveSystem saveSystem;
    public ArrivalFade fade;
    public Mesh[] twigs;
    public Material material;
    public AudioClip[] rustles;

    // True in the first moments after coming out of the bushes.
    public static bool JustPassed { get; private set; }

    private const float HalfWidth = 1.4f, Outside = -0.7f; // meters
    private const int TwigCount = 16;

    private static ThoughtBorder.Line toSay; // in the next scene
    private static bool afterFriend;         // the friend says his line first
    private const float Beside = 0.55f;      // meters from the middle, for two
    private Inventory inventory;
    private AsyncOperation next;
    private bool ready, armed, leaving, wasAway, waits;

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        JustPassed = false;
        toSay = null;
        afterFriend = false;
    }

    private IEnumerator Start()
    {
        inventory = FindAnyObjectByType<Inventory>();
        while (!saveSystem.IsLoaded) yield return null;

        // Someone who saved while standing in the leaves begins in front of them too.
        bool arrived = saveSystem.Entrance == name;
        if (arrived || Place().z > depth - 0.4f && IsInFront()) StandInTheLeaves();
        armed = wasAway = !arrived;
        ready = true;
        if (!arrived)
        {
            JustPassed = false;
            yield break;
        }

        yield return Brush(0.8f);
        JustPassed = false;
        yield return SayIt();
    }

    private IEnumerator SayIt()
    {
        ThoughtBorder.Line line = toSay;
        toSay = null;
        if (line == null) yield break;
        PlayerThoughts thoughts = PlayerThoughts.Of(player);
        if (!CoopGame.IsConnected)
        {
            line.Say(thoughts, 1f);
            yield break;
        }
        // First until the friend begins, and then until he is done. Not forever: he may be gone, or far away already.
        for (float t = 0f; afterFriend && t < 5f && !CoopGame.FriendSpeaks; t += Time.deltaTime) yield return null;
        for (float t = 0f; t < 10f && !line.SayOrShow(thoughts, 1f, 3f); t += Time.deltaTime) yield return null;
    }

    private Vector3 Place() => transform.InverseTransformPoint(player.transform.position);
    private bool IsInFront() => Mathf.Abs(Place().x) < HalfWidth && Mathf.Abs(Place().y) < 3f;

    private void StandInTheLeaves()
    {
        // Two come out next to each other. The host is on the left.
        float side = !CoopGame.IsConnected ? 0f : CoopGame.IsHost ? Beside : -Beside;
        Vector3 spot = transform.TransformPoint(side, 0f, 0.1f);
        if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 6f, LayerMask.GetMask("Ground"))) spot = ground.point;
        spot += Vector3.up * 1.03f;
        Quaternion turn = Quaternion.LookRotation(-transform.forward);
        player.transform.SetPositionAndRotation(spot, turn);
        Rigidbody body = player.GetComponent<Rigidbody>();
        body.position = spot;
        body.rotation = turn;
        cameraController.Pitch = 0f;
    }

    private void Update()
    {
        if (!ready || leaving) return;
        if (CoopGame.IsGuest && CoopGame.PassNow)
        {
            // Also when he just stepped out of the leaves again, because the host is on his way already.
            if (Place().magnitude < prepareWithin) StartCoroutine(Pass());
            return;
        }
        if (needsBackpack && !inventory.HasBackpack) return;
        Vector3 place = Place();
        float away = new Vector2(place.x, place.z).magnitude;

        // After coming out they can only go back in on purpose, not by a key that is still held down.
        if (place.z < Outside || !player.IsMoving && !JustPassed) armed = true;
        if (away > prepareWithin + 3f) wasAway = true;
        if (wasAway && away < prepareWithin) Prepare();
        bool inside = armed && place.z > depth && place.z < 5f && IsInFront();
        if (CoopGame.IsConnected) Wait(inside);
        // When the friend left while this player waited, he goes on by himself with the next step.
        else if (inside && (!waits || player.IsMoving))
        {
            waits = false;
            StartCoroutine(Pass());
        }
    }

    // Two hikers go on together: it begins when both are in the leaves, and the host sees when that is.
    private void Wait(bool inside)
    {
        if (inside != waits)
        {
            waits = inside;
            CoopGame.TellAtBushes(inside);
            if (inside && !(CoopGame.FriendAtBushes && CoopGame.IsFriendHere)) CoopNote.Show("Waiting for your friend.");
        }
        if (inside && CoopGame.IsHost && CoopGame.FriendAtBushes && CoopGame.IsFriendHere) StartCoroutine(Pass());
    }

    // Who waits for the friend stays in the leaves, and doesn't come out on the other side of them.
    private void FixedUpdate()
    {
        if (!waits || leaving || !CoopGame.IsConnected) return;
        Rigidbody body = player.GetComponent<Rigidbody>();
        Vector3 place = Place(), speed = transform.InverseTransformDirection(body.linearVelocity);
        if (place.z > depth + 0.4f) speed.z = Mathf.Min(speed.z, 0f);
        if (Mathf.Abs(place.x) > HalfWidth - 0.4f && speed.x * place.x > 0f) speed.x = 0f;
        body.linearVelocity = transform.TransformDirection(speed);
    }

    private void Prepare()
    {
        if (next != null || !Application.CanStreamedLevelBeLoaded(nextScene)) return;
        next = SceneManager.LoadSceneAsync(nextScene);
        next.allowSceneActivation = false;
    }

    // In game time, so the pause menu can stop it halfway.
    private IEnumerator Pass()
    {
        if (!Application.CanStreamedLevelBeLoaded(nextScene))
        {
            Debug.LogWarning($"BushPassage: the scene '{nextScene}' is not in the build list.", this);
            enabled = false;
            yield break;
        }

        leaving = true;
        bool first = !string.IsNullOrEmpty(onceAs) && !saveSystem.IsObjectiveDone(onceAs);
        if (!CoopGame.IsGuest) CoopGame.Pass(first);
        Prepare();
        player.ControlFactor = slowdown;
        Rustle();
        StartCoroutine(Brush(seconds));
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            fade.Darken(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, t)));
            yield return null;
        }
        fade.Darken(1f);
        while (PauseMenu.IsPaused && !CoopGame.IsConnected) yield return null;

        // In the same moment as the friend, also when his computer is slower.
        if (CoopGame.IsConnected)
        {
            while (next.progress < 0.89f) yield return null;
            CoopGame.TellReady();
            for (float t = 0f; t < LongestWait && CoopGame.IsConnected && !CoopGame.FriendIsReady; t += Time.unscaledDeltaTime) yield return null;
        }
        if (CoopGame.IsShared && CoopGame.IsLeaving) yield break; // back to the start menu

        toSay = null;
        afterFriend = CoopGame.IsGuest;
        if (CoopGame.IsGuest) toSay = CoopGame.HostSpeaksFirst ? VoiceLines.Second.afterBushes : null;
        else if (first) toSay = firstTime;
        if (first) saveSystem.SetObjectiveDone(onceAs);
        saveSystem.SaveForScene(nextScene, nextEntrance);
        JustPassed = true;
        next.allowSceneActivation = true;
    }

    private const float LongestWait = 20f; // seconds
    private const float LikeObjects = 0.56f; // the fader of Objects in the Sound Mixer, -5 dB

    // It goes on while the scenes change, and isn't silenced by the darkness.
    private void Rustle()
    {
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(rustles, null);
        if (clip == null) return;
        AudioSource source = new GameObject("Rustling Leaves").AddComponent<AudioSource>();
        DontDestroyOnLoad(source.gameObject);
        source.ignoreListenerVolume = true; // so no mixer, see GameSound
        float sliders = GameSettings.MasterVolume * GameSettings.EffectsVolume;
        source.volume = volume * LikeObjects * sliders * sliders;
        source.clip = clip;
        source.Play();
        Destroy(source.gameObject, clip.length + 0.2f);
    }

    // Twigs that slide past the eyes on both sides.
    private IEnumerator Brush(float duration)
    {
        Transform view = cameraController.transform;
        Transform[] shown = new Transform[TwigCount];
        Vector3[] from = new Vector3[TwigCount], to = new Vector3[TwigCount];
        Quaternion[] turn = new Quaternion[TwigCount];
        for (int i = 0; i < TwigCount; i++)
        {
            GameObject twig = new GameObject("Twig", typeof(MeshFilter), typeof(MeshRenderer));
            twig.GetComponent<MeshFilter>().sharedMesh = twigs[i % twigs.Length];
            MeshRenderer renderer = twig.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shown[i] = twig.transform;
            shown[i].SetParent(view, false);
            float side = i % 2 == 0 ? 1f : -1f, height = Random.Range(-0.5f, 0.5f);
            from[i] = new Vector3(side * Random.Range(0.12f, 0.5f), height * 0.8f, Random.Range(1.1f, 1.5f));
            to[i] = new Vector3(side * Random.Range(0.65f, 0.95f), height * 1.3f, 0.2f);
            turn[i] = Quaternion.Euler(Random.Range(-35f, 35f), side > 0f ? -75f : 75f, Random.Range(-40f, 40f));
            shown[i].localScale = Vector3.zero;
        }

        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            for (int i = 0; i < TwigCount; i++)
            {
                float start = i / (float)TwigCount * 0.55f, own = Mathf.Clamp01((t - start) / 0.45f);
                shown[i].localPosition = Vector3.Lerp(from[i], to[i], own * own);
                shown[i].localRotation = turn[i] * Quaternion.Euler(0f, 0f, (own - 0.5f) * 50f);
                shown[i].localScale = Vector3.one * (own <= 0f || own >= 1f ? 0f : Mathf.Min(1f, own * 5f));
            }
            yield return null;
        }
        foreach (Transform twig in shown) Destroy(twig.gameObject);
    }
}
