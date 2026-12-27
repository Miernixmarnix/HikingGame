using System.Collections.Generic;
using UnityEngine;

// Finds out where the player can walk, by trying it: in steps of half a meter over the real ground, around everything
// solid and never through a border. It starts where the player stands and grows a little every frame, so it costs nothing
// that you notice. LostItems uses it to see if a thrown item can be reached.
public class WalkMap
{
    public const float Step = 0.5f;
    private const float Up = 0.7f, Down = 0.95f;            // to the next place; the player can jump almost a meter high
    private const float TrailUp = 1.05f;                    // the steps of the forest trail, which he goes up by himself
    private const float Wide = 0.42f, Tall = 1.6f;          // a little smaller than he is, so a narrow place counts too
    private const int Solid = Physics.DefaultRaycastLayers | 1 << 2; // the borders are on Ignore Raycast

    public readonly struct Key : System.IEquatable<Key>
    {
        public readonly int x, z, y;
        public Key(int x, int z, float high) { this.x = x; this.z = z; y = Mathf.FloorToInt(high / 1.5f); }
        public Key(int x, int z, int y) { this.x = x; this.z = z; this.y = y; }
        public bool Equals(Key other) => x == other.x && z == other.z && y == other.y;
        public override bool Equals(object other) => other is Key key && Equals(key);
        public override int GetHashCode() => x * 73856093 ^ z * 19349663 ^ y * 83492791;
    }

    public struct Place
    {
        public Vector3 ground, normal;
        public int steps;       // from where it began
    }

    public readonly Dictionary<Key, Place> places = new Dictionary<Key, Place>();
    private readonly Queue<Key> edge = new Queue<Key>();
    private readonly Transform player;

    public bool IsDone => edge.Count == 0;
    public int Reach { get; private set; }  // how many steps away it is growing now

    public WalkMap(Transform player) => this.player = player;

    public static int Cell(float meters) => Mathf.RoundToInt(meters / Step);

    // Also at a height just above or below, because places are kept in layers.
    public bool Find(Vector3 ground, out Place place)
    {
        int x = Cell(ground.x), z = Cell(ground.z), y = Mathf.FloorToInt(ground.y / 1.5f);
        for (int i = 0; i < 3; i++)
        {
            if (places.TryGetValue(new Key(x, z, y + (i == 2 ? -1 : i)), out place) && Mathf.Abs(place.ground.y - ground.y) < 0.8f) return true;
        }
        place = default;
        return false;
    }

    // From the ground below someone who stands there, or the nearest good place around it.
    public bool Begin(Vector3 ground, int around)
    {
        bool any = false;
        for (int ring = 0; ring <= around && !any; ring++)
        {
            for (int i = -ring; i <= ring; i++)
            {
                for (int k = -ring; k <= ring; k++)
                {
                    if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(k)) == ring) any |= Begin(Cell(ground.x) + i, Cell(ground.z) + k, ground.y, 0.95f, 1.2f);
                }
            }
        }
        return any;
    }

    public bool Begin(int x, int z, float high, float up, float down)
    {
        if (!Stands(x, z, high, up, down, false, out Place place)) return false;
        Key key = new Key(x, z, place.ground.y);
        if (places.ContainsKey(key)) return true;
        places.Add(key, place);
        edge.Enqueue(key);
        return true;
    }

    public void Grow(int count)
    {
        for (; count > 0 && edge.Count > 0; count--)
        {
            Place from = places[edge.Dequeue()];
            Reach = from.steps;
            int x = Cell(from.ground.x), z = Cell(from.ground.z);
            for (int i = 0; i < 8; i++)
            {
                int nx = x + (i < 3 ? 1 : i < 6 ? -1 : 0), nz = z + (i < 6 ? i % 3 - 1 : i == 6 ? 1 : -1);
                if (Known(nx, nz, from.ground.y) || !Stands(nx, nz, from.ground.y, Up, Down, true, out Place next)) continue;
                Key key = new Key(nx, nz, next.ground.y);
                if (places.ContainsKey(key)) continue;
                next.steps = from.steps + 1;
                places.Add(key, next);
                edge.Enqueue(key);
            }
        }
    }

    private bool Known(int x, int z, float high)
    {
        int y = Mathf.FloorToInt(high / 1.5f);
        for (int i = -1; i <= 1; i++) if (places.TryGetValue(new Key(x, z, y + i), out Place place) && Mathf.Abs(place.ground.y - high) < Up) return true;
        return false;
    }

    private static readonly RaycastHit[] hits = new RaycastHit[16];
    private static readonly Collider[] touching = new Collider[24];

    // Is there ground at that place, near that height, with room for the player on it?
    private bool Stands(int x, int z, float high, float up, float down, bool trailSteps, out Place place)
    {
        place = default;
        if (!Ground(new Vector3(x * Step, high, z * Step), trailSteps ? TrailUp : up, down, out RaycastHit hit)) return false;
        if (trailSteps && hit.point.y > high + up && !IsTrail(hit.collider)) return false;
        if (hit.normal.y < 0.55f) return false;
        Vector3 bottom = hit.point + Vector3.up * (Wide / hit.normal.y + 0.12f), top = hit.point + Vector3.up * Mathf.Max(Tall - Wide, Wide / hit.normal.y + 0.2f);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, Wide, touching, Solid, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = touching[i];
            if (other == hit.collider || other.gameObject.layer == GroundLayer || IsTrail(other) && other.gameObject.layer != 2 || IsLoose(other)) continue;
            return false;
        }
        place.ground = hit.point;
        place.normal = hit.normal;
        return true;
    }

    private static readonly int GroundLayer = 8;

    // The first ground below that place that isn't the player or something loose.
    public bool Ground(Vector3 at, float up, float down, out RaycastHit first)
    {
        first = default;
        bool any = false;
        int count = Physics.RaycastNonAlloc(at + Vector3.up * up, Vector3.down, hits, up + down, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (any && hits[i].distance >= first.distance || IsLoose(hits[i].collider)) continue;
            first = hits[i];
            any = true;
        }
        return any;
    }

    private static bool IsTrail(Collider other) => other.GetComponentInParent<TrailOutput>() != null;

    public bool IsLoose(Collider other) => other.transform.IsChildOf(player) || other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent(out ThrowableItem _);
}
