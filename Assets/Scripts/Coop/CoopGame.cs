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

    public const string Lot = "ArubaStartScene", Trail = "ArubaTrailScene"; // a hike together goes no further yet
    private const int Newest = 3;                // both games need the same. Raise it when a message changes
#if TRAILHEAD_TEST || DEVELOPMENT_BUILD
    private static int Version => System.Environment.CommandLine.Contains("-oldversion") ? Newest - 1 : Newest;
#else
    private static int Version => Newest;
#endif
    private const float SendEvery = 1f / 30f, ClockEvery = 3f, Patience = 40f;
    private const int LostAfter = 20000;         // milliseconds without any sign of life

    private static CoopGame current;

    public static Phase Now { get; private set; }
    public static bool IsHost { get; private set; }
    public static bool IsGuest { get; private set; }
    public static string Code { get; private set; }

    // The friend is really there.
    public static bool IsConnected { get; private set; }

    // This hike is one of the two together, also when the friend has left again. It has its own save, see CoopSave. The start
    // menu ends it.
    public static bool IsShared { get; private set; }

    // What went wrong or what happened, for the page in the menu.
    public static string Notice { get; set; }

    // The friend is saying something close by, or is about to. Then this player waits with his own line.
    public static bool FriendSpeaks => IsConnected && current != null && current.FriendIsHere && (Time.time < current.speaksUntil || IsGuest && current.friendLooks && current.IsNear);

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
        welcome = null;
        FriendAtBushes = PassNow = FriendIsReady = HostSpeaksFirst = FriendAtTop = WinNow = false;
        Code = Notice = null;
        BytesSent = BytesReceived = 0;
    }

    private static Task closing = Task.CompletedTask;
    private static int attempt;

    private NetworkManager network;
    private UnityTransport transport;
    private ISession session;
    private ulong friendId;
    private bool backgroundBefore, hiking, hadFriend, openedAlone, friendLooks, saidBye, greeted;
    private float nextSend, nextClock, speaksUntil = -1f;
    private readonly HikerStream stream = new HikerStream();
    private OtherHiker friend;
    private PlayerMovement player;
    private string friendColor;
    private DayClock clock;
    private float hour = -1f;
    private bool firstDawn;
    private SaveSystem saves;
    private Inventory inventory;
    private float saveAt = -1f;

    // Every scene of the hike has the next number, so nothing from the scene before is mixed up with this one.
    private byte visit, friendVisit, toldVisit;
    private int nextVisit = -1;
    private Vector3 friendStood;
    private float friendYaw;
    private CoopSave.Friend known;      // the friend who is here now, on the computer of the host

    // ---- For the menus ----

    public static void Host() => Begin(null, false);
    public static void Join(string code) => Begin(code.Trim().ToUpperInvariant(), false);

    // From the Escape menu: this hike alone becomes one for two. What was saved stays as it is now.
    public static void OpenThisHike(SaveSystem save)
    {
        save.Save();
        bool goesOn = IsShared; // the friend of before may come back, or somebody else
        Begin(null, !goesOn);
        current.hiking = true;
        current.visit = 1;
        if (goesOn) return;
        CoopSave.Current = new CoopSave();
    }

    // The host begins. The friend comes along when he is there already, and otherwise as soon as he joins.
    public static void BeginHike(bool goesOn)
    {
        CoopSave save = goesOn ? CoopSave.Read() : null;
        if (save == null) CoopSave.PutAside();
        CoopSave.Current = save ?? new CoopSave();
        IsShared = true;
        current.hiking = true;
        current.nextVisit = 1;
        if (save != null) (current.hour, current.firstDawn) = (save.host.timeOfDay, save.host.firstDawn);
        if (IsConnected) current.Greet(save == null, save != null ? save.host.scene : Lot, save != null ? save.host.playerPosition : Vector3.zero);
    }

    // The start menu is open again.
    public static void HikeIsOver()
    {
        IsShared = false;
        CoopSave.Current = null;
        SaveSystem.HandOver(null);
    }

    // Right before the scene of the hike is loaded. Returns which one that is.
    public static string EnterHike()
    {
        IsShared = true;
        if (IsHost)
        {
            SaveData mine = CoopSave.Current.host;
            SaveSystem.HandOver(mine.scene != "" ? mine : null);
            return mine.scene != "" ? mine.scene : Lot;
        }
        current.nextVisit = welcome.visit;
        SaveSystem.HandOver(welcome.hasData ? welcome.data : null);
        return welcome.scene;
    }

    // What the host says about the hike that the friend comes into.
    [Serializable]
    private class Welcome
    {
        public int visit, number;
        public string scene;
        public bool fromTheBeginning, hasData, hasWon;
        public Vector3 beside;      // where the host is
        public float hour;
        public bool firstDawn;
        public SaveData data;       // what he had here before
    }

    private static Welcome welcome;

    // The friend's hike goes on without the first moments when it was already busy.
    public static bool HostIsHiking => IsGuest && welcome != null;
    public static bool HostBeginsNow => HostIsHiking && welcome.fromTheBeginning;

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
        welcome = null;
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
        if (sayBye) SayBye();
        // Nobody came, so it is still a hike alone.
        if (openedAlone && !hadFriend)
        {
            IsShared = false;
            CoopSave.Current = null;
        }
        CoopChat.End();
        items?.Stop();
        items = null;
        welcome = null;
        if (friend != null) Destroy(friend.gameObject);
        Application.runInBackground = backgroundBefore;
        closing = Finish(session, network, IsHost);
        current = null;
        session = null;
        Now = Phase.Off;
        IsHost = IsGuest = IsConnected = false;
        Code = null;
        PlayerSettings.SetRole(PlayerSettings.Role.Alone);
        Destroy(gameObject);
    }

    // A moment later, so the last message still goes out.
    private static async Task Finish(ISession session, NetworkManager network, bool hosts)
    {
        try
        {
            // Also over a slow line, and while the menu is loading, which holds up the messages too.
            await Task.Delay(300);
            for (int i = 0; i < 20; i++) await Task.Delay(25);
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

    // A moment before the game stops, or the friend would think that the connection was lost.
    public static void SayBye()
    {
        if (!IsConnected || current.saidBye) return;
        current.Send("bye", current.friendId);
        current.saidBye = true;
    }

    private void OnApplicationQuit()
    {
        SayBye();
        if (network != null && network.IsListening) network.Shutdown();
        if (session != null) _ = session.LeaveAsync();
    }

    // The guest goes back to the start menu, and the host just hikes on.
    private void Lost(string what)
    {
        if (current != this) return;
        bool inHike = IsShared && !StartMenu.IsOpen, guest = IsGuest;
        if (!guest) LetFriendGo();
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
        LetFriendGo();
        speaksUntil = -1f;
        if (friend != null) Destroy(friend.gameObject);
        friend = null;
        stream.Clear();
        if (!StartMenu.IsOpen) CoopNote.Show(what);
        Notice = what;
        _ = MakeRoom();
    }

    private void LetFriendGo()
    {
        if (hiking && saves != null && saves.IsLoaded && !StartMenu.IsOpen) saves.Save(); // with where he stood
        IsConnected = friendLooks = greeted = FriendAtBushes = FriendAtTop = false;
        CoopChat.End();
        friendVisit = 0;
        known = null;
        items?.Stop();
        items = null;
        if (hiking && player != null && nextVisit < 0 && saves != null && saves.IsLoaded && !StartMenu.IsOpen) TakeCareOfThings();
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TRAILHEAD_TEST
            if (kind != "bye" && Hold(writer, to, how)) return; // what is held back ends with this hike
#endif
            network.CustomMessagingManager.SendUnnamedMessage(to, writer, how);
        }
        finally
        {
            writer.Dispose();
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TRAILHEAD_TEST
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

    // Somebody with another version goes by himself when he hears which one this is, so he can read why.
    private async Task SendAway(ulong who)
    {
        await Awaitable.WaitForSecondsAsync(5f);
        if (current == this && network != null && network.IsServer && !IsConnected && network.ConnectedClients.ContainsKey(who)) network.DisconnectClient(who);
    }

    private void SendHello(bool host)
    {
        Send("hello", friendId, (ref FastBufferWriter w) =>
        {
            w.WriteValueSafe(Version);
            w.WriteValueSafe(PlayerSettings.Chosen.name);
            w.WriteValueSafe(host ? "" : AuthenticationService.Instance.PlayerId);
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
                    if (IsHost) { _ = SendAway(from); return; }
                    Lost("Your friend has another version of the game.");
                    return;
                }
                reader.ReadValueSafe(out friendColor);
                reader.ReadValueSafe(out friendIs);
                stream.Clear();
                greeted = false;
                friendVisit = toldVisit = 0;
                IsConnected = hadFriend = true;
                friendSaidBye = false;
                Notice = null;
                nextClock = 0f;
                CoopChat.Begin();
                if (!network.IsServer) break;
                if (!StartMenu.IsOpen) CoopNote.Show("Your friend is here.");
                // From now on it really is a hike together, with a save of its own.
                if (openedAlone && !hadFriendBefore) { CoopSave.PutAside(); saveAt = Time.unscaledTime; }
                hadFriendBefore = true;
                break;

            case 'w':
                if (HearLong(ref reader, out string greeting) && IsGuest) welcome = JsonUtility.FromJson<Welcome>(greeting);
                break;

            case 'd':
                if (!HearLong(ref reader, out string bag) || known == null) break;
                known.data = JsonUtility.FromJson<SaveData>(bag);
                break;

            case 'y':
                reader.ReadValueSafe(out friendVisit);
                reader.ReadValueSafe(out friendStood);
                break;

            case 'p':
                reader.ReadValueSafe(out bool atBushes);
                FriendAtBushes = atBushes;
                break;

            case 'x':
                reader.ReadValueSafe(out byte to);
                reader.ReadValueSafe(out bool speaks);
                nextVisit = to;
                PassNow = true;
                HostSpeaksFirst = speaks;
                break;

            case 'v':
                reader.ReadValueSafe(out byte topIn);
                reader.ReadValueSafe(out bool begins);
                reader.ReadValueSafe(out bool atTop);
                if (topIn != visit) break;
                FriendAtTop = atTop;
                if (begins && IsGuest) WinNow = true;
                break;

            case 'g':
                reader.ReadValueSafe(out string message);
                if (IsConnected) CoopChat.Hear(message);
                break;

            case 'l':
                FriendIsReady = true;
                break;

            case 'i':
                reader.ReadValueSafe(out byte itsVisit);
                reader.ReadValueSafe(out double itsTime);
                if (items != null && itsVisit == visit) items.Hear(ref reader, itsTime);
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
                reader.ReadValueSafe(out byte movesIn);
                if (!IsConnected || movesIn != visit || welcome != null && StartMenu.IsOpen) break;
                friendLooks = stream.Read(ref reader, Time.realtimeSinceStartupAsDouble);
                if (stream.Latest.onGround) friendStood = stream.Latest.position;
                friendYaw = stream.Latest.yaw;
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
        if (current != this) return;
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerMovement>();
            if (player != null)
            {
                saves = FindAnyObjectByType<SaveSystem>();
                inventory = player.GetComponent<Inventory>();
                inventory.Changed += () => { if (saveAt < 0f) saveAt = Time.unscaledTime + 1f; };
            }
        }
        bool walks = player != null && !StartMenu.IsOpen && nextVisit < 0;
        if (walks && saveAt >= 0f && Time.unscaledTime > saveAt && saves.IsLoaded)
        {
            saveAt = -1f;
            saves.Save();
        }
        if (IsHost && walks && saves.IsLoaded && IsShared && hiking) TakeCareOfThings();
        if (!IsConnected) return;
        if (walks && saves.IsLoaded) Meet();

        if (walks && Time.unscaledTime >= nextSend)
        {
            nextSend = Mathf.Max(nextSend + SendEvery, Time.unscaledTime);
            HikerState state = LocalHiker.Of(player).now;
            Send("moves", friendId, (ref FastBufferWriter w) => { w.WriteValueSafe(visit); HikerStream.Write(ref w, Time.realtimeSinceStartupAsDouble, state, SignLook.IsNext || SignLook.IsLooking); }, NetworkDelivery.Unreliable);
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
        items?.Update();
    }

    // ---- Being in the same place ----

    private CoopItems items;
    private string friendIs = "";
    private bool hadFriendBefore;

    // The friend is in the same scene, and has loaded it.
    private bool FriendIsHere => IsConnected && friendVisit == visit && visit > 0;
    public static bool IsFriendHere => current != null && current.FriendIsHere;

    // The moment in the friend's game that is on the screen here. Without him on the screen everything happens at once.
    public double FriendTime => friend != null && stream.IsShowing ? stream.Shown : double.MaxValue;

    private void Meet()
    {
        // Somebody joined while the hike was busy already.
        if (IsHost && !greeted) Greet(false, SceneManager.GetActiveScene().name, player.transform.position);
        if (toldVisit != visit)
        {
            toldVisit = visit;
            Vector3 stands = player.transform.position;
            Send("yes", friendId, (ref FastBufferWriter w) => { w.WriteValueSafe(visit); w.WriteValueSafe(stands); });
            if (IsGuest) { items = new CoopItems(this, player, saves, null); saves.Save(); }
        }
        if (IsHost && items == null && FriendIsHere && known != null) items = new CoopItems(this, player, saves, known);
    }

    // The friend hears where the hike is, and gets back what he had.
    private void Greet(bool fromTheBeginning, string scene, Vector3 beside)
    {
        greeted = true;
        known = CoopSave.Current.Find(friendIs);
        SaveData his = known.data;
        bool isNew = his.scene == "";
        his.hasPosition &= his.scene == scene;
        his.scene = scene;
        his.entrance = "";
        ReadClock();
        his.timeOfDay = hour;
        his.firstDawn = firstDawn;
        if (scene != Lot && !his.hasBackpack)
        {
            // On the trail everybody has his gear, also who was never on the parking lot.
            his.hasBackpack = true;
            foreach (string id in new[] { SaveSystem.StickId + "#" + known.number, SaveSystem.KnifeId + "#" + known.number })
            {
                if (his.takenItems.Contains(id)) continue;
                his.takenItems.Add(id);
                known.has.Add(id);
            }
            isNew = false;
        }
        KeepOnlyWhatHeHas(known);
        Welcome says = new Welcome { visit = nextVisit > 0 ? nextVisit : visit, number = known.number, scene = scene, fromTheBeginning = fromTheBeginning, hasData = !isNew, beside = beside, hour = hour, firstDawn = firstDawn, data = his, hasWon = CoopSave.Current.host.doneObjectives.Contains(WinPlace.Once) || saves != null && saves.IsLoaded && saves.IsObjectiveDone(WinPlace.Once) };
        SendLong("welcome", JsonUtility.ToJson(says));
    }

    // The list of the host is the right one, so nothing is ever there twice.
    private static void KeepOnlyWhatHeHas(CoopSave.Friend who)
    {
        List<string> slots = who.data.slots, left = new List<string>(who.has);
        while (slots.Count < Inventory.HotbarSize + 1) slots.Add("");
        for (int i = 0; i < slots.Count; i++) slots[i] = string.Join(",", Array.FindAll(slots[i].Split(','), id => left.Remove(id)));
        if (left.Count == 0) return;
        int bag = slots.Count - 1;
        slots[bag] = (slots[bag] == "" ? "" : slots[bag] + ",") + string.Join(",", left);
    }

    // What somebody carried who isn't here now.
    private void TakeCareOfThings()
    {
        if (CoopSave.Current == null) return;
        foreach (CoopSave.Friend one in CoopSave.Current.friends)
        {
            if (IsConnected && (one == known || !greeted) || !one.has.Exists(id => !SaveSystem.IsOwnOf(id, one.number))) continue;
            bool here = one.data.scene == SceneManager.GetActiveScene().name && one.data.hasPosition;
            CoopItems.Stay(() => CoopItems.Drop(one, here ? one.data.playerPosition : player.transform.position, saves));
            saveAt = Time.unscaledTime + 1f;
        }
    }

    // Called by SaveSystem instead of writing the save of a hike alone.
    public static void Keep(SaveData data)
    {
        if (current != null && IsGuest)
        {
            if (!IsConnected || current.items == null) return;
            SaveData mine = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            mine.throwables.Clear();
            mine.elsewhere.Clear();
            current.SendLong("data", JsonUtility.ToJson(mine));
            return;
        }
        // Not while a hike alone still waits for its first friend.
        if (CoopSave.Current == null || current != null && current.openedAlone && !current.hadFriendBefore) return;
        CoopSave.Current.host = data;
        if (current != null && current.known != null)
        {
            CoopSave.Friend his = current.known;
            if (current.friendStood != Vector3.zero && current.friendVisit == current.visit && current.visit > 0)
            {
                his.data.scene = SceneManager.GetActiveScene().name;
                his.data.hasPosition = true;
                his.data.playerPosition = current.friendStood;
                his.data.playerYaw = current.friendYaw;
            }
            KeepOnlyWhatHeHas(his);
        }
        CoopSave.Current.Write();
    }

    public void SendItem(CoopItems.Fill fill, bool sure)
    {
        Send("item", friendId, (ref FastBufferWriter w) =>
        {
            w.WriteValueSafe(visit);
            w.WriteValueSafe(Time.realtimeSinceStartupAsDouble);
            fill(ref w);
        }, sure ? NetworkDelivery.ReliableSequenced : NetworkDelivery.Unreliable);
    }

    // In pieces that fit in a message. They always arrive, and in their order.
    private const int Piece = 800;
    private readonly List<byte> hearing = new List<byte>();

    private void SendLong(string kind, string text)
    {
        byte[] all = System.Text.Encoding.UTF8.GetBytes(text);
        for (int from = 0; from < all.Length; from += Piece)
        {
            byte[] part = new byte[Mathf.Min(Piece, all.Length - from)];
            Array.Copy(all, from, part, 0, part.Length);
            bool first = from == 0, last = from + Piece >= all.Length;
            Send(kind, friendId, (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(first);
                w.WriteValueSafe(last);
                w.WriteValueSafe(part);
            });
        }
    }

    private bool HearLong(ref FastBufferReader reader, out string text)
    {
        reader.ReadValueSafe(out bool first);
        reader.ReadValueSafe(out bool last);
        reader.ReadValueSafe(out byte[] part);
        if (first) hearing.Clear();
        hearing.AddRange(part);
        text = last ? System.Text.Encoding.UTF8.GetString(hearing.ToArray()) : null;
        return last;
    }

    // ---- Through the bushes together, see BushPassage ----

    // The connection was lost, and this player is on the way to the start menu.
    public static bool IsLeaving => IsShared && Now == Phase.Off && CoopSave.Current == null;

    public static bool FriendAtBushes { get; private set; }
    public static bool PassNow { get; private set; }
    public static bool FriendIsReady { get; private set; }
    public static bool HostSpeaksFirst { get; private set; }

    public static void TellAtBushes(bool there)
    {
        if (IsConnected) current.Send("place", current.friendId, (ref FastBufferWriter w) => w.WriteValueSafe(there));
    }

    // The host sees that both are there, or he goes on alone.
    public static void Pass(bool speaks)
    {
        if (current == null) return;
        byte next = (byte)(current.visit % 250 + 1);
        current.nextVisit = next;
        HostSpeaksFirst = speaks;
        if (IsConnected) current.Send("x", current.friendId, (ref FastBufferWriter w) => { w.WriteValueSafe(next); w.WriteValueSafe(speaks); });
    }

    // ---- At the end of the climb together, see WinPlace ----

    public static bool FriendAtTop { get; private set; }
    public static bool WinNow { get; private set; }
    public static bool HostHasWon => welcome != null && welcome.hasWon;

    public static void TellAtTop(bool there) => SayTop(there, false);

    // The host sees that both are there.
    public static void Win() => SayTop(true, true);

    private static void SayTop(bool there, bool begins)
    {
        if (IsConnected) current.Send("victory", current.friendId, (ref FastBufferWriter w) => { w.WriteValueSafe(current.visit); w.WriteValueSafe(begins); w.WriteValueSafe(there); });
    }

    public static void EndWin() => WinNow = false;

    public static PlayerSettings.FigureColor FriendFigure => current.ColorOfFriend;
    public static Color FriendColor => current != null ? current.ColorOfFriend.color : Color.white;

    public static void SendChat(string message)
    {
        if (IsConnected) current.Send("gab", current.friendId, (ref FastBufferWriter w) => w.WriteValueSafe(message));
    }

    public static void TellReady()
    {
        if (IsConnected) current.Send("loaded", current.friendId);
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
        if (nextVisit < 0) return;
        visit = (byte)nextVisit;
        nextVisit = -1;
        FriendAtBushes = PassNow = FriendIsReady = FriendAtTop = WinNow = false;
        friendStood = Vector3.zero;
        stream.Clear();
        items?.Stop();
        items = null;
        saveAt = Time.unscaledTime + 1f;
        if (!IsGuest || welcome == null) return;

        foreach (ThrowableItem item in FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include)) if (SaveSystem.IsOwn(item.saveId)) item.saveId += "#" + welcome.number;
        if (BushPassage.JustPassed) return; // the bushes know where he comes out
        PlayerMovement me = FindAnyObjectByType<PlayerMovement>();
        if (welcome.fromTheBeginning || welcome.beside == Vector3.zero && !welcome.data.hasPosition) { StandBeside(me); return; }
        hour = welcome.hour;
        firstDawn = welcome.firstDawn;
        SetClock();
        if (!welcome.hasData || !welcome.data.hasPosition) StandNear(me, welcome.beside);
    }

    // On ground that he can walk to from where the host is, so never behind a border, over an edge or in a bush.
    private static void StandNear(PlayerMovement who, Vector3 host)
    {
        Physics.SyncTransforms();
        WalkMap around = new WalkMap(who.transform);
        if (!around.Ground(host, 0.2f, 30f, out RaycastHit below) || !around.Begin(below.point, 3)) return;
        while (!around.IsDone && around.Reach < 8) around.Grow(16);
        PlantCover leaves = PlantCover.InScene();
        float best = float.MaxValue;
        Vector3 spot = below.point;
        foreach (WalkMap.Place place in around.places.Values)
        {
            float away = Vector3.Distance(place.ground, below.point);
            if (away < 1.2f) continue;
            float bad = Mathf.Abs(away - 1.8f) + (1f - place.normal.y) * 8f + (leaves != null ? leaves.Over(place.ground) * 4f : 0f);
            if (bad >= best) continue;
            best = bad;
            spot = place.ground;
        }
        Vector3 look = below.point - spot;
        look.y = 0f;
        spot += Vector3.up * 1.03f;
        Quaternion turn = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : who.transform.rotation;
        who.transform.SetPositionAndRotation(spot, turn);
        Rigidbody body = who.GetComponent<Rigidbody>();
        body.position = spot;
        body.rotation = turn;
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
