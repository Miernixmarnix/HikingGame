using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The day and the night of Aruba, with the same clock as the forest (see DayClock). A new hike begins at six in the
// morning. How every hour looks is in Assets/Settings/ArubaDayLooks.asset. On the spooky trail TrailMood adds the
// shade of the trees. The tools under Trailhead > Aruba make it.
[ExecuteAlways]
[DefaultExecutionOrder(50)]
public class ArubaDay : DayClock
{
    private static readonly int Top = Shader.PropertyToID("_SkyTop"), Middle = Shader.PropertyToID("_SkyMiddle"), Low = Shader.PropertyToID("_SkyLow"), Away = Shader.PropertyToID("_SkyAway"),
        Glow = Shader.PropertyToID("_Glow"), Far = Shader.PropertyToID("_FogColor"), Hills = Shader.PropertyToID("_HillColor"), Stars = Shader.PropertyToID("_Stars"), Wisps = Shader.PropertyToID("_Wisps"),
        WispLight = Shader.PropertyToID("_WispLight"), SunPlace = Shader.PropertyToID("_SunDirection"), MoonPlace = Shader.PropertyToID("_MoonDirection"), MoonColor = Shader.PropertyToID("_MoonColor"),
        Density = Shader.PropertyToID("_Density"), InHaze = Shader.PropertyToID("_Moonlight"),
        CloudLight = Shader.PropertyToID("_ArubaCloudLight"), CloudShade = Shader.PropertyToID("_ArubaCloudShade"), CloudHaze = Shader.PropertyToID("_ArubaCloudHaze"), CloudSun = Shader.PropertyToID("_ArubaCloudSun");

    [Tooltip("Only to look, in the Editor. 6 = the start of a hike, 12 = noon, 18 = sunset, 0 = midnight.")]
    [Range(0f, 23.99f)] public float previewHour = 6f;

    [Header("Set by the tools")]
    public ArubaDayLooks looks;
    public Light sun;
    public Volume volume;
    public Material sky, haze;
    public MeshRenderer hazeShown;
    [Tooltip("Only on the spooky trail.")] public TrailMood trail;

    public Vector3 ToSun { get; private set; }
    public Vector3 ToMoon { get; private set; }

    private const float LeastHaze = 0.0008f; // thinner than this nobody sees it, so it isn't drawn
    private Material ownSky, ownHaze;

    private void Awake()
    {
        if (looks != null) Hour = looks.startHour;
    }

    private void OnEnable()
    {
        if (!Application.isPlaying || looks == null) return;
        // Copies, so playing never changes the files.
        RenderSettings.skybox = ownSky = new Material(sky);
        hazeShown.sharedMaterial = ownHaze = new Material(haze);
        Show(Hour, ownSky, ownHaze, volume.profile);
    }

    private void OnDestroy()
    {
        if (!Application.isPlaying) return;
        Destroy(ownSky);
        Destroy(ownHaze);
    }

    private void Update()
    {
        if (Application.isPlaying) Tick();
    }

    private void LateUpdate()
    {
        if (Application.isPlaying && looks != null) Show(Hour, ownSky, ownHaze, volume.profile);
#if UNITY_EDITOR
        else if (looks != null && sun != null) Preview(previewHour);
#endif
    }

    // For the Editor.
    public void Preview(float hour)
    {
        Show(hour, sky, haze, volume.sharedProfile);
        hazeShown.enabled = true;
    }

    private void Show(float hour, Material sky, Material haze, VolumeProfile profile)
    {
        ArubaDayLooks.Look look = looks.At(hour);
        PlaceSunAndMoon(hour);
        float height = Mathf.Asin(ToSun.y) * Mathf.Rad2Deg, moon = Mathf.Asin(ToMoon.y) * Mathf.Rad2Deg;
        Daylight = Mathf.InverseLerp(-5f, 4f, height);

        // The one light is the sun by day and the moon by night. It changes places while it gives no light.
        bool isSun = height > -3f;
        float strength = look.sunStrength * (isSun ? Smooth(-2f, 3.5f, height) : Smooth(-4f, -11f, height) * Smooth(3f, 14f, moon));
        sun.transform.rotation = Quaternion.LookRotation(isSun ? -ToSun : -ToMoon);
        sun.color = look.sun;
        sun.intensity = Mathf.Max(0.002f, strength);

        float shade = trail != null ? trail.Shade : 0f, darkness = trail != null ? trail.mood.darkness * shade : 0f;
        Color left = Color.white, far = look.haze;
        float thicker = 1f;
        if (trail != null)
        {
            Color tint = Color.Lerp(Color.white, trail.mood.shadeTint, shade);
            left = tint * (Mathf.Lerp(1f, trail.mood.skyLightLeft, shade) * (1f - 0.6f * darkness));
            far = look.haze * tint * (Mathf.Lerp(1f, 0.72f, shade) * (1f - 0.7f * darkness));
            thicker = Mathf.Lerp(1f, trail.mood.moreHaze, shade);
        }
        far.a = 1f;
        RenderSettings.ambientSkyColor = look.above * left;
        RenderSettings.ambientEquatorColor = look.around * left;
        RenderSettings.ambientGroundColor = look.below * left;
        RenderSettings.fogColor = far;
        RenderSettings.fogDensity = look.hazeAmount * thicker;
        RenderSettings.reflectionIntensity = Mathf.Lerp(0.12f, 0.8f, Daylight);

        sky.SetColor(Top, look.skyTop);
        sky.SetColor(Middle, look.skyMiddle);
        sky.SetColor(Low, Color.Lerp(look.skyLow, far, 0.3f * shade));
        sky.SetColor(Away, Color.Lerp(look.skyAway, far, 0.3f * shade));
        sky.SetColor(Glow, look.glow);
        sky.SetColor(Far, far);
        sky.SetColor(Hills, look.hills);
        sky.SetColor(WispLight, look.cloudLight);
        sky.SetFloat(Wisps, look.wisps);
        sky.SetFloat(Stars, look.stars);
        sky.SetVector(SunPlace, ToSun);
        sky.SetVector(MoonPlace, ToMoon);
        sky.SetColor(MoonColor, new Color(0.86f, 0.91f, 1f) * Smooth(0f, -8f, height));

        Shader.SetGlobalColor(CloudLight, look.cloudLight.linear);
        Shader.SetGlobalColor(CloudShade, look.cloudShade.linear);
        Shader.SetGlobalColor(CloudHaze, look.skyAway.linear);
        Shader.SetGlobalVector(CloudSun, new Vector4(ToSun.x, ToSun.y, ToSun.z, Smooth(-8f, 2f, height) * Smooth(40f, 12f, height)));

        float mist = look.lowHaze * thicker;
        haze.SetFloat(Density, mist);
        haze.SetFloat(InHaze, look.sunInHaze);
        hazeShown.enabled = mist > LeastHaze;

        if (profile.TryGet(out ColorAdjustments colors))
        {
            colors.postExposure.Override(look.brightness);
            colors.contrast.Override(look.contrast);
            colors.saturation.Override(look.saturation);
            colors.colorFilter.Override(look.tint);
        }
        if (profile.TryGet(out Vignette corners)) corners.intensity.Override(look.darkCorners + 0.08f * shade);
    }

    private void PlaceSunAndMoon(float hour)
    {
        float day = looks.goesDown - looks.comesUp, sinceSunrise = Mathf.Repeat(hour - looks.comesUp, 24f);
        ToSun = OnPath(sinceSunrise < day ? sinceSunrise / day : 1f + (sinceSunrise - day) / (24f - day), looks.noonHeight);
        // The moon is up from a little before the end of the day until a little after the next one begins.
        float sinceMoonrise = Mathf.Repeat(hour - looks.goesDown + 0.3f, 24f), night = 24.6f - day;
        ToMoon = OnPath(sinceMoonrise < night ? sinceMoonrise / night : 1f + (sinceMoonrise - night) / (24f - night), looks.moonHeight);
    }

    // 0 = rising, 0.5 = highest, 1 = setting, up to 2. The path leans to the south, as it does on Aruba in winter.
    private Vector3 OnPath(float part, float highest)
    {
        float from = looks.sunriseFrom * Mathf.Deg2Rad, high = highest * Mathf.Deg2Rad, angle = part * Mathf.PI;
        Vector3 rise = new Vector3(Mathf.Sin(from), 0f, Mathf.Cos(from)), south = new Vector3(Mathf.Cos(from), 0f, -Mathf.Sin(from));
        return Mathf.Cos(angle) * rise + Mathf.Sin(angle) * (Mathf.Cos(high) * south + Mathf.Sin(high) * Vector3.up);
    }

    private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
}
