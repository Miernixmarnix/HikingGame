using System.Collections.Generic;
using UnityEngine;

// What the animals of Aruba need to know: where the player is, whether something flies at them, how high the plants
// around them are, and where doves can land. One per scene; the tools under Trailhead > Aruba make it.
public class AnimalPlaces : MonoBehaviour
{
    public PlantField field;
    public DayClock day;
    public PlayerMovement player;
    [Tooltip("Open spots where doves can land.")]
    [HideInInspector] public Vector3[] landings;

    private const float Steepest = 1.5f;      // meters up per meter forward
    private const float AboveLeaves = 0.55f;
    private static readonly Collider[] near = new Collider[16];

    private Camera eyes;

    public float Daylight => day.Daylight;
    public Vector3 Player => player.transform.position;
    public Vector3 Eyes => eyes.transform.position;

    private void Awake() => eyes = player.GetComponentInChildren<Camera>();

    public float PlayerDistance(Vector3 place) => Vector3.Distance(Player - Vector3.up, place);

    // How near the player seems: running is noticed from further away.
    public float Closeness(Vector3 place) => PlayerDistance(place) / (player.IsSprinting ? 1.5f : 1f);

    // Something that was thrown comes close.
    public bool IsThreatened(Vector3 place, float within = 2.2f)
    {
        int count = Physics.OverlapSphereNonAlloc(place, within, near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Rigidbody body = near[i].attachedRigidbody;
            if (body != null && !body.isKinematic && body.gameObject != player.gameObject && body.linearVelocity.sqrMagnitude > 1f) return true;
        }
        return false;
    }

    // So animals only appear and vanish where nobody looks.
    public bool InSight(Vector3 place)
    {
        Vector3 seen = eyes.WorldToViewportPoint(place);
        return seen.z > 0f && seen.x > -0.1f && seen.x < 1.1f && seen.y > -0.15f && seen.y < 1.15f;
    }

    public static bool FindGround(Vector3 place, out RaycastHit hit) => Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out hit, 8f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore);

    private float TopAt(Vector3 place)
    {
        int x = Mathf.FloorToInt(place.x - field.land.xMin), y = Mathf.FloorToInt(place.z - field.land.yMin);
        return field.columns == 0 || x < 0 || y < 0 || x >= field.columns || (y * field.columns + x) >= field.tops.Length ? -100f : field.tops[y * field.columns + x];
    }

    // A way through the air in a low bow over everything that grows. False when the leaves are in the way right at the
    // start or the end.
    public bool PlanFlight(Vector3 from, Vector3 to, float bow, bool lands, List<Vector3> way)
    {
        way.Clear();
        Vector3 flat = to - from;
        flat.y = 0f;
        float length = flat.magnitude;
        int parts = Mathf.Clamp(Mathf.CeilToInt(length / 0.8f), 6, 90);
        float step = length / parts;
        float[] heights = new float[parts + 1];
        for (int i = 0; i <= parts; i++)
        {
            float t = i / (float)parts;
            Vector3 at = Vector3.Lerp(from, to, t);
            heights[i] = at.y + bow * 4f * t * (1f - t);
            float ends = Mathf.Min(i, lands ? parts - i : parts) * step;
            if (ends > 0.9f) heights[i] = Mathf.Max(heights[i], TopAt(at) + AboveLeaves);
        }
        for (int i = parts - 1; i >= 0; i--) heights[i] = Mathf.Max(heights[i], heights[i + 1] - Steepest * step);
        for (int i = 1; i <= parts; i++) heights[i] = Mathf.Max(heights[i], heights[i - 1] - Steepest * step);
        if (heights[0] > from.y + 0.35f || lands && heights[parts] > to.y + 0.35f) return false;
        heights[0] = from.y;
        if (lands) heights[parts] = to.y;
        for (int round = 0; round < 3; round++) for (int i = 1; i < parts; i++) heights[i] = Mathf.Max(heights[i], (heights[i - 1] + heights[i + 1]) * 0.5f);
        for (int i = 0; i <= parts; i++)
        {
            Vector3 at = Vector3.Lerp(from, to, i / (float)parts);
            at.y = heights[i];
            way.Add(at);
        }
        return true;
    }
}
