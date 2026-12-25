using System;
using UnityEngine;
using UnityEngine.Rendering;

// Lets the day scene go from day to night and back, all the time, like in Muck. A new game begins in
// the look the scene itself has: the Directional Light, DistantScenery and the Global Volume are the
// morning look, and change nothing here to change that. The other looks are below.
//
// While playing this is the only script that moves the light, and it tells DistantScenery which fog
// and sky to show. The one Directional Light is the sun by day and the moon by night; it changes
// places while it gives no light, so nobody sees that.
// Trailhead > Setup Day Night Cycle adds it. The story night (NightHikingScene) doesn't have one.
[DefaultExecutionOrder(50)] // after DistantScenery and after everything that moves the camera's height
public class DayNightCycle : MonoBehaviour
{
    public const float Sunrise = 6f, Sunset = 18f;

    [Header("Time")]
    [Tooltip("Real seconds from sunrise to sunset.")]
    [Min(5f)] public float dayLength = 276f;

    [Tooltip("Real seconds from sunset to sunrise.")]
    [Min(5f)] public float nightLength = 84f;

    [Header("Path of the sun and the moon")]
    [Tooltip("Degrees above the horizon at noon. The path always runs through where the Directional Light stands in the scene.")]
    [Range(25f, 85f)] public float noonHeight = 62f;

    [Tooltip("Degrees above the horizon at midnight.")]
    [Range(25f, 85f)] public float moonHeight = 48f;

    [Header("Looks. The morning look is the scene itself.")]
    public Look midday = new Look
    {
        light = new Color(1f, 0.955f, 0.87f), intensity = 4.3f, ambient = 0.95f,
        fog = new Color(0.67f, 0.7f, 0.72f), fogAmount = 0.0022f, valleyFogAmount = 0.0065f,
        skyTop = new Color(0.33f, 0.51f, 0.71f), skyHorizon = new Color(0.78f, 0.84f, 0.86f), glowHeight = 0.26f,
        sun = new Color(1f, 0.95f, 0.85f), mountains = new Color(0.36f, 0.43f, 0.55f),
    };
    public Look horizon = new Look
    {
        light = new Color(1f, 0.56f, 0.32f), intensity = 3.6f, ambient = 1.25f,
        fog = new Color(0.6f, 0.42f, 0.44f), fogAmount = 0.0026f, valleyFogAmount = 0.009f,
        skyTop = new Color(0.25f, 0.3f, 0.5f), skyHorizon = new Color(1f, 0.5f, 0.28f), glowHeight = 0.24f,
        sun = new Color(1f, 0.6f, 0.35f), mountains = new Color(0.31f, 0.25f, 0.39f),
    };
    public Look dusk = new Look
    {
        light = new Color(0.9f, 0.55f, 0.5f), intensity = 1f, ambient = 2.1f,
        fog = new Color(0.27f, 0.3f, 0.42f), fogAmount = 0.0026f, valleyFogAmount = 0.007f,
        skyTop = new Color(0.1f, 0.14f, 0.32f), skyHorizon = new Color(0.48f, 0.37f, 0.45f), glowHeight = 0.2f,
        sun = new Color(0.5f, 0.25f, 0.2f), mountains = new Color(0.17f, 0.18f, 0.32f), stars = 0.25f,
    };
    [Tooltip("Here 'light' is the moonlight.")]
    public Look night = new Look
    {
        light = new Color(0.64f, 0.75f, 0.95f), intensity = 1f, ambient = 4.6f,
        fog = new Color(0.125f, 0.165f, 0.26f), fogAmount = 0.0024f, valleyFogAmount = 0.005f,
        skyTop = new Color(0.04f, 0.065f, 0.15f), skyHorizon = new Color(0.125f, 0.185f, 0.31f), glowHeight = 0.3f,
        sun = Color.black, mountains = new Color(0.085f, 0.115f, 0.2f), stars = 1f,
    };
    public Color moonColor = new Color(0.86f, 0.91f, 1f);

    [Header("During rain")]
    [Tooltip("How much of the sunlight and moonlight a shower takes away.")]
    [Range(0f, 1f)] public float rainDimming = 0.3f;
    [Tooltip("How much thicker the fog gets. 1 = no change.")]
    [Range(1f, 4f)] public float rainFog = 1.7f;

    [Header("Set by Trailhead > Setup Day Night Cycle")]
    public Light sun;
    public DistantScenery scenery;
    [Tooltip("Color grading that is mixed in around noon and at night, on top of the Global Volume.")]
    public Volume middayGrading;
    public Volume nightGrading;
    public MeshRenderer lightShafts;
    public Insects insects;

    [Serializable]
    public struct Look
    {
        public Color light;
        [Range(0f, 8f)] public float intensity;
        [Tooltip("How much light the shadows get from the sky. 1 = as much as such a sky really gives.")]
        [Range(0f, 4f)] public float ambient;
        public Color fog;
        [Range(0f, 0.06f)] public float fogAmount, valleyFogAmount;
        public Color skyTop, skyHorizon;
        [Range(0.02f, 1f)] public float glowHeight;
        public Color sun, mountains;
        [Range(0f, 1f)] public float stars;

        public static Look Mix(in Look a, in Look b, float t) => new Look
        {
            light = Color.Lerp(a.light, b.light, t), intensity = Mathf.Lerp(a.intensity, b.intensity, t), ambient = Mathf.Lerp(a.ambient, b.ambient, t),
            fog = Color.Lerp(a.fog, b.fog, t), fogAmount = Mathf.Lerp(a.fogAmount, b.fogAmount, t), valleyFogAmount = Mathf.Lerp(a.valleyFogAmount, b.valleyFogAmount, t),
            skyTop = Color.Lerp(a.skyTop, b.skyTop, t), skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t), glowHeight = Mathf.Lerp(a.glowHeight, b.glowHeight, t),
            sun = Color.Lerp(a.sun, b.sun, t), mountains = Color.Lerp(a.mountains, b.mountains, t), stars = Mathf.Lerp(a.stars, b.stars, t),
        };
    }

    // Heights of the sun in degrees that belong to the looks. Between them they are mixed.
    private const float NightHeight = -11f, DuskHeight = -4.5f, HorizonHeight = 2f, MiddayHeight = 46f;

    // The light never goes out completely: without a main light the shadows would switch off with a jump.
    private const float NoLight = 0.002f;

    // The moon is up a little before sunset and a little after sunrise. Part of the night.
    private const float MoonMargin = 0.1f;

    private static readonly int ShaftStrengthId = Shader.PropertyToID("_Strength");

    // The hour of the day, from 0 to 24. The sun rises at 6 and sets at 18, however long that takes.
    public float Hour
    {
        get => hour;
        set => hour = Mathf.Repeat(value, 24f);
    }

    // The hour at which the sun stands where the scene has it, and a new game begins.
    public float StartHour { get; private set; }

    // 1 = day, 0 = night.
    public float Daylight { get; private set; } = 1f;
    public Vector3 ToSun { get; private set; }
    public Vector3 ToMoon { get; private set; }
    public bool IsShowing => showing;

    // The clock stops, for the start menu.
    public bool StandsStill { get; set; }

    // 0 = dry, 1 = a full shower. The Rain script sets it.
    public float Rain { get; set; }

    private float hour;
    private bool showing;

    // How the scene is without the cycle.
    private Look morning;
    private float morningHeight, reflections, shaftStrength;
    private Vector3 toMorningSun, pathSide, sunTop, moonTop;
    private Quaternion oldRotation;
    private Color oldLight;
    private float oldIntensity;
    private AmbientMode oldAmbientMode;
    private Vector3 ambientFit = Vector3.one; // makes the morning exactly as bright as Unity makes it
    private float morningBrightness;
    private MaterialPropertyBlock shaftBlock;

    private void OnEnable()
    {
        if (sun == null || scenery == null)
        {
            Debug.LogWarning("DayNightCycle needs the Directional Light and DistantScenery. Run Trailhead > Setup Day Night Cycle.", this);
            enabled = false;
            return;
        }
        StartShowing();
        Hour = StartHour;
        Show();
    }

    private void OnDisable() => StopShowing();

    private void Update()
    {
        if (StandsStill) return;
        // deltaTime is 0 while the Escape menu is open, so the clock stands still then.
        float seconds = hour >= Sunrise && hour < Sunset ? dayLength : nightLength;
        Hour += Time.deltaTime * 12f / Mathf.Max(seconds, 1f);
    }

    private void LateUpdate() => Show();

    // ------------------------------------------------------------------
    // Also used by the preview slider in the Inspector, so everything can be put back.
    // ------------------------------------------------------------------
    public void StartShowing()
    {
        if (showing) return;
        showing = true;

        oldRotation = sun.transform.rotation;
        oldLight = sun.color;
        oldIntensity = sun.intensity;
        oldAmbientMode = RenderSettings.ambientMode;
        SphericalHarmonicsL2 oldAmbient = RenderSettings.ambientProbe;
        reflections = RenderSettings.reflectionIntensity;

        morning = new Look
        {
            light = sun.color, intensity = sun.intensity, ambient = 1f,
            fog = scenery.fogColor, fogAmount = scenery.fogAmount, valleyFogAmount = scenery.valleyFogAmount,
            skyTop = scenery.skyTopColor, skyHorizon = scenery.skyHorizonColor, glowHeight = scenery.horizonGlowHeight,
            sun = scenery.sunColor, mountains = scenery.mountainColor, stars = scenery.stars,
        };

        // A tilted half circle from sunrise to sunset, through the place of the light in the scene.
        toMorningSun = -sun.transform.forward;
        morningHeight = Mathf.Clamp(HeightOf(toMorningSun), HorizonHeight + 1f, Mathf.Min(noonHeight, MiddayHeight) - 1f);
        float angle = Mathf.Asin(Mathf.Sin(morningHeight * Mathf.Deg2Rad) / Mathf.Sin(noonHeight * Mathf.Deg2Rad));
        float turn = Mathf.Atan(Mathf.Tan(angle) * Mathf.Cos(noonHeight * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        Vector3 flat = new Vector3(toMorningSun.x, 0f, toMorningSun.z).normalized;
        pathSide = Quaternion.Euler(0f, turn, 0f) * flat;
        Vector3 across = Quaternion.Euler(0f, -90f, 0f) * pathSide;
        sunTop = Quaternion.AngleAxis(-noonHeight, Vector3.Cross(Vector3.up, across)) * across;
        moonTop = Quaternion.AngleAxis(-moonHeight, Vector3.Cross(Vector3.up, across)) * across;
        StartHour = Sunrise + angle / Mathf.PI * 12f;

        PrepareAmbient();
        ambientFit = Vector3.one;
        SphericalHarmonicsL2 mine = AmbientFor(morning, toMorningSun);
        for (int c = 0; c < 3; c++) if (oldAmbient[c, 0] > 0.001f && mine[c, 0] > 0.001f) ambientFit[c] = Mathf.Clamp(oldAmbient[c, 0] / mine[c, 0], 0.5f, 2f);
        morningBrightness = Brightness(AmbientFor(morning, toMorningSun));
        if (lightShafts != null && lightShafts.sharedMaterial != null) shaftStrength = lightShafts.sharedMaterial.GetFloat(ShaftStrengthId);
        shaftBlock ??= new MaterialPropertyBlock();
    }

    public void StopShowing()
    {
        if (!showing) return;
        showing = false;
        if (sun != null)
        {
            sun.transform.rotation = oldRotation;
            sun.color = oldLight;
            sun.intensity = oldIntensity;
        }
        RenderSettings.ambientMode = oldAmbientMode;
        RenderSettings.reflectionIntensity = reflections;
        if (middayGrading != null) middayGrading.weight = 0f;
        if (nightGrading != null) nightGrading.weight = 0f;
        if (lightShafts != null)
        {
            lightShafts.SetPropertyBlock(null);
            lightShafts.enabled = true;
        }
        // Also lets Unity work out the light from the sky again.
        if (scenery != null && scenery.isActiveAndEnabled) scenery.StopShowing();
    }

    // Shows the scene as it is at this hour.
    public void Show()
    {
        if (!showing) return;
        PlaceSunAndMoon();
        float height = HeightOf(ToSun), moon = HeightOf(ToMoon);
        Look now = LookFor(height);
        if (Rain > 0f) AddRain(ref now);
        Daylight = Mathf.InverseLerp(DuskHeight, HorizonHeight + 4f, height);

        // Sunlight fades out just above the horizon; moonlight comes in once the sun is well below it.
        float sunlight = Smooth(0f, 9f, height);
        float moonlight = Smooth(-3f, -10f, height) * Smooth(3f, 16f, moon);
        bool isSun = height > -1.5f;
        sun.transform.rotation = Quaternion.LookRotation(isSun ? -ToSun : -ToMoon);
        sun.color = isSun ? now.light : night.light;
        sun.intensity = Mathf.Max(NoLight, (isSun ? now.intensity * sunlight : night.intensity * moonlight) * (1f - rainDimming * Rain));

        SphericalHarmonicsL2 ambient = AmbientFor(now, ToSun);
        RenderSettings.ambientMode = AmbientMode.Custom;
        RenderSettings.ambientProbe = ambient;
        // The reflection of the sky is a picture of the morning, so only its brightness follows.
        RenderSettings.reflectionIntensity = reflections * Mathf.Clamp01(Brightness(ambient) / Mathf.Max(morningBrightness, 0.001f));

        scenery.Show(new DistantScenery.Moment
        {
            fogColor = now.fog, fogAmount = now.fogAmount, valleyFogAmount = now.valleyFogAmount,
            skyTop = now.skyTop, skyHorizon = now.skyHorizon, horizonGlowHeight = now.glowHeight,
            sunColor = now.sun, mountainColor = now.mountains, stars = now.stars,
            moonColor = moonColor * Smooth(0f, -8f, height), toSun = ToSun, toMoon = ToMoon,
        });

        if (middayGrading != null) middayGrading.weight = Smooth(morningHeight, MiddayHeight, height);
        if (nightGrading != null) nightGrading.weight = Smooth(HorizonHeight, NightHeight, height);

        if (lightShafts != null)
        {
            // The beams are drawn for the morning sun, so they disappear when the sun moves away from there.
            float beams = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 6f, Vector3.Angle(ToSun, toMorningSun))) * sunlight;
            beams *= 1f - 0.8f * Rain;
            lightShafts.enabled = beams > 0.001f;
            shaftBlock.SetFloat(ShaftStrengthId, shaftStrength * beams);
            lightShafts.SetPropertyBlock(shaftBlock);
        }
        if (insects != null) insects.Daylight = Daylight;
    }

    // ------------------------------------------------------------------
    // Sun and moon
    // ------------------------------------------------------------------
    private void PlaceSunAndMoon()
    {
        float night = Mathf.Repeat(hour - Sunset, 24f) / 12f; // 0 = sunset, 1 = sunrise, up to 2
        float angle;
        if (night < 1f)
        {
            // The night goes faster. The sun speeds up and slows down below the horizon instead of
            // suddenly moving at another speed right when it sets.
            float speed = Mathf.Min(nightLength / Mathf.Max(dayLength, 1f), 3f);
            angle = 1f + speed * night + (3f - 3f * speed) * night * night + (2f * speed - 2f) * night * night * night;
        }
        else angle = night - 1f;
        ToSun = OnPath(angle, sunTop);

        // Seconds after sunset; negative just before it.
        float moonTime = night < 1.5f ? (night <= 1f ? night * nightLength : nightLength + (night - 1f) * dayLength) : (night - 2f) * dayLength;
        float rise = Mathf.Clamp(moonTime / Mathf.Max(nightLength, 1f) + MoonMargin, -0.5f, 1.5f + MoonMargin) / (1f + 2f * MoonMargin);
        ToMoon = OnPath(rise, moonTop);
    }

    // 0 = rising, 0.5 = highest, 1 = setting.
    private Vector3 OnPath(float part, Vector3 top)
    {
        float angle = part * Mathf.PI;
        return (Mathf.Cos(angle) * pathSide + Mathf.Sin(angle) * top).normalized;
    }

    // A slightly darker and greyer sky, and a little more fog.
    private void AddRain(ref Look look)
    {
        Color Grey(Color color, float amount)
        {
            float g = color.grayscale;
            return Color.Lerp(color, new Color(g * 0.95f, g, g * 1.06f, color.a), amount * Rain);
        }
        look.ambient *= 1f - rainDimming * 0.35f * Rain;
        look.fogAmount *= Mathf.Lerp(1f, rainFog, Rain);
        look.valleyFogAmount *= Mathf.Lerp(1f, rainFog, Rain);
        look.fog = Grey(look.fog, 0.45f);
        look.skyTop = Grey(look.skyTop, 0.6f);
        look.skyHorizon = Grey(look.skyHorizon, 0.5f);
        look.sun *= 1f - 0.6f * Rain;
        look.stars *= 1f - 0.7f * Rain;
    }

    private static float HeightOf(Vector3 direction) => Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;

    private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

    private Look LookFor(float height)
    {
        if (height < DuskHeight) return Look.Mix(night, dusk, Smooth(NightHeight, DuskHeight, height));
        if (height < HorizonHeight) return Look.Mix(dusk, horizon, Smooth(DuskHeight, HorizonHeight, height));
        if (height < morningHeight) return Look.Mix(horizon, morning, Smooth(HorizonHeight, morningHeight, height));
        return Look.Mix(morning, midday, Smooth(morningHeight, MiddayHeight, height));
    }

    // ------------------------------------------------------------------
    // Light from the sky in the shadows. Unity can work that out from the skybox, but that is far too
    // slow to do all the time. This adds up a few rings of the same sky colors instead.
    // ------------------------------------------------------------------
    private const int Rings = 14, PerRing = 6;
    private readonly Vector3[] skyDirections = new Vector3[Rings * PerRing];

    private void PrepareAmbient()
    {
        // Rings at equal steps of height all cover the same part of the sky.
        for (int r = 0; r < Rings; r++)
        {
            float up = (r + 0.5f) / Rings * 2f - 1f, flat = Mathf.Sqrt(1f - up * up);
            for (int i = 0; i < PerRing; i++)
            {
                float around = (i + r % 2 * 0.5f) * Mathf.PI * 2f / PerRing;
                skyDirections[r * PerRing + i] = new Vector3(Mathf.Sin(around) * flat, up, Mathf.Cos(around) * flat);
            }
        }
    }

    private SphericalHarmonicsL2 AmbientFor(in Look look, Vector3 toSun)
    {
        SphericalHarmonicsL2 light = default;
        Color fog = look.fog.linear, top = look.skyTop.linear, low = look.skyHorizon.linear;
        Color mountains = Color.Lerp(look.mountains.linear, fog, 0.4f);
        float mountainTop = scenery.mountainHeight * 0.5f, part = 4f / skyDirections.Length;
        for (int r = 0; r < Rings; r++)
        {
            Color color = fog;
            float up = skyDirections[r * PerRing].y;
            if (up > 0f)
            {
                color = Color.Lerp(low, top, 1f - Mathf.Exp(-up / look.glowHeight));
                color = Color.Lerp(mountains, color, Mathf.InverseLerp(mountainTop * 0.5f, mountainTop * 1.5f, up));
            }
            for (int i = 0; i < PerRing; i++) light.AddDirectionalLight(skyDirections[r * PerRing + i], color, part);
        }
        // The glow around the sun.
        if (toSun.y > -0.1f) light.AddDirectionalLight(toSun, look.sun.linear, 0.015f * Mathf.InverseLerp(-0.1f, 0.05f, toSun.y));
        for (int c = 0; c < 3; c++) for (int i = 0; i < 9; i++) light[c, i] *= ambientFit[c] * look.ambient;
        return light;
    }

    private static float Brightness(in SphericalHarmonicsL2 light) => light[0, 0] * 0.3f + light[1, 0] * 0.6f + light[2, 0] * 0.1f;
}
