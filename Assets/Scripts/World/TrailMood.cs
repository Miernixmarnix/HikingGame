using UnityEngine;

// Knows where on the spooky trail the player is, and how shady it is there; ArubaDay makes the light darker and hazier
// with it. It also hides the parts of the trail that can't be seen from where the player is.
// Trailhead > Aruba > Build Spooky Trail makes it.
[ExecuteAlways]
public class TrailMood : MonoBehaviour
{
    public ArubaTrailMood mood;
    public Transform player;

    [Tooltip("Seconds in which the light gets used to a darker or brighter place.")]
    public float adaptSeconds = 2.5f;

    // Written by the build tool: places along the trail, and how shady it is at each.
    [HideInInspector] public Vector3[] places;
    [HideInInspector] public float[] shades;
    // How high on the climb: 0 below, 1 at the top.
    [HideInInspector] public float[] airy;

    // For every section of the trail its models, and which other sections can be seen from there.
    [HideInInspector] public Transform[] sections;
    [HideInInspector] public string[] visible;
    [HideInInspector] public float sectionLength, placeDistance;

    // 0 in the open, 1 under the darkest trees. TrailSounds uses it too.
    public float Shade { get; private set; }
    // How much the wind reaches the player on the climb, from 0 to 1.
    public float Airy { get; private set; }
    // Meters from the start of the trail.
    public float Along { get; private set; }

    private Renderer[][] models;
    private int section = -1;
    private bool started;

    private void OnEnable()
    {
        started = false;
        section = -1;
        models = null;
    }

    private void Update()
    {
        if (places == null || places.Length == 0) return;
        if (!Application.isPlaying)
        {
            ShowAt(player.position);
            return;
        }
        float shade = ShadeAt(player.position);
        Shade = started ? Mathf.MoveTowards(Shade, shade, Time.deltaTime / adaptSeconds) : shade;
        Airy = airy != null && airy.Length > 0 ? Mathf.MoveTowards(Airy, airy[Mathf.Clamp(Mathf.RoundToInt(Along / placeDistance), 0, airy.Length - 1)], Time.deltaTime / adaptSeconds) : 0f;
        started = true;
        ShowSections();
    }

    // For the Editor: as it is when the player stands there.
    public void ShowAt(Vector3 place) => Shade = ShadeAt(place);

    private float ShadeAt(Vector3 place)
    {
        int nearest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < places.Length; i++)
        {
            float away = (places[i] - place).sqrMagnitude;
            if (away >= best) continue;
            best = away;
            nearest = i;
        }
        Along = nearest * placeDistance;
        return shades[nearest];
    }

    // Only the sections that can be seen from here are drawn.
    private void ShowSections()
    {
        if (sections == null || sections.Length == 0) return;
        if (models == null) models = System.Array.ConvertAll(sections, s => s.GetComponentsInChildren<Renderer>(true));
        int now = Mathf.Clamp((int)(Along / sectionLength), 0, sections.Length - 1);
        if (now == section) return;
        section = now;
        for (int i = 0; i < models.Length; i++)
        {
            bool show = visible[now][i] == '1';
            foreach (Renderer model in models[i]) model.enabled = show;
        }
    }
}
