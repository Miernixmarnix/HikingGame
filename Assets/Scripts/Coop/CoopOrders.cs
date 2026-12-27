#if UNITY_EDITOR || DEVELOPMENT_BUILD || TRAILHEAD_TEST
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Plays the game by a list of small orders, for tests with two copies: "click=START;scene=ArubaStartScene;control;hold=W,2".
// In the Editor a script calls Run. A test build that is started with "-copy name -orders FOLDER" waits for the file in.txt there,
// does what it says and writes out.txt. It is not in a normal build.
public class CoopOrders : MonoBehaviour
{
    private static KeyboardState keys;
    private static MouseState mouse;
    private static Keyboard keyboard;
    private static Mouse pointer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (Application.isEditor || GameCopy.Name == "" || GameCopy.Argument("-orders") == "") return;
        GameObject made = new GameObject("Orders");
        DontDestroyOnLoad(made);
        made.AddComponent<CoopOrders>();
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        TakeOverInput(out keyboard, out pointer);
        InputSystem.onBeforeUpdate += Press;
    }

    // Only made-up keys and a made-up mouse, so a copy never listens to the person at this computer.
    public static void TakeOverInput(out Keyboard keyboard, out Mouse mouse)
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        foreach (InputDevice real in InputSystem.devices.ToArray()) InputSystem.DisableDevice(real);
        Keyboard k = keyboard = InputSystem.AddDevice<Keyboard>("Bot Keyboard");
        Mouse m = mouse = InputSystem.AddDevice<Mouse>("Bot Mouse");
        InputSystem.onDeviceChange += (device, change) => { if (change == InputDeviceChange.Added && device != k && device != m) InputSystem.DisableDevice(device); };
    }

    private IEnumerator Start()
    {
        string folder = GameCopy.Argument("-orders"), order = Path.Combine(folder, "in.txt"), answer = Path.Combine(folder, "out.txt");
        while (true)
        {
            if (File.Exists(order))
            {
                string orders = File.ReadAllText(order);
                File.Delete(order);
                Task<string> work = Run(orders);
                while (!work.IsCompleted) yield return null;
                File.WriteAllText(answer + ".new", work.IsFaulted ? work.Exception.ToString() : work.Result);
                File.Move(answer + ".new", answer);
            }
            yield return new WaitForSecondsRealtime(0.05f);
        }
    }

    private static void Press()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        InputSystem.QueueStateEvent(keyboard, keys);
        InputSystem.QueueStateEvent(pointer, mouse);
        mouse.delta = Vector2.zero;
    }

    // ---- The orders ----

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
    private static float[] Numbers(string text) => text.Split(',').Select(Number).ToArray();
    private static Key[] Keys(string text) => text.Split('+').Select(one => (Key)Enum.Parse(typeof(Key), one)).ToArray();
    private static PlayerMovement Player => FindAnyObjectByType<PlayerMovement>();

    private static async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await Awaitable.NextFrameAsync();
    }

    private static async Task<bool> Until(Func<bool> done, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done())
        {
            if (Time.realtimeSinceStartup > end) return false;
            await Awaitable.NextFrameAsync();
        }
        return true;
    }

    private static Button Line(string text) => FindObjectsByType<Button>().FirstOrDefault(one => one.isActiveAndEnabled && one.GetComponentInChildren<Text>()?.text == text);

    public static async Task<string> Run(string orders)
    {
        if (!Application.isPlaying) return "not playing";
        List<string> said = new List<string>();
        void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Log) said.Add($"{type}: {message} {(type == LogType.Exception ? stack.Split('\n')[0] : "")}");
        }
        Application.logMessageReceived += Log;
        bool editor = Application.isEditor;
        if (editor)
        {
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = Keyboard.current;
            pointer = Mouse.current;
            InputSystem.onBeforeUpdate += Press;
        }
        try
        {
            foreach (string order in orders.Split(';'))
            {
                if (order.Trim() == "") continue;
                int cut = order.IndexOf('=');
                string what = (cut < 0 ? order : order.Substring(0, cut)).Trim(), how = cut < 0 ? "" : order.Substring(cut + 1).Trim();
                string answer = await Do(what, how);
                if (answer != null) said.Add(answer);
            }
        }
        catch (Exception problem) { said.Add(problem.ToString()); }
        finally
        {
            keys = new KeyboardState();
            mouse = new MouseState();
            await Frames(2);
            if (editor) InputSystem.onBeforeUpdate -= Press;
            Application.logMessageReceived -= Log;
        }
        said.Add(Status());
        return string.Join("\n", said);
    }

    private static async Task<string> Do(string what, string how)
    {
        switch (what)
        {
            case "click":
                if (!await Until(() => Line(how) != null, 15f)) return $"no line {how}";
                Button line = Line(how);
                await Until(() => line == null || line.GetComponentsInParent<CanvasGroup>().All(one => one.alpha >= 1f), 5f);
                line.onClick.Invoke();
                await Frames(3);
                return null;
            case "wait":
                float end = Time.realtimeSinceStartup + Number(how);
                await Until(() => Time.realtimeSinceStartup > end, 600f);
                return null;
            case "phase": return await Until(() => CoopGame.Now.ToString() == how, 45f) ? null : $"no phase {how}";
            case "friend": return await Until(() => CoopGame.IsConnected == (how == "1"), 45f) ? null : $"no friend {how}";
            case "scene": return await Until(() => SceneManager.GetActiveScene().name == how && (how == "MainHikingScene" || !StartMenu.IsOpen), 45f) ? null : $"no scene {how}";
            case "menu": return await Until(() => StartMenu.IsOpen, 45f) ? null : "no menu";
            case "control": return await Until(() => Player != null && Player.ControlFactor >= 1f, 45f) ? null : "no control";
            case "type":
                foreach (char one in how) { InputSystem.QueueTextEvent(keyboard, one); await Frames(2); }
                return null;
            case "key":
                keys = new KeyboardState(Keys(how));
                await Frames(3);
                keys = new KeyboardState();
                await Frames(3);
                return null;
            case "hold": // W+LeftShift,seconds
                string[] parts = how.Split(',');
                keys = new KeyboardState(Keys(parts[0]));
                await Awaitable.WaitForSecondsAsync(Number(parts[1]));
                keys = new KeyboardState();
                await Frames(2);
                return null;
            case "mouse": // seconds that the left button is down
                mouse = new MouseState().WithButton(MouseButton.Left);
                await Awaitable.WaitForSecondsAsync(Number(how));
                mouse = new MouseState();
                await Frames(3);
                return null;
            case "at": // x,y,z,yaw,pitch
                float[] at = Numbers(how);
                Player.transform.position = Player.GetComponent<Rigidbody>().position = new Vector3(at[0], at[1], at[2]);
                if (at.Length > 3) Player.transform.rotation = Quaternion.Euler(0f, at[3], 0f);
                if (at.Length > 4) FindAnyObjectByType<CameraController>().Pitch = at[4];
                await Frames(3);
                return null;
            case "look": // at the friend
                if (CoopGame.Friend == null) return "no friend to look at";
                Vector3 to = CoopGame.Friend.transform.position - Player.transform.position;
                Player.transform.rotation = Quaternion.Euler(0f, Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y, 0f);
                FindAnyObjectByType<CameraController>().Pitch = 4f;
                await Frames(2);
                return null;
            case "hour": FindAnyObjectByType<DayClock>().Hour = Number(how); return null;
            case "code": File.WriteAllText(how, CoopGame.Code ?? ""); return null;
            case "shot": // with the texts, only where there is a window
                await Awaitable.EndOfFrameAsync();
                Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(how, screen.EncodeToPNG());
                Destroy(screen);
                return null;
            case "texts": return "texts: " + string.Join(" | ", FindObjectsByType<Text>().Where(one => one.isActiveAndEnabled && one.text != "" && one.text.Length < 200 && one.canvasRenderer.GetInheritedAlpha() > 0.3f).Select(one => one.text.Replace("\n", "/")));
            case "quit": Application.Quit(); return null;
            default: return $"unknown order {what}";
        }
    }

    private static string Status()
    {
        PlayerMovement player = Player;
        OtherHiker friend = CoopGame.Friend;
        DayClock clock = FindAnyObjectByType<DayClock>();
        return $"phase {CoopGame.Now} host {CoopGame.IsHost} friend {CoopGame.IsConnected} shared {CoopGame.IsShared} notice '{CoopGame.Notice}' scene {SceneManager.GetActiveScene().name} menu {StartMenu.IsOpen} paused {PauseMenu.IsPaused} time {Time.timeScale} color {PlayerSettings.Chosen.name} hour {(clock != null ? clock.Hour : 0f):0.00} me {(player != null ? player.transform.position.ToString("0.0") : "-")} other {(friend != null ? friend.transform.position.ToString("0.0") + " " + friend.Color.name : "-")}";
    }
}
#endif
