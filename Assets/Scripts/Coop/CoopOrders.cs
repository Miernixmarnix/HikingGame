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
        Application.runInBackground = true;     // also behind another window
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
        if (FindAnyObjectByType<Reader>() == null) DontDestroyOnLoad(new GameObject("Reader").AddComponent<Reader>().gameObject);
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

    private static double Seconds => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

    private static void Place(Vector3 spot)
    {
        Rigidbody body = Player.GetComponent<Rigidbody>();
        Player.transform.position = body.position = spot;
        body.linearVelocity = Vector3.zero;
    }

    private static void Aim(Vector3 at)
    {
        CameraController view = FindAnyObjectByType<CameraController>();
        Vector3 to = at - view.transform.position;
        Player.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
        view.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
    }

    private static async Task<string> Stress(int rounds)
    {
        Inventory inventory = Player.GetComponent<Inventory>();
        int taken = 0, refused = 0, unreachable = 0, thrown = 0;
        fastest = 0f;
        for (int round = 0; round < rounds; round++)
        {
            ThrowableItem[] free = ThrowableItem.Out.Where(one => one.enabled && !one.IsHeld).ToArray();
            if (free.Length > 0)
            {
                string id = free[UnityEngine.Random.Range(0, free.Length)].saveId;
                if (await Do("near", CoopItems.Short(id)) != null) unreachable++;
                else
                {
                    await Do("key", "E");
                    if (await Until(() => inventory.Carries(id), 1.5f)) taken++;
                    else refused++;
                }
            }
            // A full bag never happens, because everything is thrown again.
            ThrowableItem any = inventory.Packed.FirstOrDefault() ?? inventory.InHand;
            if (any == null) continue;
            string which = CoopItems.Short(any.saveId);
            if (inventory.Packed.Contains(any)) await Do("slot", which + ",1");
            inventory.Select(0);
            await Frames(4);
            if (inventory.InHand == null || inventory.InHand.TryGetComponent(out Knife _)) { await Do("key", "E"); continue; }
            Player.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            FindAnyObjectByType<CameraController>().Pitch = UnityEngine.Random.Range(-40f, 25f);
            await Do("mouse", "0.9");
            thrown++;
        }
        return $"stress: taken {taken} refused {refused} unreachable {unreachable} thrown {thrown}, fastest thing of the friend {fastest:0.0} m/s";
    }

    private static float fastest; // of what the friend throws, as it is shown here
    private static readonly Dictionary<ThrowableItem, (Vector3 at, int frame)> were = new Dictionary<ThrowableItem, (Vector3, int)>();

    private static void Measure()
    {
        foreach (ThrowableItem one in ThrowableItem.Out)
        {
            if (!one.Follows) { were.Remove(one); continue; }
            if (were.TryGetValue(one, out (Vector3 at, int frame) before) && before.frame == Time.frameCount - 1) fastest = Mathf.Max(fastest, (one.transform.position - before.at).magnitude / Time.unscaledDeltaTime);
            if (before.frame == Time.frameCount - 1 && (one.transform.position - before.at).magnitude > Mathf.Max(2f, 100f * Time.unscaledDeltaTime)) heard.Add($"JUMP {CoopItems.Short(one.saveId)} {before.at:0.00} to {one.transform.position:0.00} in {Time.unscaledDeltaTime:0.000} s, now {CoopItems.Describe(one)}");
            were[one] = (one.transform.position, Time.frameCount);
        }
    }

    // ---- What was read on the screen ----

    private static readonly List<string> heard = new List<string>();

    private class Reader : MonoBehaviour
    {
        private readonly HashSet<Text> shown = new HashSet<Text>();

        private void LateUpdate()
        {
            Measure();
            foreach (CanvasGroup group in FindObjectsByType<CanvasGroup>())
            {
                if (group.name != "Thoughts Canvas") continue;
                Text text = group.GetComponentInChildren<Text>();
                if (text == null) continue;
                if (group.alpha < 0.2f) shown.Remove(text);
                else if (shown.Add(text)) heard.Add($"{Seconds % 1000:0.0} {(text.rectTransform.pivot.y > 0.5f ? "note " : text.fontSize < 28 ? "friend " : "")}{text.text}");
            }
        }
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
            case "chat": return CoopChat.Report + $" typing {CoopChat.IsTyping} hands {Player.GetComponent<Inventory>().Selected} bag {InventoryUI.IsOpen} menu {PauseMenu.IsPaused} at {Player.transform.position:F2}";
            case "gab":
                // Past everything that the chat itself doesn't let through.
                for (int i = 0; i < (int)Number(how.Split(',')[0]); i++) CoopGame.SendChat(how.Contains(",") ? how.Substring(how.IndexOf(',') + 1) + i : "<b>bold</b>\u0007\u200B\uD83D\uDE00\n" + new string('x', 300));
                return null;
            case "win":
            {
                WinScene scene = WinScene.Current;
                SaveSystem saves = FindAnyObjectByType<SaveSystem>();
                string done = $"together {saves.IsObjectiveDone(WinPlace.Once)} alone {saves.IsObjectiveDone(WinPlace.OnceAlone)} friend at top {CoopGame.FriendAtTop}";
                if (scene == null) return "no win scene, " + done;
                AudioSource song = scene.GetComponent<AudioSource>();
                return $"win scene shown {WinScene.IsShown} hikers {scene.GetComponentsInChildren<WinHiker>().Length} lines {string.Join(",", scene.GetComponentsInChildren<Button>().Select(one => one.name))} song {song.isPlaying} {song.time:0.00} loud {song.volume:0.00} hour {FindAnyObjectByType<ArubaDay>().ShownHour:0.0} clock {FindAnyObjectByType<DayClock>().Hour:0.00} cursor {Cursor.lockState} {done}";
            }
            case "won": return await Until(() => WinScene.IsShown, Number(how == "" ? "30" : how)) ? null : "no win scene came";
            case "lines": return await Until(() => WinScene.Current != null && WinScene.Current.GetComponentsInChildren<Button>().Length == 2, 20f) ? null : "no lines";
            case "over": return await Until(() => WinScene.Current == null, 20f) ? null : "the win scene stays";
            case "frame":
            {
                float most = 0f, begun = Time.realtimeSinceStartup;
                int count = 0;
                while (Time.realtimeSinceStartup < begun + Number(how)) { await Awaitable.NextFrameAsync(); most = Mathf.Max(most, Time.unscaledDeltaTime); count++; }
                return $"frame {(Time.realtimeSinceStartup - begun) / count * 1000f:0.0} ms, longest {most * 1000f:0.0}";
            }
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
            case "clock": // seconds of the clock of the computer, so two copies do something at the same moment
                double moment = double.Parse(how, CultureInfo.InvariantCulture);
                await Until(() => Seconds >= moment, 60f);
                return null;
            case "lag": // milliseconds, milliseconds, percent
                float[] bad = Numbers(how);
                (CoopGame.TestDelay, CoopGame.TestJitter, CoopGame.TestLoss) = (bad[0] / 1000f, bad[1] / 1000f, bad[2] / 100f);
                return null;
            case "bag": // puts on the backpack, like after walking to it
                BackpackPickup pack = FindAnyObjectByType<BackpackPickup>();
                if (pack != null) pack.CollectItem(Player.GetComponent<Inventory>());
                return pack != null ? null : "no backpack here";
            case "near": // stands next to an item and looks at it
                ThrowableItem item = ThrowableItem.Out.FirstOrDefault(one => one.enabled && !one.IsHeld && CoopItems.Short(one.saveId) == how);
                if (item == null) return $"no item {how}";
                Vector3 there = item.transform.position;
                for (int i = 0; i < 12; i++)
                {
                    Vector3 stand = there + Quaternion.Euler(0f, i * 30f + (CoopGame.IsGuest ? 180f : 0f), 0f) * Vector3.forward * 1.2f + Vector3.up * 1.5f;
                    if (!Physics.Raycast(stand, Vector3.down, out RaycastHit ground, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    Place(ground.point + Vector3.up * 1.05f);
                    await Frames(12);
                    Aim(item.GetComponentInChildren<Renderer>().bounds.center);
                    await Frames(4);
                    if (FindAnyObjectByType<PlayerInteraction>().Prompt != null) return null;
                }
                return $"can't reach {how}";
            case "prompt": return "prompt: " + FindAnyObjectByType<PlayerInteraction>().Prompt + " / " + FindAnyObjectByType<PlayerInteraction>().Hint;
            case "border": // in front of a border with this name
                Transform border = FindObjectsByType<ThoughtBorder>().First(one => one.name == how).transform;
                Vector3 off = border.TransformPoint(CoopGame.IsGuest ? -0.8f : 0.8f, 0f, -3.2f);
                if (Physics.Raycast(off + Vector3.up * 3f, Vector3.down, out RaycastHit under, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) off = under.point;
                Place(off + Vector3.up * 1.05f);
                Player.transform.rotation = Quaternion.LookRotation(border.forward);
                await Frames(3);
                return null;
            case "bush": // in front of the passage, this many meters
                BushPassage bush = FindAnyObjectByType<BushPassage>();
                Vector3 before = bush.transform.TransformPoint(CoopGame.IsGuest ? -0.4f : 0.4f, 0f, -Number(how));
                if (Physics.Raycast(before + Vector3.up * 3f, Vector3.down, out RaycastHit floor, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) before = floor.point;
                Place(before + Vector3.up * 1.05f);
                Player.transform.rotation = Quaternion.LookRotation(bush.transform.forward);
                await Frames(3);
                return null;
            case "wood": // in front of the nearest tree or log, looking at it
                Choppable wood = FindObjectsByType<Choppable>().Where(one => one.isTree).OrderBy(one => (one.transform.position - Player.transform.position).sqrMagnitude).First();
                Vector3 aside = (Player.transform.position - wood.transform.position).normalized;
                aside.y = 0f;
                Place(wood.transform.position + Quaternion.Euler(0f, CoopGame.IsGuest ? 70f : 0f, 0f) * aside.normalized * 1.3f + Vector3.up * 1.05f);
                await Frames(20);
                Aim(wood.transform.position + Vector3.up * 1.2f);
                await Frames(4);
                return null;
            case "marks": return $"marks: {CutMarks.Count}";
            case "items": return "items: " + CoopItems.Report() + "\nbag: " + string.Join(",", Player.GetComponent<Inventory>().GetSaveSlots().Select(slot => string.Join("+", slot.Split(',').Where(one => one != "").Select(CoopItems.Short)))) + "\nlying: " + string.Join("; ", ThrowableItem.Out.Where(one => one.enabled && !one.IsHeld).Select(one => $"{CoopItems.Short(one.saveId)} {one.transform.position:0.00}").OrderBy(one => one, StringComparer.Ordinal));
            case "slot": // a kind of item into a slot of the hotbar: 0001,1
                Inventory inventory = Player.GetComponent<Inventory>();
                string[] which = how.Split(',');
                ThrowableItem packed = inventory.Packed.FirstOrDefault(one => CoopItems.Short(one.saveId) == which[0]);
                if (packed == null) return $"no {which[0]} on the bag";
                inventory.PutInHotbar(new List<ThrowableItem> { packed }, int.Parse(which[1]) - 1);
                inventory.Select(int.Parse(which[1]) - 1);
                await Frames(3);
                return null;
            case "stress": // this many times: any item that lies there, into the hand, and away with full power
                return await Stress(int.Parse(how));
            case "race": // item, this many times, clock: both reach for the same thing in the same moment, and drop it again
                string[] race = how.Split(',');
                double starts = double.Parse(race[2], CultureInfo.InvariantCulture);
                string won = "race: ";
                for (int i = 0; i < int.Parse(race[1]); i++)
                {
                    string missed = await Do("near", race[0]);
                    await Until(() => Seconds >= starts + i * 5 + 3, 30f);
                    await Do("key", "E");
                    await Until(() => Seconds >= starts + i * 5 + 4, 30f);
                    ThrowableItem got = Player.GetComponent<Inventory>().Packed.FirstOrDefault(one => CoopItems.Short(one.saveId) == race[0]);
                    won += missed != null ? "?" : got != null ? "1" : "0";
                    if (got != null) FindAnyObjectByType<ItemHolder>().DropFromBag(got);
                    await Until(() => Seconds >= starts + i * 5 + 5, 30f);
                }
                return won;
            case "heard": // every line that was on the screen since the last time
                string all = "heard: " + string.Join(" | ", heard);
                heard.Clear();
                return all;
            case "facing": // yaw, pitch
                float[] way = Numbers(how);
                Player.transform.rotation = Quaternion.Euler(0f, way[0], 0f);
                FindAnyObjectByType<CameraController>().Pitch = way[1];
                await Frames(2);
                return null;
            case "leave": FindAnyObjectByType<PauseMenu>().LeaveForStartMenu(); return null;
            case "crash": if (Application.isEditor) return "not in the Editor"; System.Diagnostics.Process.GetCurrentProcess().Kill(); return null;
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
