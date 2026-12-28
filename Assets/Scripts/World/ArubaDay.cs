using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The day and the night of Aruba, with the same clock as the forest (see DayClock). A new hike begins at five in the
// morning, and that first sunrise goes slowly. How every hour looks is in Assets/Settings/ArubaDayLooks.asset. On the spooky trail TrailMood adds the
// shade of the trees. The tools under Trailhead > Aruba make it.
[ExecuteAlways]
[DefaultExecutionOrder(50)]
public class ArubaDay : DayClock
{
    private static readonly int Top = Shader.PropertyToID("_SkyTop"), Middle = Shader.PropertyToID("_SkyMiddle"), Low = Shader.PropertyToID("_SkyLow"), Away = Shader.PropertyToID("_SkyAway"),
        Glow = Shader.PropertyToID("_Glow"), Far = Shader.PropertyToID("_FogColor"), Hills = Shader.PropertyToID("_HillColor"), Stars = Shader.PropertyToID("_Stars"), Wisps = Shader.PropertyToID("_Wisps"),
        WispLight = Shader.PropertyToID("_WispLight"), SunPlace = Shader.PropertyToID("_SunDirection"), MoonPlace = Shader.PropertyToID("_MoonDirection"), MoonColor = Shader.PropertyToID("_MoonColor"),
        Density = Shader.PropertyToID("_Density"), InHaze = Shader.PropertyToID("_Moonlight"),
        CloudLight = Shader.PropertyToID("_ArubaCloudLight"), CloudShade = Shader.PropertyToID("_ArubaCloudShade"), CloudHaze = Shader.PropertyToID("_ArubaCloudHaze"), CloudSun = Shader.PropertyToID("_ArubaCloudSun"),
        LowHeight = Shader.PropertyToID("_LowHeight"), BeamStrength = Shader.PropertyToID("_Strength"), BeamToward = Shader.PropertyToID("_Toward"), BeamColor = Shader.PropertyToID("_Color");

    [Tooltip("Only to look, in the Editor. 5 = the start of a hike, 12 = noon, 18 = sunset, 0 = midnight.")]
    [Range(0f, 23.99f)] public float previewHour = 5f;

    [Header("Set by the tools")]
    public ArubaDayLooks looks;
    public Light sun;
    public Volume volume;
    public Material sky, haze;
    public MeshRenderer hazeShown;
    [Tooltip("The rays of the sun between the trees.")] public MeshRenderer beams;
    [Tooltip("The little lamp in the jeep, only on the parking lot.")] public Light lamp;
    [Tooltip("Only on the spooky trail.")] public TrailMood trail;

    // For WinScene: the light of another hour, while the clock itself goes on. Below 0 = none.
    public float ShownHour { get; set; } = -1f;

    public Vector3 ToSun { get; private set; }
    public Vector3 ToMoon { get; private set; }

    private const float NightEyes = 1.55f;
    private const float LeastHaze = 0.0008f; // thinner than this nobody sees it, so it isn't drawn
    private Material ownSky, ownHaze;
    private MaterialPropertyBlock beamLook;

    private void Awake()
    {
        if (looks == null) return;
        Hour = looks.startHour;
        FirstDawn = true;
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
        if (FirstDawn && Mathf.Repeat(Hour - looks.startHour, 24f) > looks.slowUntil + 1f - looks.startHour) FirstDawn = false;
    }

    // The first dawn is slow. In the hour after it the clock gets up to its usual speed.
    protected override float SecondsPerHour()
    {
        float usual = base.SecondsPerHour();
        if (!FirstDawn) return usual;
        float slow = looks.firstDawnMinutes * 60f / Mathf.Max(looks.slowUntil - looks.startHour, 0.1f);
        return Mathf.Lerp(slow, usual, Mathf.SmoothStep(0f, 1f, Hour - looks.slowUntil));
    }

    private void LateUpdate()
    {
        if (Application.isPlaying && looks != null) Show(ShownHour >= 0f ? ShownHour : Hour, ownSky, ownHaze, volume.profile);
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
            // Eyes get used to the dark: at night and before dawn the path stays just visible there.
            left = tint * (Mathf.Lerp(1f, trail.mood.skyLightLeft, shade) * Mathf.Lerp(NightEyes, 1f, Mathf.Max(Daylight, 1f - shade)) * (1f - 0.6f * darkness));
            far = look.haze * tint * (Mathf.Lerp(1f, 0.72f, shade) * (1f - 0.7f * darkness));
            thicker = Mathf.Lerp(1f, trail.mood.moreHaze, shade);
        }
        far.a = 1f;
        // Like in the forest the light in the shadows comes from the sky around: more of it from where the sun is.
        RenderSettings.ambientMode = AmbientMode.Custom;
        RenderSettings.ambientProbe = SkyLight(look, left.linear);
        RenderSettings.fogColor = far;
        RenderSettings.fogDensity = look.hazeAmount * thicker;
        RenderSettings.reflectionIntensity = Mathf.Lerp(0.12f, 0.8f, Daylight);

        sky.SetColor(Top, look.skyTop);
        sky.SetColor(Middle, look.skyMiddle);
        sky.SetColor(Low, Color.Lerp(look.skyLow, far, 0.3f * shade));
        sky.SetColor(Away, Color.Lerp(look.skyAway, far, 0.3f * shade));
        sky.SetColor(Glow, look.glow);
        sky.SetFloat(LowHeight, look.horizonHeight);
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

        if (beams != null)
        {
            // Never flatter than this, or they would lie on the ground.
            Vector3 toward = Vector3.RotateTowards(new Vector3(ToSun.x, 0f, ToSun.z).normalized, Vector3.up, Mathf.Clamp(height, 16f, 70f) * Mathf.Deg2Rad, 0f);
            float rays = look.beams * Smooth(0f, 6f, height);
            beams.enabled = rays > 0.001f;
            beamLook ??= new MaterialPropertyBlock();
            beamLook.SetFloat(BeamStrength, rays);
            beamLook.SetVector(BeamToward, new Vector4(toward.x, toward.y, toward.z, 1f));
            beamLook.SetColor(BeamColor, look.sun);
            beams.SetPropertyBlock(beamLook);
        }
        if (lamp != null)
        {
            lamp.intensity = looks.jeepLamp * Smooth(5f, -5f, height);
            lamp.enabled = lamp.intensity > 0.001f;
        }

        if (profile.TryGet(out ColorAdjustments colors))
        {
            colors.postExposure.Override(look.brightness);
            colors.contrast.Override(look.contrast);
            colors.saturation.Override(look.saturation);
            colors.colorFilter.Override(look.tint);
        }
        if (profile.TryGet(out Vignette corners))
        {
            corners.intensity.Override(look.darkCorners + 0.08f * shade);
            corners.color.Override(look.cornerColor);
        }
        if (profile.TryGet(out Bloom bloom))
        {
            bloom.intensity.Override(look.bloom);
            bloom.tint.Override(look.bloomTint);
        }
        if (profile.TryGet(out SplitToning split))
        {
            split.shadows.Override(look.shadowTone);
            split.highlights.Override(look.lightTone);
        }
    }

    private const int Rings = 8, PerRing = 8;

    // The light that comes from all sides, in every direction as strong as the sky there.
    private SphericalHarmonicsL2 SkyLight(ArubaDayLooks.Look look, Color left)
    {
        Color above = look.above.linear * left, around = look.around.linear * left, below = look.below.linear * left, sunSide = look.sunSide.linear * left;
        Vector2 sun = new Vector2(ToSun.x, ToSun.z).normalized;
        SphericalHarmonicsL2 light = default;
        for (int r = 0; r < Rings; r++)
        {
            float up = (r + 0.5f) / Rings * 2f - 1f, flat = Mathf.Sqrt(1f - up * up);
            Color ring = Color.Lerp(around, up > 0f ? above : below, Mathf.Abs(up));
            for (int i = 0; i < PerRing; i++)
            {
                float turn = (i + r % 2 * 0.5f) * Mathf.PI * 2f / PerRing;
                Vector2 way = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
                float near = Mathf.Max(0f, Vector2.Dot(way, sun));
                Color color = up > -0.2f ? ring + sunSide * (near * near * (1f - Mathf.Abs(up))) : ring;
                light.AddDirectionalLight(new Vector3(way.x * flat, up, way.y * flat), color, 4f / (Rings * PerRing));
            }
        }
        return light;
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
