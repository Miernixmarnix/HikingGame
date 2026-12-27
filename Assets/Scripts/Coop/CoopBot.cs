#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

// A friend to test with, without a second person: another copy of the game that joins with the real code over the internet and
// presses its own keys. It walks around the parking lot, jogs, jumps, looks around, holds other things, stands still, and now
// and then it leaves and joins again. Trailhead > Co-op > Hike With A Test Bot starts it. It has no window, no sound and its own
// save and options, and the keyboard and mouse of the computer do nothing in it. It isn't in a normal build.
//
// On the command line: -copy name -bot CODE, or -bothost FILE to make a hike and write its code there. -parent ID = stops with
// that program, -stay = never leaves, -pictures FOLDER = what it sees, -still = stands still, -at x,y,z = where
// it begins, -lag, -jitter and -loss = a bad connection, in milliseconds and percent.
public class CoopBot : MonoBehaviour
{
    private const float LeavesAfter = 150f, AwayFor = 6f, Reach = 7f;

    private Keyboard keys;
    private Mouse mouse;
    private KeyboardState pressed;
    private MouseState hand;
    private PlayerMovement player;
    private CameraController view;
    private Vector3 begin;
    private Process parent;
    private bool given, stays, still;
    private string pictures;
    private int picture;
    private UnityEngine.UI.Text[] thoughts = new UnityEngine.UI.Text[0];
    private readonly HashSet<string> read = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (Application.isEditor || GameCopy.Name == "" || GameCopy.Argument("-bot") == "" && GameCopy.Argument("-bothost") == "") return;
        DontDestroyOnLoad(new GameObject("Bot").AddComponent<CoopBot>().gameObject);
    }

    private void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        QualitySettings.SetQualityLevel(0);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        foreach (InputDevice real in InputSystem.devices.ToArray()) InputSystem.DisableDevice(real);
        keys = InputSystem.AddDevice<Keyboard>("Bot Keyboard");
        mouse = InputSystem.AddDevice<Mouse>("Bot Mouse");
        InputSystem.onDeviceChange += (device, change) => { if (change == InputDeviceChange.Added && device != keys && device != mouse) InputSystem.DisableDevice(device); };
        InputSystem.onBeforeUpdate += Press;

        List<string> all = System.Environment.GetCommandLineArgs().ToList();
        stays = all.Contains("-stay");
        still = all.Contains("-still");
        pictures = GameCopy.Argument("-pictures");
        CoopGame.TestDelay = Number("-lag") / 1000f;
        CoopGame.TestJitter = Number("-jitter") / 1000f;
        CoopGame.TestLoss = Number("-loss") / 100f;
        if (int.TryParse(GameCopy.Argument("-parent"), out int id))
        {
            try { parent = Process.GetProcessById(id); }
            catch (System.ArgumentException) { Application.Quit(); }
        }
    }

    private static float Number(string argument) => float.TryParse(GameCopy.Argument(argument), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float number) ? number : 0f;

    private void OnDestroy() => InputSystem.onBeforeUpdate -= Press;

    private void Press()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        InputSystem.QueueStateEvent(keys, pressed);
        InputSystem.QueueStateEvent(mouse, hand);
        hand.delta = Vector2.zero;
    }

    private IEnumerator Start()
    {
        StartCoroutine(Report());
        string code = GameCopy.Argument("-bot"), file = GameCopy.Argument("-bothost");
        while (true)
        {
            while (!StartMenu.IsOpen) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            if (file != "") CoopGame.Host();
            else CoopGame.Join(code);
            while (CoopGame.Now == CoopGame.Phase.Busy) yield return null;
            if (CoopGame.Now == CoopGame.Phase.Off)
            {
                Debug.Log("Bot: " + CoopGame.Notice);
                Stop();
                yield break;
            }
            Debug.Log("Bot: in, as " + (CoopGame.IsHost ? "host" : "guest"));
            StartMenu menu = FindAnyObjectByType<StartMenu>();
            menu.OpenTogether(); // the page that waits for the friend
            if (file != "")
            {
                File.WriteAllText(file, CoopGame.Code);
                while (!CoopGame.IsConnected) yield return null;
                yield return new WaitForSecondsRealtime(2f);
                menu.BeginTogether();
            }
            while (StartMenu.IsOpen && CoopGame.Now != CoopGame.Phase.Off) yield return null;
            if (CoopGame.Now == CoopGame.Phase.Off)
            {
                Debug.Log("Bot: " + CoopGame.Notice);
                Stop();
                yield break;
            }
            yield return Hike();
            if (CoopGame.Now == CoopGame.Phase.Off)
            {
                Debug.Log("Bot: " + CoopGame.Notice);
                Stop();
                yield break;
            }
            Debug.Log("Bot: leaves for a moment");
            FindAnyObjectByType<PauseMenu>().LeaveForStartMenu();
            while (!StartMenu.IsOpen) yield return null;
            yield return new WaitForSecondsRealtime(AwayFor);
        }
    }

    private void Stop() => Application.Quit();

    // Until it is time to leave, or the hike is over.
    private IEnumerator Hike()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        view = FindAnyObjectByType<CameraController>();
        string[] at = GameCopy.Argument("-at").Split(',');
        if (at.Length == 3)
        {
            float[] n = at.Select(one => float.Parse(one, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            player.transform.position = player.GetComponent<Rigidbody>().position = new Vector3(n[0], n[1], n[2]);
        }
        begin = player.transform.position;
        given = false;
        while (player != null && player.ControlFactor < 1f) yield return null;
        float until = stays ? float.MaxValue : Time.time + LeavesAfter;
        int turn = 0;
        while (Time.time < until && player != null && CoopGame.Now != CoopGame.Phase.Off)
        {
            if (!given) TakeThings();
            if (!still) yield return WalkTo(Somewhere(), turn % 2 == 1, turn % 3 == 2);
            turn++;
            // Something else in the hand.
            Key slot = Key.Digit1 + turn % 6; // the sixth does nothing, so he keeps it a while
            pressed = new KeyboardState(slot);
            yield return null;
            yield return null;
            pressed = new KeyboardState();
            yield return LookAround(turn % 4 == 0 ? 5f : 2f, turn % 5 == 3);
        }
        pressed = new KeyboardState();
    }

    // Everything there is, so all of it can be seen in a hand. The keys only choose between them.
    private void TakeThings()
    {
        given = true;
        Inventory inventory = player.GetComponent<Inventory>();
        inventory.EquipBackpack();
        ThrowableItem[] wanted = { inventory.bag.PrefabWith("905780b019496ae46a57678c2972a0bd"), inventory.bag.PrefabWith("dc167693793fa224f815421c054e32bb"), inventory.bag.PrefabWith("d1144d362ae19ce48812e8183aec4c37"), inventory.bag.WithNumber(5), inventory.bag.WithNumber(12) };
        for (int i = 0; i < wanted.Length; i++)
        {
            if (wanted[i] == null || inventory.GetItem(i) != null) continue;
            ThrowableItem made = Instantiate(wanted[i], player.transform.position, Quaternion.identity);
            made.name = wanted[i].name;
            made.saveId = wanted[i].saveId + "#bot" + i;
            made.Hold();
            made.gameObject.SetActive(false);
            inventory.PutInHotbar(new List<ThrowableItem> { made }, i);
        }
    }

    // A place near the beginning that he can walk to in a straight line.
    private Vector3 Somewhere()
    {
        for (int i = 0; i < 30; i++)
        {
            Vector2 way = Random.insideUnitCircle * Reach;
            Vector3 there = new Vector3(begin.x + way.x, player.transform.position.y, begin.z + way.y), go = there - player.transform.position;
            if (go.magnitude < 2f || Physics.SphereCast(player.transform.position + Vector3.up * 0.2f, 0.45f, go.normalized, out _, go.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            return there;
        }
        return begin;
    }

    private IEnumerator WalkTo(Vector3 there, bool jogs, bool jumps)
    {
        float time = 0f;
        while (time < 8f && player != null && CoopGame.Now != CoopGame.Phase.Off)
        {
            Vector3 go = there - player.transform.position;
            go.y = 0f;
            if (go.magnitude < 0.6f) break;
            float off = Mathf.DeltaAngle(player.transform.eulerAngles.y, Quaternion.LookRotation(go).eulerAngles.y);
            Look(Mathf.Clamp(off, -160f * Time.deltaTime, 160f * Time.deltaTime), Mathf.Clamp(4f - view.Pitch, -40f * Time.deltaTime, 40f * Time.deltaTime));
            bool jump = jumps && time > 0.8f && time < 0.9f;
            if (Mathf.Abs(off) > 50f) pressed = new KeyboardState();
            else if (jump) pressed = new KeyboardState(Key.W, Key.Space);
            else pressed = jogs ? new KeyboardState(Key.W, Key.LeftShift) : new KeyboardState(Key.W);
            time += Time.deltaTime;
            yield return null;
        }
        pressed = new KeyboardState();
    }

    private IEnumerator LookAround(float seconds, bool uses)
    {
        float turn = Random.Range(-70f, 70f), nod = Random.Range(-12f, 14f);
        for (float t = 0f; t < seconds && player != null; t += Time.deltaTime)
        {
            float part = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / seconds)) * Time.deltaTime / seconds * Mathf.PI * 0.5f;
            Look(turn * part, (nod - view.Pitch) * part);
            bool clicks = uses && t > 0.5f && t < 0.6f;
            hand = clicks ? hand.WithButton(MouseButton.Left) : hand.WithButton(MouseButton.Left, false);
            yield return null;
        }
        hand = hand.WithButton(MouseButton.Left, false);
    }

    // Degrees to the right and down, as a movement of the mouse.
    private void Look(float right, float down)
    {
        float each = Mathf.Max(view.mouseSensitivity * GameSettings.MouseSensitivity, 0.001f);
        hand.delta = new Vector2(right, -down) / each;
    }

    private void Update()
    {
        // What it reads on its screen.
        foreach (UnityEngine.UI.Text text in thoughts)
        {
            bool shows = text != null && text.GetComponentInParent<CanvasGroup>().alpha > 0.1f;
            if (shows && read.Add(text.text)) Debug.Log($"Bot: reads \"{text.text}\" size {text.fontSize} strength {text.GetComponentInParent<CanvasGroup>().alpha:0.0} at {Time.time:0.0}");
            else if (!shows && text != null) read.Remove(text.text);
        }
        if (Time.frameCount % 20 == 0) thoughts = FindObjectsByType<CanvasGroup>().Where(one => one.name == "Thoughts Canvas").SelectMany(one => one.GetComponentsInChildren<UnityEngine.UI.Text>()).ToArray();
        if (parent != null && Time.frameCount % 60 == 0 && parent.HasExited) Stop();
    }

    private IEnumerator Report()
    {
        for (int i = 0; ; i++)
        {
            float from = Time.realtimeSinceStartup, worst = 0f;
            int frames = Time.frameCount;
            long sent = CoopGame.BytesSent, got = CoopGame.BytesReceived;
            while (Time.realtimeSinceStartup - from < 5f)
            {
                yield return null;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            float took = Time.realtimeSinceStartup - from;
            OtherHiker other = CoopGame.Friend;
            Debug.Log($"Bot: {CoopGame.Now} connected {CoopGame.IsConnected} scene {SceneManager.GetActiveScene().name} fps {(Time.frameCount - frames) / took:0} worst {worst * 1000f:0} ms, sends {(CoopGame.BytesSent - sent) / took:0} gets {(CoopGame.BytesReceived - got) / took:0} bytes/s, round trip {CoopGame.RoundTrip} ms, behind {(CoopGame.Stream != null ? CoopGame.Stream.Delay * 1000f : 0f):0} ms, friend {(other != null ? other.transform.position.ToString("0.0") + " " + other.Color.name + " item " + other.now.item : "none")}, me {(player != null ? player.transform.position.ToString("0.0") : "-")}");
            if (pictures != "" && i % 2 == 0) TakePicture();
        }
    }

    private void TakePicture()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        RenderTexture target = RenderTexture.GetTemporary(960, 540, 24);
        RenderTexture before = cam.targetTexture;
        Quaternion looked = cam.transform.rotation;
        Vector3 stood = cam.transform.position;
        // Toward the friend, so he is in it.
        if (CoopGame.Friend != null)
        {
            cam.transform.rotation = Quaternion.LookRotation(CoopGame.Friend.transform.position + Vector3.down * 0.2f - stood);
            cam.transform.position += cam.transform.forward * 0.6f; // past his own arms
        }
        cam.targetTexture = target;
        cam.Render();
        cam.targetTexture = before;
        cam.transform.SetPositionAndRotation(stood, looked);
        RenderTexture.active = target;
        Texture2D copy = new Texture2D(960, 540, TextureFormat.RGB24, false);
        copy.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(target);
        Directory.CreateDirectory(pictures);
        File.WriteAllBytes(Path.Combine(pictures, $"{GameCopy.Name}_{picture++:00}.png"), copy.EncodeToPNG());
        Destroy(copy);
    }
}
#endif
