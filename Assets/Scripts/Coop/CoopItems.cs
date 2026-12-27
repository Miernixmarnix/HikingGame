using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// The things of a hike together. Every item exists once, and has the same save id in both games. Each hiker has his own
// stick and knife; everything else is for both.
//
// The host decides who gets an item: he takes it at once, and the friend asks first. What is thrown, dropped or kicked is
// simulated by the game of whoever did that, and the other game shows the same flight, exactly in time with the hiker it shows
// (see HikerStream). LostItems also works only there. When both move the same thing at once, the host wins: he counts
// the turns of every item, and what still comes in from an older turn is ignored.
public class CoopItems
{
    public delegate void Fill(ref FastBufferWriter writer);

    private enum Kind : byte { Take, Ask, Grant, Deny, LetGo, Claim, Rest, Back, Moves, Knock, Entry, End, Cut }
    private enum Who : byte { Nobody, Me, Friend }

    private const float SendEvery = 1f / 30f, Nudge = 0.02f, Fast = 0.3f, FliesOn = 0.12f;
    private const int MostAtOnce = 20;

    private struct Moment { public double at; public Vector3 position; public Quaternion turn; }

    private class Thing
    {
        public string id;
        public uint key;                // the id as a number
        public ushort turn;
        public ThrowableItem item;      // null as long as somebody has it and it was never seen here
        public Who holder, moves;       // moves = whose game simulates it
        public bool mine;               // who moved it last also brings it back when it is lost
        public Vector3 rested, speed;   // speed = as it is shown
        public readonly List<Moment> moments = new List<Moment>();
        public readonly Queue<(double at, Action does)> later = new Queue<(double, Action)>();
    }

    // Null in a hike alone, and while there is no friend.
    public static CoopItems Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Current = null;

    private readonly CoopGame game;
    private readonly Dictionary<string, Thing> things = new Dictionary<string, Thing>();
    private readonly Dictionary<uint, Thing> byKey = new Dictionary<uint, Thing>();
    private readonly PlayerMovement player;
    private readonly Inventory inventory;
    private readonly SaveSystem saves;
    private readonly CoopSave.Friend friend;    // only on the computer of the host
    private bool ready;                         // both know the same
    private uint asked;
    private float askedAt, nextSend;

    // Made anew in every scene, and for every friend who comes.
    public CoopItems(CoopGame game, PlayerMovement player, SaveSystem saves, CoopSave.Friend friend)
    {
        Current = this;
        this.game = game;
        this.player = player;
        this.saves = saves;
        this.friend = friend;
        inventory = player.GetComponent<Inventory>();
        if (CoopGame.IsHost) TellAll();
    }

    // ---- For the rest of the game ----

    // Can't be picked up while the friend just took it, or before both games know the same.
    public static bool CanTake(ThrowableItem item) => Current == null || Current.IsFree(item);

    // Whether LostItems of this game looks after it.
    public static bool IsMine(ThrowableItem item) => Current == null ? !CoopGame.IsGuest : Current.ready && (Current.Of(item)?.mine ?? true);

    // Returns true when the host has to be asked first. The item comes by itself when it may.
    public static bool Asks(ThrowableItem item) => Current != null && Current.Ask(item);
    public static void Took(ThrowableItem item) => Current?.TakeMine(item);
    public static void LetGo(ThrowableItem item) => Current?.LetGoMine(item);
    public static void CameBack(ThrowableItem item) => Current?.BackMine(item);
    public static void Knocked(ThrowableItem item, int on, float loudness) => Current?.Knock(item, on, loudness);
    public static void Cut(Choppable wood, Vector3 point, Vector3 normal, Vector3 along, float size, Vector3 push, bool marks) => Current?.TellCut(wood, point, normal, along, size, push, marks);

    // The friend has it, so it can't also lie in this scene.
    public static bool FriendHas(string id) => CoopSave.Current != null && CoopSave.Current.friends.Exists(one => one.has.Contains(id));

    // For testing.
    public static string Report()
    {
        if (Current == null) return "no items together";
        List<string> all = new List<string>();
        foreach (Thing t in Current.things.Values) all.Add($"{Short(t.id)} {t.holder}/{t.moves}{(t.item != null && t.item.gameObject.activeInHierarchy ? " " + t.item.transform.position.ToString("0.00") : " -")}");
        all.Sort(StringComparer.Ordinal);
        return (Current.ready ? "" : "NOT READY ") + string.Join("; ", all);
    }

    public static string Describe(ThrowableItem item)
    {
        Thing t = Current?.Of(item);
        return t == null ? "-" : $"{t.holder}/{t.moves} turn {t.turn} shown {Current.game.FriendTime:0.000} moments {string.Join(" ", t.moments.ConvertAll(m => $"{m.at:0.000}{m.position:0.0}"))}";
    }

    public static string Short(string id)
    {
        string[] parts = id.Split('#');
        return parts[0].Substring(Mathf.Max(0, parts[0].Length - 4)) + (parts.Length > 1 ? "#" + parts[1] : "");
    }

    private Thing Of(ThrowableItem item) => things.TryGetValue(item.saveId, out Thing t) ? t : null;

    // Never taken yet: then only its own hiker sees it.
    private static bool IsUntouchedOwn(ThrowableItem item) => !item.WasTaken && SaveSystem.IsOwn(item.saveId);

    private Thing Add(string id)
    {
        if (things.TryGetValue(id, out Thing known)) return known;
        uint key = 2166136261;
        foreach (char one in id) key = (key ^ one) * 16777619;
        Thing t = new Thing { id = id, key = key };
        things.Add(id, t);
        byKey[key] = t;
        return t;
    }

    private bool IsFree(ThrowableItem item)
    {
        if (!ready) return false;
        Thing t = Of(item);
        return t == null ? IsUntouchedOwn(item) : t.holder == Who.Nobody;
    }

    // ---- What this player does ----

    private bool Ask(ThrowableItem item)
    {
        if (CoopGame.IsHost || IsUntouchedOwn(item)) return false;
        Thing t = Of(item);
        if (t == null || !ready || t.holder != Who.Nobody) return true;
        if (asked == t.key && Time.unscaledTime < askedAt + 2f) return true;
        asked = t.key;
        askedAt = Time.unscaledTime;
        Send(Kind.Ask, (ref FastBufferWriter w) => w.WriteValueSafe(t.key));
        return true;
    }

    private void TakeMine(ThrowableItem item)
    {
        Thing t = Add(item.saveId);
        bool granted = CoopGame.IsGuest && t.holder == Who.Me;
        t.item = item;
        t.holder = Who.Me;
        t.moves = Who.Nobody;
        t.mine = true;
        t.later.Clear();
        t.moments.Clear();
        if (granted) return;
        if (CoopGame.IsHost) t.turn++;
        Forget(t.id);
        Send(Kind.Take, (ref FastBufferWriter w) => { w.WriteValueSafe(t.id); w.WriteValueSafe(t.turn); });
    }

    private void LetGoMine(ThrowableItem item)
    {
        Thing t = Add(item.saveId);
        t.item = item;
        t.holder = Who.Nobody;
        t.moves = Who.Me;
        t.mine = true;
        if (CoopGame.IsHost) t.turn++;
        Send(Kind.LetGo, (ref FastBufferWriter w) => { w.WriteValueSafe(t.id); w.WriteValueSafe(t.turn); WritePlace(ref w, t.item); w.WriteValueSafe(item.transform.localScale.x); });
    }

    private void Claim(Thing t)
    {
        t.moves = Who.Me;
        t.mine = true;
        if (CoopGame.IsHost) t.turn++;
        Send(Kind.Claim, (ref FastBufferWriter w) => { w.WriteValueSafe(t.key); w.WriteValueSafe(t.turn); WritePlace(ref w, t.item); });
    }

    private void Rest(Thing t, Kind kind)
    {
        t.moves = Who.Nobody;
        t.rested = t.item.transform.position;
        Send(kind, (ref FastBufferWriter w) => { w.WriteValueSafe(t.key); w.WriteValueSafe(t.turn); WritePlace(ref w, t.item); w.WriteValueSafe(t.item.IsFixed); });
    }

    private void BackMine(ThrowableItem item)
    {
        Thing t = Of(item);
        if (t == null) return;
        if (CoopGame.IsHost) t.turn++;
        Rest(t, Kind.Back);
    }

    private void Knock(ThrowableItem item, int on, float loudness)
    {
        Thing t = Of(item);
        if (t == null || t.moves != Who.Me) return;
        Send(Kind.Knock, (ref FastBufferWriter w) => { w.WriteValueSafe(t.key); w.WriteValueSafe(t.turn); w.WriteValueSafe((byte)on); w.WriteValueSafe(loudness); });
    }

    private void TellCut(Choppable wood, Vector3 point, Vector3 normal, Vector3 along, float size, Vector3 push, bool marks)
    {
        Vector3 at = wood.transform.position;
        Send(Kind.Cut, (ref FastBufferWriter w) =>
        {
            w.WriteValueSafe(at);
            w.WriteValueSafe(point);
            w.WriteValueSafe(normal);
            w.WriteValueSafe(along);
            w.WriteValueSafe(size);
            w.WriteValueSafe(push);
            w.WriteValueSafe(marks);
        });
    }

    // ---- Every frame ----

    public void Update()
    {
        double shown = game.FriendTime;
        foreach (Thing t in new List<Thing>(things.Values))
        {
            while (t.later.Count > 0 && t.later.Peek().at <= shown) t.later.Dequeue().does();
            if (t.item == null) continue;
            if (t.item.Follows) Show(t, shown);
            else if (ready && t.holder == Who.Nobody && t.later.Count == 0) Watch(t);
        }
        if (!ready || Time.unscaledTime < nextSend) return;
        nextSend = Mathf.Max(nextSend + SendEvery, Time.unscaledTime);
        SendMoves();
    }

    // Something that lies there moves: this player walked into it, hit it, or threw something against it.
    private void Watch(Thing t)
    {
        if (t.moves == Who.Me)
        {
            if (t.item.IsLying) Rest(t, Kind.Rest);
        }
        else if (t.moves == Who.Nobody && t.item.IsMoving && ((t.item.transform.position - t.rested).sqrMagnitude > Nudge * Nudge || t.item.Speed > Fast)) Claim(t);
    }

    private void SendMoves()
    {
        List<Thing> moving = new List<Thing>();
        foreach (Thing t in things.Values) if (t.moves == Who.Me && t.holder == Who.Nobody && t.item != null && moving.Count < MostAtOnce) moving.Add(t);
        if (moving.Count == 0) return;
        Send(Kind.Moves, (ref FastBufferWriter w) =>
        {
            w.WriteValueSafe((byte)moving.Count);
            foreach (Thing t in moving)
            {
                w.WriteValueSafe(t.key);
                w.WriteValueSafe(t.turn);
                WritePlace(ref w, t.item);
            }
        }, false);
    }

    private static void Show(Thing t, double shown)
    {
        List<Moment> all = t.moments;
        if (all.Count == 0) return;
        while (all.Count > 1 && all[1].at <= shown)
        {
            float took = (float)(all[1].at - all[0].at);
            t.speed = took > 0.001f ? (all[1].position - all[0].position) / took : Vector3.zero;
            all.RemoveAt(0);
        }
        Moment a = all[0];
        if (all.Count == 1 || shown <= a.at)
        {
            // Nothing new yet, so it flies on for a moment.
            float on = Mathf.Clamp((float)Math.Min(shown - a.at, 1.0), 0f, FliesOn);
            t.item.FollowTo(a.position + t.speed * on, a.turn);
            return;
        }
        Moment b = all[1];
        float u = Mathf.Clamp01((float)((shown - a.at) / (b.at - a.at)));
        t.item.FollowTo(Vector3.Lerp(a.position, b.position, u), Quaternion.Slerp(a.turn, b.turn, u));
    }

    // ---- What the friend's game tells ----

    public void Hear(ref FastBufferReader r, double at)
    {
        r.ReadValueSafe(out byte kindNumber);
        Kind kind = (Kind)kindNumber;
        switch (kind)
        {
            case Kind.Take:
            {
                r.ReadValueSafe(out string id);
                r.ReadValueSafe(out ushort turn);
                Thing t = Add(id);
                t.turn = turn;
                GiveToFriend(t);
                HideAt(t, at);
                break;
            }

            case Kind.Ask:
            {
                r.ReadValueSafe(out uint key);
                if (!byKey.TryGetValue(key, out Thing t) || t.holder != Who.Nobody || t.item == null)
                {
                    Send(Kind.Deny, (ref FastBufferWriter w) => w.WriteValueSafe(key));
                    break;
                }
                t.turn++;
                GiveToFriend(t);
                t.later.Clear();
                t.item.PutAway();
                Send(Kind.Grant, (ref FastBufferWriter w) => { w.WriteValueSafe(key); w.WriteValueSafe(t.turn); w.WriteValueSafe(false); });
                break;
            }

            case Kind.Deny:
                asked = 0;
                break;

            case Kind.Grant:
            {
                r.ReadValueSafe(out uint key);
                r.ReadValueSafe(out ushort turn);
                r.ReadValueSafe(out bool quietly);
                asked = 0;
                if (!byKey.TryGetValue(key, out Thing t)) break;
                t.turn = turn;
                Receive(t, quietly);
                break;
            }

            case Kind.LetGo:
            {
                r.ReadValueSafe(out string id);
                r.ReadValueSafe(out ushort turn);
                Moment place = ReadPlace(ref r, at);
                r.ReadValueSafe(out float size);
                Thing t = Add(id);
                t.turn = turn;
                Forget(id);
                FriendMoves(t, place, size);
                break;
            }

            case Kind.Claim:
            {
                if (!Read(ref r, out Thing t)) break;
                Moment place = ReadPlace(ref r, at);
                if (t.moves != Who.Me || CoopGame.IsGuest) FriendMoves(t, place, 1f);
                break;
            }

            case Kind.Rest:
            case Kind.Back:
            {
                if (!Read(ref r, out Thing t)) break;
                Moment place = ReadPlace(ref r, at);
                r.ReadValueSafe(out bool isStuck);
                if (t.moves == Who.Me && CoopGame.IsHost) break;
                t.moves = Who.Nobody;
                t.mine = false;
                if (kind == Kind.Rest) t.moments.Add(place);
                t.later.Enqueue((at, () =>
                {
                    LieAt(t, place, isStuck);
                    if (kind == Kind.Back) t.item.Thud(LostItems.ThudVolume);
                }));
                break;
            }

            case Kind.Moves:
            {
                r.ReadValueSafe(out byte count);
                for (int i = 0; i < count; i++)
                {
                    r.ReadValueSafe(out uint key);
                    r.ReadValueSafe(out ushort turn);
                    Moment place = ReadPlace(ref r, at);
                    if (!byKey.TryGetValue(key, out Thing t) || t.turn != turn || t.moves != Who.Friend) continue;
                    if (t.moments.Count == 0 || t.moments[t.moments.Count - 1].at < at) t.moments.Add(place);
                }
                break;
            }

            case Kind.Knock:
            {
                if (!Read(ref r, out Thing t)) break;
                r.ReadValueSafe(out byte on);
                r.ReadValueSafe(out float loudness);
                t.later.Enqueue((at, () => { if (t.item != null) t.item.PlayImpact(on, loudness); }));
                break;
            }

            case Kind.Entry:
                HearEntry(ref r, at);
                break;

            case Kind.End:
                HearEnd();
                break;

            case Kind.Cut:
                HearCut(ref r);
                break;
        }
    }

    // False for something from before the last change.
    private bool Read(ref FastBufferReader r, out Thing t)
    {
        r.ReadValueSafe(out uint key);
        r.ReadValueSafe(out ushort turn);
        if (!byKey.TryGetValue(key, out t)) return false;
        if (CoopGame.IsGuest) t.turn = turn;
        return t.turn == turn && t.holder == Who.Nobody;
    }

    private void GiveToFriend(Thing t)
    {
        t.holder = Who.Friend;
        t.moves = Who.Nobody;
        t.mine = false;
        t.moments.Clear();
        Forget(t.id);
        if (friend != null) friend.has.Add(t.id);
    }

    // Nobody waits for it anymore, and the friend doesn't have it either.
    private static void Forget(string id)
    {
        if (CoopSave.Current == null) return;
        foreach (CoopSave.Friend one in CoopSave.Current.friends)
        {
            one.has.RemoveAll(i => i == id);
            one.left.RemoveAll(i => i == id);
        }
    }

    private void HideAt(Thing t, double at) => t.later.Enqueue((at, () => { if (t.item != null && t.holder == Who.Friend) t.item.PutAway(); }));

    // From his hand, or because he kicked it.
    private void FriendMoves(Thing t, Moment from, float size)
    {
        t.holder = Who.Nobody;
        t.moves = Who.Friend;
        t.mine = false;
        t.moments.Add(from);
        t.speed = Vector3.zero;
        t.later.Enqueue((from.at, () =>
        {
            Make(t);
            if (t.item == null || t.holder != Who.Nobody) return;
            t.item.gameObject.SetActive(true);
            t.item.Follow(true);
            t.item.FollowTo(from.position, from.turn);
            t.item.GrowFrom(size);
        }));
    }

    private void LieAt(Thing t, Moment place, bool isStuck)
    {
        Make(t);
        if (t.item == null) return;
        t.item.gameObject.SetActive(true);
        t.item.LieAt(place.position, place.turn, isStuck);
        t.rested = place.position;
    }

    private void Make(Thing t)
    {
        if (t.item == null) t.item = saves.MakeItem(t.id);
    }

    // The host said yes.
    private void Receive(Thing t, bool quietly)
    {
        Make(t);
        if (t.item == null) return;
        t.holder = Who.Me;
        t.moves = Who.Nobody;
        t.later.Clear();
        t.moments.Clear();
        t.item.gameObject.SetActive(true);
        if (quietly) inventory.Take(t.item);
        else player.GetComponentInChildren<PlayerInteraction>().PickUp(t.item);
        if (inventory.Carries(t.id)) { t.mine = true; return; }

        // No room anymore, because something else came first.
        t.item.LieAt(t.item.transform.position, t.item.transform.rotation, false);
        LetGoMine(t.item);
    }

    private void HearCut(ref FastBufferReader r)
    {
        r.ReadValueSafe(out Vector3 at);
        r.ReadValueSafe(out Vector3 point);
        r.ReadValueSafe(out Vector3 normal);
        r.ReadValueSafe(out Vector3 along);
        r.ReadValueSafe(out float size);
        r.ReadValueSafe(out Vector3 push);
        r.ReadValueSafe(out bool marks);
        // Both have the same trees, so the nearest one is the right one. A log may be shaking just now.
        Choppable wood = null;
        float nearest = 0.5f * 0.5f;
        foreach (Choppable one in UnityEngine.Object.FindObjectsByType<Choppable>())
        {
            float away = (one.transform.position - at).sqrMagnitude;
            if (away >= nearest) continue;
            nearest = away;
            wood = one;
        }
        ThrowableItem knife = inventory.bag.PrefabWith(SaveSystem.KnifeId);
        if (wood != null && knife != null) knife.GetComponent<Knife>().ShowHit(wood, point, normal, along, size, push, marks);
    }

    // ---- The friend comes into the scene: the host tells how everything is ----

    private void TellAll()
    {
        foreach (ThrowableItem item in UnityEngine.Object.FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include))
        {
            if (!item.enabled || IsUntouchedOwn(item) || things.ContainsKey(item.saveId)) continue;
            bool carried = inventory.Carries(item.saveId);
            if (item.IsHeld && !carried) continue; // the friend has it
            Thing t = Add(item.saveId);
            t.item = item;
            t.mine = true;
            t.holder = carried ? Who.Me : Who.Nobody;
            t.moves = !carried && !item.IsLying ? Who.Me : Who.Nobody;
            t.rested = item.transform.position;
        }
        foreach (string id in friend.has) Add(id).holder = Who.Friend;

        double now = Time.realtimeSinceStartupAsDouble;
        foreach (Thing t in things.Values)
        {
            Send(Kind.Entry, (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(t.id);
                w.WriteValueSafe(t.turn);
                w.WriteValueSafe((byte)t.holder);
                w.WriteValueSafe(t.moves == Who.Me);
                bool lies = t.holder == Who.Nobody;
                w.WriteValueSafe(lies && t.item.WasTaken);
                w.WriteValueSafe(lies && t.item.IsFixed);
                if (lies) WritePlace(ref w, t.item);
            });
        }
        Send(Kind.End, null);
        ready = true;

        // What he had to leave behind the last time, and that nobody took.
        foreach (string id in new List<string>(friend.left))
        {
            if (!things.TryGetValue(id, out Thing t) || t.holder != Who.Nobody || t.item == null) continue;
            t.turn++;
            GiveToFriend(t);
            t.item.PutAway();
            Send(Kind.Grant, (ref FastBufferWriter w) => { w.WriteValueSafe(t.key); w.WriteValueSafe(t.turn); w.WriteValueSafe(true); });
        }
    }

    private void HearEntry(ref FastBufferReader r, double at)
    {
        r.ReadValueSafe(out string id);
        r.ReadValueSafe(out ushort turn);
        r.ReadValueSafe(out byte holder);
        r.ReadValueSafe(out bool moves);
        r.ReadValueSafe(out bool taken);
        r.ReadValueSafe(out bool isStuck);
        Thing t = Add(id);
        t.turn = turn;
        t.item = Array.Find(UnityEngine.Object.FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include), one => one.enabled && one.saveId == id);
        switch ((Who)holder)
        {
            case Who.Me: // the host
                if (t.item != null) { inventory.Remove(t.item); t.item.PutAway(); }
                GiveToFriend(t);
                break;

            case Who.Friend: // that is this player
                if (inventory.Carries(id)) { t.holder = Who.Me; t.mine = true; }
                else Receive(t, true);
                break;

            default:
                Moment place = ReadPlace(ref r, at);
                if (inventory.Carries(id)) inventory.Remove(t.item);
                LieAt(t, place, isStuck);
                if (t.item == null) break;
                t.item.WasTaken = taken;
                if (moves) FriendMoves(t, place, 1f);
                break;
        }
    }

    private void HearEnd()
    {
        ready = true;
        foreach (ThrowableItem item in UnityEngine.Object.FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include))
        {
            if (!item.enabled || things.ContainsKey(item.saveId) || IsUntouchedOwn(item)) continue;
            if (inventory.Carries(item.saveId)) TakeMine(item);
            else UnityEngine.Object.Destroy(item.gameObject);
        }
    }

    // ---- The friend is gone, or this scene is ----

    public void Stop()
    {
        if (Current != this) return;
        Current = null;
        foreach (Thing t in things.Values)
        {
            while (t.later.Count > 0) t.later.Dequeue().does();
            // What was still flying falls down here.
            if (t.item != null && t.item.Follows) t.item.Loose();
        }
        things.Clear();
    }

    // What a friend had of the things for both, falls down around where he stood. His own stick and knife go with him.
    public static void Drop(CoopSave.Friend who, Vector3 stood, SaveSystem saves)
    {
        int count = 0;
        foreach (string id in new List<string>(who.has))
        {
            if (SaveSystem.IsOwnOf(id, who.number)) continue;
            ThrowableItem item = Array.Find(UnityEngine.Object.FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include), one => one.enabled && one.saveId == id);
            if (item == null) item = saves.MakeItem(id);
            who.has.Remove(id);
            if (item == null) continue;
            if (!who.left.Contains(id)) who.left.Add(id);
            item.gameObject.SetActive(true);
            // Never on the other side of a rock or a tree.
            Vector3 way = Quaternion.Euler(0f, count * 137.5f, 0f) * Vector3.forward * (0.35f + 0.07f * count), from = stood + Vector3.down * 0.3f;
            if (Physics.SphereCast(from, 0.15f, way.normalized, out RaycastHit hit, way.magnitude + 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) way = way.normalized * Mathf.Max(0f, hit.distance - 0.2f);
            item.Release(from + way, Vector3.zero, Vector3.zero, null);
            count++;
        }
    }

    // The items of the friend who is here now are told to him first.
    public static void Stay(Action does)
    {
        CoopItems now = Current;
        does();
        if (now == null) return;
        foreach (ThrowableItem item in ThrowableItem.Out.ToArray()) if (item.enabled && !item.IsHeld && item.WasTaken && !now.things.ContainsKey(item.saveId)) now.LetGoMine(item);
    }

    // ---- Parts of a message ----

    private void Send(Kind kind, Fill fill, bool sure = true) => game.SendItem((ref FastBufferWriter w) =>
    {
        w.WriteValueSafe((byte)kind);
        fill?.Invoke(ref w);
    }, sure);

    private static void WritePlace(ref FastBufferWriter w, ThrowableItem item)
    {
        w.WriteValueSafe(item.transform.position);
        Quaternion turn = item.transform.rotation;
        for (int i = 0; i < 4; i++) w.WriteValueSafe((short)Mathf.RoundToInt(turn[i] * 32767f));
    }

    private static Moment ReadPlace(ref FastBufferReader r, double at)
    {
        r.ReadValueSafe(out Vector3 position);
        Quaternion turn = default;
        for (int i = 0; i < 4; i++)
        {
            r.ReadValueSafe(out short part);
            turn[i] = part / 32767f;
        }
        return new Moment { at = at, position = position, turn = turn.normalized };
    }
}
