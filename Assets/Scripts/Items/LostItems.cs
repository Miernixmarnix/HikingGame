using System.Collections.Generic;
using UnityEngine;

// What the player threw or dropped where they can't get it back, comes back to the path near them: over a border, on top
// of a rock, hidden under a bush, out of the world, or still rolling after a long time. Something that can be seen and
// reached is never moved, however far away it is. Works for every ThrowableItem in every scene; ItemHolder adds it by itself. It also looks at what was
// lying around in the save.
//
// It comes back while the player looks the other way, or after a while anyway. A soft thud tells where.
public class LostItems : MonoBehaviour
{
    private const float LiesFor = 1.6f;             // seconds of lying still before it can come back
    private const float RollsFor = 12f;             // seconds after which something that never stops counts as lying
    private const float WaitsForLook = 2.5f;        // seconds that it waits for the player to look away
    private const float ArmLength = 2.6f, AimBeside = 0.28f;    // a little less than PlayerInteraction, to be sure
    private const float EyesHigh = 1.4f;
    private const float Detour = 90f;               // meters to walk that are still fine, next to 3 times the distance
    public const float ThudVolume = 0.35f;         // part of how loud it lands after a throw
    private const float Hidden = 0.4f;              // part of the view that leaves can take away before it is hidden
    private const float Budget = 0.0015f;           // seconds per frame for looking around

    private class Loose
    {
        public ThrowableItem item;
        public Vector3 fine;            // where it was seen lying within reach
        public bool isFine, isLost, triedNearby;
        public float lies, waits, again;
        public WalkMap around;          // from the item
        public List<Vector3> stands;    // where the player could pick it up from
    }

    // How many came back since the scene began, for testing.
    public int Returned { get; private set; }

    private readonly Dictionary<ThrowableItem, Loose> all = new Dictionary<ThrowableItem, Loose>();
    private readonly List<Loose> looking = new List<Loose>();
    private ItemHolder holder;
    private SaveSystem saves;
    private WalkMap map;
    private Vector3[] path;         // the middle of the path, for a nice place to come back to
    private bool hadBackpack;
    private PlantCover leaves;      // null in the forest

    private void Awake()
    {
        holder = GetComponent<ItemHolder>();
        saves = FindAnyObjectByType<SaveSystem>();
        WalkableArea area = FindAnyObjectByType<WalkableArea>();
        leaves = PlantCover.InScene();
        TrailOutput trail = FindAnyObjectByType<TrailOutput>();
        path = trail != null ? trail.route.ToArray() : area != null ? area.places : new Vector3[0];
    }

    private void Update()
    {
        if (StartMenu.IsOpen || saves != null && !saves.IsLoaded || holder.player.ControlFactor < 1f) return;
        FindLoose();
        if (looking.Count == 0) return;
        if (!holder.player.IsGrounded || !KeepMap()) return;

        float until = Time.realtimeSinceStartup + Budget;
        Loose one = search != null && looking.Exists(l => l.item == search.item) ? looking.Find(l => l.item == search.item) : looking[Time.frameCount % looking.Count];
        if (one.isLost) BringBack(one, until);
        else Judge(one, until);
    }

    // Everything that the player had once and that lies somewhere else than when it was looked at before.
    private void FindLoose()
    {
        looking.Clear();
        foreach (ThrowableItem item in ThrowableItem.Out)
        {
            if (!item.WasTaken || item.IsHeld || item.IsFixed || item.Follows || !CoopItems.IsMine(item)) continue;
            if (!all.TryGetValue(item, out Loose one)) all.Add(item, one = new Loose { item = item });
            Vector3 at = item.transform.position;
            if (one.isFine && (at - one.fine).sqrMagnitude < 0.09f) continue;
            if (one.isFine)
            {
                one.isFine = false;
                one.lies = 0f;
            }
            bool fell = FellOff(at);
            bool still = item.IsLying || fell || Time.time - item.LetGoAt > RollsFor;
            one.lies = still ? one.lies + Time.deltaTime : 0f;
            if (still && (fell || one.lies >= LiesFor) && Time.time >= one.again) looking.Add(one);
            else if (!still) Forget(one);
        }
    }

    // Over the edge of the land, with nothing below to land on. (Not from the item itself: a stick would be in the way of its own ray.)
    private bool FellOff(Vector3 at)
    {
        return at.y < holder.player.transform.position.y - 12f && !Physics.Raycast(at + Vector3.down * 2f, Vector3.down, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private static void Forget(Loose one)
    {
        one.isLost = false;
        one.waits = 0f;
        one.around = null;
        one.stands = null;
        one.triedNearby = false;
    }

    // Where the player can walk from here. It is kept, because the world stays the same, except when the gate to the trail opens.
    private bool KeepMap()
    {
        Vector3 feet = holder.player.transform.position + Vector3.down;
        bool backpack = holder.inventory != null && holder.inventory.HasBackpack;
        if (map != null && backpack == hadBackpack && map.Find(feet, out _)) return true;
        WalkMap next = new WalkMap(holder.player.transform);
        if (!next.Begin(feet, 2)) return map != null && backpack == hadBackpack;
        // Standing on a stone or against a wall, not exactly on one of its places, is no reason to begin again.
        if (map != null && backpack == hadBackpack)
        {
            foreach (WalkMap.Place place in next.places.Values) if (map.Find(place.ground, out _)) return true;
        }
        map = next;
        hadBackpack = backpack;
        return true;
    }

    // ---- Can it be reached? ----

    private void Judge(Loose one, float until)
    {
        Vector3 at = one.item.transform.position;
        if (one.stands == null)
        {
            if (IsHidden(one.item))
            {
                one.isLost = true;
                return;
            }
            one.stands = StandsAround(one.item);
            one.around = new WalkMap(holder.player.transform);
            foreach (Vector3 place in one.stands) one.around.Begin(WalkMap.Cell(place.x), WalkMap.Cell(place.z), place.y, 0.3f, 0.3f);
        }
        do
        {
            foreach (Vector3 place in one.stands)
            {
                if (!map.Find(place, out _)) continue;
                one.isFine = true;
                one.fine = at;
                Forget(one);
                return;
            }
            float far = Vector3.Distance(at, holder.player.transform.position) * 3f + Detour;
            if (one.stands.Count == 0 || map.IsDone || one.around.IsDone && !Meets(one) || map.Reach * WalkMap.Step > far)
            {
                one.isLost = true;
                return;
            }
            map.Grow(24);
            if (one.around.places.Count < 3000) one.around.Grow(8);
        }
        while (Time.realtimeSinceStartup < until);
    }

    // Under a bush the player can't find it, even where they could walk. Counts the whole length of it.
    private bool IsHidden(ThrowableItem item)
    {
        if (leaves == null) return false;
        ItemGrip shape = item.Grip;
        int places = (shape.to - shape.from).magnitude > 0.6f ? 5 : 1;
        float covered = 0f;
        for (int i = 0; i < places; i++)
        {
            covered += leaves.Over(item.transform.TransformPoint(Vector3.Lerp(shape.from, shape.to, places == 1 ? 0.5f : i / 4f)));
        }
        return covered / places >= Hidden;
    }

    // The whole piece of ground around it is known. Is some of it also where the player can walk, or could he be coming there still?
    private bool Meets(Loose one)
    {
        foreach (WalkMap.Place place in one.around.places.Values)
        {
            if (map.Find(place.ground, out _)) return true;
        }
        return false;
    }

    // Every place on the ground from where the player could look at it and press E.
    private List<Vector3> StandsAround(ThrowableItem item)
    {
        List<Vector3> found = new List<Vector3>();
        WalkMap one = new WalkMap(holder.player.transform);
        Vector3 at = item.transform.position;
        int size = Mathf.CeilToInt((ArmLength + 1f) / WalkMap.Step);
        for (int i = -size; i <= size; i++)
        {
            for (int k = -size; k <= size; k++)
            {
                int x = WalkMap.Cell(at.x) + i, z = WalkMap.Cell(at.z) + k;
                one.Begin(x, z, at.y, 0.9f, 2.6f);
            }
        }
        foreach (WalkMap.Place place in one.places.Values)
        {
            if (Sees(place.ground + Vector3.up * EyesHigh, item)) found.Add(place.ground);
        }
        return found;
    }

    private static bool Sees(Vector3 eyes, ThrowableItem item)
    {
        ItemGrip shape = item.Grip;
        for (int i = 0; i <= 4; i++)
        {
            Vector3 aim = item.transform.TransformPoint(Vector3.Lerp(shape.from, shape.to, i / 4f)), way = aim - eyes;
            if (way.magnitude > ArmLength + 0.2f) continue;
            if (!Physics.Raycast(eyes, way, out RaycastHit hit, ArmLength)) continue;
            if (hit.collider.GetComponentInParent<ThrowableItem>() == item) return true;
            if (item.DistanceTo(hit.point) < AimBeside) return true;
        }
        return false;
    }

    // ---- Back to the path ----

    private void BringBack(Loose one, float until)
    {
        one.waits += Time.deltaTime * looking.Count;
        bool anyway = one.waits > WaitsForLook;
        if (!anyway && InView(one.item.transform.position, 0.1f)) return;

        // Looking for a place takes a few frames. When the player has walked on or turned around, it begins again.
        Vector3 feet = holder.player.transform.position + Vector3.down;
        if (search == null || search.item != one.item || search.anyway != anyway || (search.feet - feet).sqrMagnitude > 1f || Vector3.Angle(search.looked, transform.forward) > 15f)
        {
            search = new Search { item = one.item, anyway = anyway, anywhere = one.triedNearby, feet = feet, looked = transform.forward, near = new WalkMap(holder.player.transform) };
            if (!search.near.Begin(feet, 2)) search = null;
        }
        if (search == null || !FindSpot(search, until)) return;
        Search done = search;
        search = null;
        if (done.best == float.MinValue)
        {
            // Nowhere here: soon again, and then farther along the path as well.
            if (anyway)
            {
                one.again = Time.time + 1f;
                one.triedNearby = true;
            }
            return;
        }
        one.item.ComeBack(done.ground, done.normal, done.yaw, ThudVolume);
        CoopItems.CameBack(one.item);
        Returned++;
        one.isFine = true;
        one.fine = one.item.transform.position;
        Forget(one);
    }

    private class Search
    {
        public ThrowableItem item;
        public bool anyway;             // also where the player can see it appear
        public bool anywhere;           // also farther away, or between leaves
        public float yaw;
        public Vector3 feet, looked, ground, normal;
        public WalkMap near;            // only what can be walked to from here, so never behind a closed gate or a border
        public List<WalkMap.Place> places;
        public int next;
        public float best = float.MinValue;
    }

    private Search search;

    // Returns true when it has looked at every place.
    private bool FindSpot(Search s, float until)
    {
        ItemGrip shape = s.item.Grip;
        float half = Vector3.Distance(shape.from, shape.to) * 0.5f + shape.radius;
        while (s.places == null)
        {
            if (Time.realtimeSinceStartup > until) return false;
            s.near.Grow(8);
            if (s.near.IsDone || s.near.Reach >= 18) s.places = new List<WalkMap.Place>(s.near.places.Values);
        }
        for (; s.next < s.places.Count; s.next++)
        {
            if (Time.realtimeSinceStartup > until) return false;
            WalkMap.Place place = s.places[s.next];
            Vector3 way = place.ground - s.feet;
            way.y = 0f;
            float away = way.magnitude;
            if (away < (s.anywhere ? 1.2f : 2.2f) || away > (s.anywhere ? 18f : 7f) || place.normal.y < 0.75f) continue;
            float score = -Mathf.Max(3f - away, away - 5f, 0f) * 4f - (1f - place.normal.y) * 40f - Mathf.Min(FromPath(place.ground), 6f) * 1.5f + Random.value;
            if (score <= s.best) continue;
            if (InView(place.ground, 0.12f))
            {
                if (!s.anyway) continue;
                score += Vector3.Angle(transform.forward, place.ground - transform.position) * 0.1f - 20f;
            }
            if (score <= s.best || !IsOpen(s, place, half, shape.radius, out float yaw)) continue;
            s.best = score;
            s.ground = place.ground;
            s.normal = place.normal;
            s.yaw = yaw;
        }
        return true;
    }

    private float FromPath(Vector3 place)
    {
        float nearest = 10000f;
        foreach (Vector3 one in path) nearest = Mathf.Min(nearest, (one - place).sqrMagnitude);
        return Mathf.Sqrt(nearest);
    }

    private static readonly Collider[] touching = new Collider[16];

    // Room for the whole item, about as high everywhere, and nothing else lying there. Something long, like the stick,
    // only needs room along its own length, so on a narrow path it lies along the path.
    private bool IsOpen(Search s, WalkMap.Place place, float half, float radius, out float yaw)
    {
        yaw = Random.Range(0f, 360f);
        foreach (ThrowableItem other in ThrowableItem.Out)
        {
            if (!other.IsHeld && (other.transform.position - place.ground).sqrMagnitude < (half + 0.5f) * (half + 0.5f)) return false;
        }
        if (!s.anywhere && leaves != null && leaves.Over(place.ground) >= 0.3f) return false;

        if (half <= WalkMap.Step * 1.5f)
        {
            for (int i = 0; i < 8; i++) if (!GoesOn(s.near, place, i * 45f, Mathf.Max(half, WalkMap.Step))) return false;
            return IsFree(place, Vector3.zero, half);
        }
        for (int i = 0; i < 8; i++)
        {
            float turn = yaw + i * 22.5f;
            if (!GoesOn(s.near, place, turn, half) || !GoesOn(s.near, place, turn + 180f, half) || !GoesOn(s.near, place, turn, half * 0.5f) || !GoesOn(s.near, place, turn + 180f, half * 0.5f)) continue;
            Vector3 along = Quaternion.FromToRotation(Vector3.up, place.normal) * Quaternion.Euler(0f, turn, 0f) * Vector3.forward * half;
            if (!IsFree(place, along, radius + 0.1f)) continue;
            yaw = turn;
            return true;
        }
        return false;
    }

    private static bool GoesOn(WalkMap near, WalkMap.Place place, float turn, float away)
    {
        Vector3 side = Quaternion.Euler(0f, turn, 0f) * Vector3.forward * away, expected = place.ground + side;
        expected.y -= Vector3.Dot(side, place.normal) / place.normal.y;
        return near.Find(expected, out WalkMap.Place other) && Mathf.Abs(other.ground.y - expected.y) < 0.25f;
    }

    private static bool IsFree(WalkMap.Place place, Vector3 along, float radius)
    {
        Vector3 middle = place.ground + place.normal * (radius + 0.12f);
        int count = Physics.OverlapCapsuleNonAlloc(middle - along, middle + along, radius, touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (touching[i].gameObject.layer != 8) return false;
        return true;
    }

    private bool InView(Vector3 place, float margin)
    {
        Vector3 on = holder.View.WorldToViewportPoint(place + Vector3.up * 0.1f);
        if (on.z < 0f || on.x < -margin || on.x > 1f + margin || on.y < -margin || on.y > 1f + margin) return false;
        Vector3 way = place + Vector3.up * 0.2f - transform.position;
        return way.magnitude < 60f && !(Physics.Raycast(transform.position, way, out RaycastHit hit, way.magnitude - 0.5f) && !map.IsLoose(hit.collider));
    }
}
