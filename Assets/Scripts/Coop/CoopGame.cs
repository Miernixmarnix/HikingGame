using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

// Hiking together: one player makes a code, and one friend joins with it from anywhere. The two games tell each other where
// their own player is and what he does (HikerState), and each shows the other one with OtherHiker.
//
// Nothing here exists in a hike alone: this object, the network and the sign-in are made when a player hosts or joins, and
// they are gone when that is over. The save of a hike alone is never touched by a hike together, see SaveSystem.
[DefaultExecutionOrder(80)] // after PlayerBody, so it sends where he is in this frame
public class CoopGame : MonoBehaviour
{
    public enum Phase { Off, Busy, Open, Inside } // Busy = it takes a moment, Open = there is a code, Inside = joined somebody

    public const string Lot = "ArubaStartScene"; // for now a hike together stays here
    private const int Version = 1;               // both games need the same. Raise it when a message changes
    private const float SendEvery = 1f / 30f, ClockEvery = 3f, Patience = 40f;
    private const int LostAfter = 20000;         // milliseconds without any sign of life

    private static CoopGame current;

    public static Phase Now { get; private set; }
    public static bool IsHost { get; private set; }
    public static bool IsGuest { get; private set; }
    public static string Code { get; private set; }

    // The friend is really there.
    public static bool IsConnected { get; private set; }

    // This hike is one of the two together, also when the friend has left again. Nothing of it is saved. The start menu ends it.
    public static bool IsShared { get; private set; }

    // What went wrong or what happened, for the page in the menu.
    public static string Notice { get; set; }

    // The friend is saying something close by, or is about to. Then this player waits with his own line.
    public static bool FriendSpeaks => IsConnected && current != null && (Time.time < current.speaksUntil || IsGuest && current.friendLooks && current.IsNear);

    // The one who joins has no recordings yet, so no yawns, breaths and jumps in the voice of the host either.
    public static bool HasOwnVoice => !IsGuest;

    // For testing: what went over the line, and how far behind the friend is shown.
    public static long BytesSent { get; private set; }
    public static long BytesReceived { get; private set; }
    public static HikerStream Stream => current != null ? current.stream : null;
    public static OtherHiker Friend => current != null ? current.friend : null;
    public static ulong RoundTrip => current != null && current.network != null && IsConnected ? current.transport.GetCurrentRtt(current.friendId) : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        closing = Task.CompletedTask;
        attempt++;
        Now = Phase.Off;
        IsHost = IsGuest = IsConnected = IsShared = false;
        Code = Notice = null;
        BytesSent = BytesReceived = 0;
    }

    private static Task closing = Task.CompletedTask;
    private static int attempt;

    private NetworkManager network;
    private UnityTransport transport;
    private ISession session;
    private ulong friendId;
    private bool backgroundBefore, hiking, hadFriend, openedAlone, friendLooks, saidBye;
    private float nextSend, nextClock, speaksUntil = -1f;
    private readonly HikerStream stream = new HikerStream();
    private OtherHiker friend;
    private PlayerMovement player;
    private string friendColor;
    private DayClock clock;
    private float hour = -1f;
    private bool firstDawn;

    // ---- For the menus ----

    public static void Host() => Begin(null, false);
    public static void Join(string code) => Begin(code.Trim().ToUpperInvariant(), false);

    // From the Escape menu: this hike alone becomes one for two. What was saved stays as it is now.
    public static void OpenThisHike(SaveSystem save)
    {
        save.Save();
        Begin(null, true);
    }

    // The host begins. The friend comes along when he is there already, and otherwise as soon as he joins.
    public static void BeginHike()
    {
        IsShared = true;
        current.hiking = true;
        if (IsConnected) current.Send("go", current.friendId);
    }

    // The start menu is open again, or a friend's hike begins.
    public static void HikeIsOver() => IsShared = false;
    public static void JoinHike() => IsShared = true;

    // The friend's hike goes on without the first moments when it was already busy.
    public static bool HostIsHiking => IsGuest && current != null && current.hiking;
    public static bool HostBeginsNow { get; private set; }

    public static void Leave()
    {
        attempt++;
        if (current != null) current.Close(true);
        Notice = null;
    }

    // ---- Beginning ----

    private static void Begin(string code, bool alreadyHiking)
    {
        if (current != null) current.Close(true);
        Notice = null;
        Now = Phase.Busy;
        current = new GameObject("Hiking Together").AddComponent<CoopGame>();
        DontDestroyOnLoad(current.gameObject);
        current.openedAlone = current.hiking = alreadyHiking;
        current.backgroundBefore = Application.runInBackground;
        Application.runInBackground = true;
        _ = current.Connect(code, ++attempt);
    }

    private async Task Connect(string code, int mine)
    {
        bool hosts = code == null;
        ISession made = null;
        try
        {
            await closing; // of the one before
            if (mine != attempt) return;
            if (Application.internetReachability == NetworkReachability.NotReachable) throw new NoInternet();
            await InTime(SignIn());
            if (mine != attempt) return;
            MakeNetwork();
            Task<ISession> making = hosts
                ? As(MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork()))
                : MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            made = await InTime(making);
            if (mine != attempt || this == null)
            {
                closing = Finish(made, network, hosts);
                return;
            }
            session = made;
            Code = made.Code;
            TakeRole(hosts);
            Now = hosts ? Phase.Open : Phase.Inside;
            if (openedAlone) IsShared = true;
        }
        catch (Exception problem)
        {
            if (mine != attempt || this == null) return;
            Debug.Log($"Hiking together did not work: {Describe(problem)}");
            string why = Explain(problem, hosts);
            Close(false);
            Notice = why;
        }
    }

    // As soon as it is known, because the first message tells the color.
    private static void TakeRole(bool hosts)
    {
        IsHost = hosts;
        IsGuest = !hosts;
        PlayerSettings.SetRole(hosts ? PlayerSettings.Role.Host : PlayerSettings.Role.Guest);
    }

    private static async Task<ISession> As(Task<IHostSession> making) => await making;

    private static async Task SignIn()
    {
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
        {
            // Two copies on one computer are two players.
            InitializationOptions options = new InitializationOptions();
            options.SetProfile(GameCopy.Name != "" ? GameCopy.Name : Application.isEditor ? "editor" : "player");
            await UnityServices.InitializeAsync(options);
        }
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private class NoInternet : Exception { }

    private static async Task InTime(Task task)
    {
        if (await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(Patience))) != task) throw new TimeoutException();
        await task;
    }

    private static async Task<T> InTime<T>(Task<T> task)
    {
        await InTime((Task)task);
        return task.Result;
    }

    private void MakeNetwork()
    {
        GameObject made = new GameObject("Network");
        made.SetActive(false);
        made.transform.SetParent(null);
        transport = made.AddComponent<UnityTransport>();
        transport.DisconnectTimeoutMS = LostAfter;
        network = made.AddComponent<NetworkManager>();
        network.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false, ConnectionApproval = true, ProtocolVersion = 0 };
        network.LogLevel = LogLevel.Error;
        network.RunInBackground = false; // this script does that, and puts it back
        // Two players and no more, whatever the code service says.
        network.ConnectionApprovalCallback = (request, answer) => answer.Approved = request.ClientNetworkId == NetworkManager.ServerClientId || !IsConnected;
        network.OnClientConnectedCallback += OnConnected;
        network.OnClientDisconnectCallback += OnDisconnected;
        network.OnTransportFailure += () => Lost("The connection was lost.");
        made.SetActive(true);
    }

    // ---- Ending ----

    private void Close(bool sayBye)
    {
        if (current != this) return;
        if (sayBye && IsConnected) { Send("bye", friendId); saidBye = true; }
        // Nobody came, so it is still a hike alone.
        if (openedAlone && !hadFriend) IsShared = false;
        if (friend != null) Destroy(friend.gameObject);
        Application.runInBackground = backgroundBefore;
        closing = Finish(session, network, IsHost);
        current = null;
        session = null;
        Now = Phase.Off;
        IsHost = IsGuest = IsConnected = HostBeginsNow = false;
        Code = null;
        PlayerSettings.SetRole(PlayerSettings.Role.Alone);
        Destroy(gameObject);
    }

    // A moment later, so the last message still goes out.
    private static async Task Finish(ISession session, NetworkManager network, bool hosts)
    {
        try
        {
            await Task.Delay(250);
            if (session != null) await (hosts ? session.AsHost().DeleteAsync() : session.LeaveAsync());
        }
        catch (Exception problem)
        {
            Debug.Log($"Hiking together ended, but the code service did not hear it: {Describe(problem)}");
        }
        if (network == null) return;
        if (network.IsListening) network.Shutdown();
        for (int i = 0; i < 40 && network != null && network.ShutdownInProgress; i++) await Task.Delay(25);
        if (network != null) Destroy(network.gameObject);
    }

    private void OnApplicationQuit()
    {
        if (IsConnected) Send("bye", friendId);
        if (network != null && network.IsListening) network.Shutdown();
        if (session != null) _ = session.LeaveAsync();
    }

    // The guest goes back to the start menu, and the host just hikes on.
    private void Lost(string what)
    {
        if (current != this) return;
        bool inHike = IsShared && !StartMenu.IsOpen, guest = IsGuest;
        Close(false);
        Notice = what;
        if (!inHike) return;
        if (!guest) { CoopNote.Show(what); return; }
        PauseMenu menu = FindAnyObjectByType<PauseMenu>();
        if (menu != null) menu.LeaveForStartMenu();
    }

    private static string Describe(Exception e) => e is SessionException s ? $"{s.Error}: {s.Message}" : $"{e.GetType().Name}: {e.Message}";

    private static string Explain(Exception e, bool hosts)
    {
        if (e is NoInternet) return "No internet. Check your connection and try again.";
        for (Exception one = e; one != null; one = one.InnerException)
        {
            string said = one.Message.ToLowerInvariant();
            if (said.Contains("lobby is full") || said.Contains("session is full")) return "This hike is full. Two hikers can walk together.";
            if (!hosts && said.Contains("session code") || one is SessionException s && (s.Error == SessionError.SessionNotFound || !hosts && s.Error == SessionError.InvalidParameter)) return "No hike found with this code. Check the letters and try again.";
            if (one is TimeoutException || one is RequestFailedException r && (r.ErrorCode == CommonErrorCodes.TransportError || r.ErrorCode == CommonErrorCodes.Timeout)) return "No answer from the internet. Check your connection and try again.";
        }
        return hosts ? "That didn't work. Try again in a moment." : "Couldn't join. Try again in a moment.";
    }

    // ---- The friend comes and goes ----

    private void OnConnected(ulong id)
    {
        if (current != this || id == network.LocalClientId && network.IsServer) return;
        network.CustomMessagingManager.OnUnnamedMessage -= Hear;
        network.CustomMessagingManager.OnUnnamedMessage += Hear;
        friendId = network.IsServer ? id : NetworkManager.ServerClientId;
        TakeRole(network.IsServer);
        SendHello(network.IsServer);
    }

    private void OnDisconnected(ulong id)
    {
        if (current != this || saidBye) return;
        if (!network.IsServer)
        {
            // While joining, the join itself says what is wrong.
            if (Now == Phase.Inside) Lost("The connection with your friend was lost.");
            return;
        }
        if (id != friendId || !IsConnected) return;
        FriendIsGone(friendSaidBye ? "Your friend left the hike." : "The connection with your friend was lost.");
    }

    private bool friendSaidBye;

    private void FriendIsGone(string what)
    {
        IsConnected = false;
        friendLooks = false;
        speaksUntil = -1f;
        if (friend != null) Destroy(friend.gameObject);
        friend = null;
        stream.Clear();
        if (!StartMenu.IsOpen) CoopNote.Show(what);
        Notice = what;
        _ = MakeRoom();
    }

    // Also after a crash the place is free again at once, for the same code.
    private async Task MakeRoom()
    {
        if (session == null || !session.IsHost) return;
        try
        {
            IHostSession mine = session.AsHost();
            foreach (IPlayer one in new System.Collections.Generic.List<IPlayer>(mine.Players))
            {
                if (one.Id != mine.CurrentPlayer.Id) await mine.RemovePlayerAsync(one.Id);
            }
        }
        catch (Exception problem)
        {
            Debug.Log($"The friend was already out of the session: {Describe(problem)}");
        }
    }

    // ---- Messages. The first letter says which ----

    private delegate void Fill(ref FastBufferWriter writer);

    private void Send(string kind, ulong to, Fill fill = null, NetworkDelivery how = NetworkDelivery.ReliableSequenced)
    {
        if (network == null || !network.IsListening || network.CustomMessagingManager == null) return;
        FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp, 1024);
        try
        {
            writer.WriteValueSafe((byte)kind[0]);
            fill?.Invoke(ref writer);
            BytesSent += writer.Length;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Hold(writer, to, how)) return;
#endif
            network.CustomMessagingManager.SendUnnamedMessage(to, writer, how);
        }
        finally
        {
            writer.Dispose();
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // A bad connection, for tests: seconds, seconds and a part from 0 to 1, on top of the real one. Only for what this game sends.
    public static float TestDelay, TestJitter, TestLoss;
    private readonly List<(double when, ulong to, byte[] bytes, NetworkDelivery how)> held = new List<(double, ulong, byte[], NetworkDelivery)>();

    private bool Hold(FastBufferWriter writer, ulong to, NetworkDelivery how)
    {
        if (TestDelay <= 0f && TestLoss <= 0f) return false;
        bool sure = how != NetworkDelivery.Unreliable; // stays in its order, and always arrives
        if (!sure && UnityEngine.Random.value < TestLoss) return true;
        held.Add((Time.realtimeSinceStartupAsDouble + TestDelay + (sure ? 0f : UnityEngine.Random.value * TestJitter), to, writer.ToArray(), how));
        return true;
    }

    private void Update()
    {
        for (int i = 0; i < held.Count; i++)
        {
            if (held[i].when > Time.realtimeSinceStartupAsDouble) continue;
            (_, ulong to, byte[] bytes, NetworkDelivery how) = held[i];
            held.RemoveAt(i--);
            if (network == null || !network.IsListening || network.CustomMessagingManager == null) continue;
            using FastBufferWriter writer = new FastBufferWriter(bytes.Length, Allocator.Temp);
            writer.WriteBytesSafe(bytes);
            network.CustomMessagingManager.SendUnnamedMessage(to, writer, how);
        }
    }
#endif

    private void SendHello(bool host)
    {
        ReadClock();
        Send("hello", friendId, (ref FastBufferWriter w) =>
        {
            w.WriteValueSafe(Version);
            w.WriteValueSafe(PlayerSettings.Chosen.name);
            w.WriteValueSafe(host && hiking);
            w.WriteValueSafe(hour);
            w.WriteValueSafe(firstDawn);
        });
    }

    private void Hear(ulong from, FastBufferReader reader)
    {
        if (current != this || from != friendId) return;
        BytesReceived += reader.Length;
        reader.ReadValueSafe(out byte kind);
        switch ((char)kind)
        {
            case 'h':
                reader.ReadValueSafe(out int version);
                if (version != Version)
                {
                    // Only the first number stays the same forever.
                    if (IsHost) { network.DisconnectClient(from); return; }
                    Lost("Your friend has another version of the game.");
                    return;
                }
                reader.ReadValueSafe(out friendColor);
                reader.ReadValueSafe(out bool isHiking);
                reader.ReadValueSafe(out float at);
                reader.ReadValueSafe(out bool dawn);
                stream.Clear();
                IsConnected = hadFriend = true;
                friendSaidBye = false;
                Notice = null;
                nextClock = 0f;
                if (network.IsServer) { if (!StartMenu.IsOpen) CoopNote.Show("Your friend is here."); }
                else
                {
                    hour = at;
                    firstDawn = dawn;
                    hiking = isHiking;
                }
                break;

            case 'g':
                HostBeginsNow = hiking = true;
                break;

            case 'c':
                reader.ReadValueSafe(out friendColor);
                if (friend != null) friend.SetColor(ColorOfFriend);
                break;

            case 't':
                reader.ReadValueSafe(out hour);
                reader.ReadValueSafe(out firstDawn);
                if (IsGuest) SetClock();
                break;

            case 'm':
                if (IsConnected) friendLooks = stream.Read(ref reader, Time.realtimeSinceStartupAsDouble);
                break;

            case 's':
                reader.ReadValueSafe(out string line);
                reader.ReadValueSafe(out float seconds);
                reader.ReadValueSafe(out string recording);
                HearFriend(line, seconds, recording);
                break;

            case 'b':
                friendSaidBye = true;
                if (network.IsServer) FriendIsGone("Your friend left the hike.");
                else Lost("Your friend stopped the hike.");
                break;
        }
    }

    private PlayerSettings.FigureColor ColorOfFriend => PlayerSettings.Named(friendColor, IsHost ? PlayerSettings.Role.Guest : PlayerSettings.Role.Host);

    // ---- Every frame ----

    private void OnEnable()
    {
        PlayerSettings.ColorChanged += TellColor;
        SceneManager.sceneLoaded += OnScene;
    }

    private void OnDisable()
    {
        PlayerSettings.ColorChanged -= TellColor;
        SceneManager.sceneLoaded -= OnScene;
    }

    private void TellColor()
    {
        if (IsConnected) Send("color", friendId, (ref FastBufferWriter w) => w.WriteValueSafe(PlayerSettings.Chosen.name));
    }

    private void LateUpdate()
    {
        if (current != this || !IsConnected) return;
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        bool walks = player != null && !StartMenu.IsOpen;

        if (walks && Time.unscaledTime >= nextSend)
        {
            nextSend = Mathf.Max(nextSend + SendEvery, Time.unscaledTime);
            HikerState state = LocalHiker.Of(player).now;
            Send("moves", friendId, (ref FastBufferWriter w) => HikerStream.Write(ref w, Time.realtimeSinceStartupAsDouble, state, SignLook.IsNext || SignLook.IsLooking), NetworkDelivery.Unreliable);
        }
        if (IsHost && walks && Time.unscaledTime >= nextClock)
        {
            nextClock = Time.unscaledTime + ClockEvery;
            ReadClock();
            Send("time", friendId, (ref FastBufferWriter w) => { w.WriteValueSafe(hour); w.WriteValueSafe(firstDawn); });
        }

        if (walks && friend == null && stream.HasAny)
        {
            friend = OtherHiker.Make(player, ColorOfFriend);
            friend.Source = (ref HikerState state) => stream.Show(ref state, Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime);
        }
    }

    private void ReadClock()
    {
        if (clock == null) clock = FindAnyObjectByType<DayClock>();
        if (clock == null || StartMenu.IsOpen) return;
        hour = clock.Hour;
        firstDawn = clock.FirstDawn;
    }

    private void SetClock()
    {
        if (clock == null) clock = FindAnyObjectByType<DayClock>();
        if (clock == null || hour < 0f || StartMenu.IsOpen) return;
        clock.FirstDawn = firstDawn;
        clock.Hour = hour;
    }

    // ---- In the scene ----

    private void OnScene(Scene scene, LoadSceneMode mode)
    {
        player = null;
        clock = null;
        if (!IsGuest || scene.name != Lot) return;
        if (!HostBeginsNow) SetClock();
        HostBeginsNow = false;
        player = FindAnyObjectByType<PlayerMovement>();
        StandBeside(player);
    }

    // Next to where the host began, and not in him, the jeep or anything else.
    private void StandBeside(PlayerMovement who)
    {
        const float apart = 1.5f;
        Transform me = who.transform;
        Vector3 start = me.position;
        for (int i = 0; i < 8; i++)
        {
            float angle = (i % 2 == 0 ? 1f : -1f) * (90f + 45f * (i / 2));
            Vector3 spot = start + Quaternion.Euler(0f, me.eulerAngles.y + angle, 0f) * Vector3.forward * apart;
            if (!Physics.Raycast(spot + Vector3.up, Vector3.down, out RaycastHit ground, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            spot = ground.point + Vector3.up * 1.03f;
            if (Physics.CheckCapsule(spot + Vector3.up * 0.5f, spot + Vector3.down * 0.45f, 0.48f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (stream.HasAny && (stream.Latest.position - spot).sqrMagnitude < 1f) continue;
            me.position = spot;
            who.GetComponent<Rigidbody>().position = spot;
            return;
        }
    }

    // ---- Talking ----

    private const float Hears = 14f, WholeVoice = 3f; // meters

    private bool IsNear => player != null && friend != null && (friend.transform.position - player.transform.position).sqrMagnitude < Hears * Hears;

    // The player said something, so the friend may hear it.
    public static void Tell(string line, float seconds, AudioClip recording)
    {
        if (IsConnected && current != null) current.Send("says", current.friendId, (ref FastBufferWriter w) => { w.WriteValueSafe(line); w.WriteValueSafe(seconds); w.WriteValueSafe(recording != null ? recording.name : ""); });
    }

    private void HearFriend(string line, float seconds, string recording)
    {
        if (player == null || !IsNear) return;
        speaksUntil = Time.time + seconds + 0.5f;
        float far = (friend.transform.position - player.transform.position).magnitude;
        PlayerThoughts.Of(player).Hear(line, seconds, Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(WholeVoice, Hears, far)));
        AudioClip voice = VoiceLines.RecordingOf(line, recording);
        if (voice != null) friend.Speak(voice);
    }
}
