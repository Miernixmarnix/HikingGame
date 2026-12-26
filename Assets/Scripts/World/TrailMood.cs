using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Gives the spooky trail its light: ArubaTrailMood.asset says how it looks, and this makes it darker and hazier where
// the trail goes under the trees. It also hides the parts of the trail that can't be seen from where the player is.
// Trailhead > Aruba > Build Spooky Trail makes it.
[ExecuteAlways]
public class TrailMood : MonoBehaviour
{
    private static readonly int Top = Shader.PropertyToID("_SkyTop"), Horizon = Shader.PropertyToID("_SkyHorizon"), Far = Shader.PropertyToID("_FogColor"), Hills = Shader.PropertyToID("_MountainColor"),
        SunColor = Shader.PropertyToID("_SunColor"), Stars = Shader.PropertyToID("_Stars"), Density = Shader.PropertyToID("_Density"), InHaze = Shader.PropertyToID("_Moonlight");

    public ArubaTrailMood mood;
    public Transform player;
    public Light sun;
    public Volume volume;
    public Material sky, haze;

    [Tooltip("Seconds in which the light gets used to a darker or brighter place.")]
    public float adaptSeconds = 2.5f;

    // Written by the build tool: places along the trail, and how shady it is at each.
    [HideInInspector] public Vector3[] places;
    [HideInInspector] public float[] shades;

    // For every section of the trail its models, and which other sections can be seen from there.
    [HideInInspector] public Transform[] sections;
    [HideInInspector] public string[] visible;
    [HideInInspector] public float sectionLength, placeDistance;

    // 0 in the open, 1 under the darkest trees. TrailSounds uses it too.
    public float Shade { get; private set; }
    // Meters from the start of the trail.
    public float Along { get; private set; }

    private Renderer[][] models;
    private int section = -1;
    private bool started;
    private Material ownSky, ownHaze;

    private void OnEnable()
    {
        started = false;
        section = -1;
        models = null;
        if (Application.isPlaying)
        {
            // Copies, so playing never changes the files.
            RenderSettings.skybox = ownSky = new Material(sky);
            ownHaze = new Material(haze);
            GetComponent<MeshRenderer>().sharedMaterial = ownHaze;
        }
        else if (mood != null && places != null && places.Length > 0) ShowAt(player.position);
    }

    private void OnDestroy()
    {
        if (!Application.isPlaying) return;
        Destroy(ownSky);
        Destroy(ownHaze);
    }

    private void Update()
    {
        if (Application.isPlaying) Follow();
#if UNITY_EDITOR
        else if (mood != null && places != null && places.Length > 0) ShowAt(player.position);
#endif
    }

    private void Follow()
    {
        float shade = ShadeAt(player.position);
        Shade = started ? Mathf.MoveTowards(Shade, shade, Time.deltaTime / adaptSeconds) : shade;
        started = true;
        Apply(ownSky, ownHaze, volume.profile);
        ShowSections();
    }

    // For the Editor: as it looks when the player stands there.
    public void ShowAt(Vector3 place)
    {
        Shade = ShadeAt(place);
        Apply(sky, haze, volume.sharedProfile);
    }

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

    private void Apply(Material sky, Material haze, VolumeProfile profile)
    {
        ArubaTrailMood.Look look = ArubaTrailMood.Look.Between(mood.day, mood.night, mood.darkness);
        Color shadeTint = Color.Lerp(Color.white, mood.shadeTint, Shade), left = shadeTint * Mathf.Lerp(1f, mood.skyLightLeft, Shade);

        sun.color = look.sun;
        sun.intensity = look.sunStrength;
        sun.transform.rotation = Quaternion.Euler(look.sunHeight, look.sunFrom + 180f, 0f);
        RenderSettings.ambientSkyColor = look.above * left;
        RenderSettings.ambientEquatorColor = look.around * left;
        RenderSettings.ambientGroundColor = look.below * left;
        Color far = look.haze * shadeTint * Mathf.Lerp(1f, 0.72f, Shade);
        far.a = 1f;
        RenderSettings.fogColor = far;
        RenderSettings.fogDensity = look.hazeAmount * Mathf.Lerp(1f, mood.moreHaze, Shade);

        sky.SetColor(Top, look.skyTop);
        sky.SetColor(Horizon, Color.Lerp(look.skyLow, far, 0.35f * Shade));
        sky.SetColor(Far, far);
        sky.SetColor(Hills, look.hills);
        sky.SetColor(SunColor, look.sun * Mathf.Lerp(1f, 0.5f, mood.darkness));
        sky.SetFloat(Stars, look.stars);
        haze.SetFloat(Density, look.lowHaze * Mathf.Lerp(1f, mood.moreHaze, Shade));
        haze.SetFloat(InHaze, look.sunInHaze);

        if (profile.TryGet(out ColorAdjustments colors))
        {
            colors.postExposure.Override(look.brightness);
            colors.contrast.Override(look.contrast);
            colors.saturation.Override(look.saturation);
            colors.colorFilter.Override(look.tint);
        }
        if (profile.TryGet(out Vignette corners)) corners.intensity.Override(look.darkCorners + 0.08f * Shade);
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
