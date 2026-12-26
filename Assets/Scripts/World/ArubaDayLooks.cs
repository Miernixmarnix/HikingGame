using System;
using UnityEngine;

// The light, the sky and the colors of Aruba through the day, for the parking lot and the spooky trail. Every look
// belongs to an hour, and in between they flow into each other. A new hike begins at Start Hour.
// Open one of the two scenes and move Preview Hour on the object "Aruba Day" to see an hour.
public class ArubaDayLooks : ScriptableObject
{
    [Tooltip("The time at which a new hike begins. 5 = still dark, with the first glow in the east.")]
    [Range(0f, 23.9f)] public float startHour = 5f;
    [Tooltip("Real minutes that the first dawn of a new hike takes, from Start Hour until Slow Until. After that the clock gets up to its usual speed.")]
    [Range(0.5f, 15f)] public float firstDawnMinutes = 3.5f;
    [Range(0f, 23.9f)] public float slowUntil = 6.5f;

    [Header("Path of the sun and the moon")]
    [Tooltip("Where the sun comes up. 0 = north, 90 = east. On the parking lot that is above the start of the trail.")]
    public float sunriseFrom = 97f;
    [Tooltip("The hours at which the sun touches the horizon.")]
    public float comesUp = 5.75f, goesDown = 18.5f;
    [Tooltip("Degrees above the horizon at noon and at midnight.")]
    [Range(25f, 85f)] public float noonHeight = 66f;
    [Range(25f, 85f)] public float moonHeight = 52f;

    [Header("Jeep")]
    [Tooltip("How bright the little warm lamp in the jeep is while it is dark. 0 = off.")]
    [Range(0f, 5f)] public float jeepLamp = 2.4f;

    [Tooltip("In the order of the hours.")]
    public Look[] looks =
    {
        new Look
        {
            name = "Night", hour = 3.9f, sun = new Color(0.64f, 0.76f, 1f), sunStrength = 0.9f, beams = 0f,
            above = new Color(0.2f, 0.28f, 0.46f), around = new Color(0.15f, 0.21f, 0.33f), below = new Color(0.1f, 0.12f, 0.17f), sunSide = new Color(0f, 0f, 0f),
            haze = new Color(0.08f, 0.115f, 0.19f), hazeAmount = 0.006f, lowHaze = 0.004f, sunInHaze = 0.35f,
            skyTop = new Color(0.02f, 0.038f, 0.11f), skyMiddle = new Color(0.05f, 0.085f, 0.19f), skyLow = new Color(0.1f, 0.15f, 0.27f), skyAway = new Color(0.08f, 0.13f, 0.24f), horizonHeight = 1f,
            glow = new Color(0f, 0f, 0f), hills = new Color(0.035f, 0.055f, 0.1f), stars = 1f, cloudLight = new Color(0.2f, 0.25f, 0.38f), cloudShade = new Color(0.08f, 0.11f, 0.19f), wisps = 0.1f,
            brightness = 0.75f, contrast = 8f, saturation = -6f, tint = new Color(0.95f, 0.98f, 1f), darkCorners = 0.26f, cornerColor = new Color(0.02f, 0.03f, 0.08f),
            bloom = 0.35f, bloomTint = new Color(0.8f, 0.88f, 1f), shadowTone = new Color(0.46f, 0.49f, 0.56f), lightTone = new Color(0.5f, 0.5f, 0.5f),
        },
        new Look
        {
            name = "Five in the morning", hour = 5f, sun = new Color(0.55f, 0.68f, 1f), sunStrength = 0.5f, beams = 0f,
            above = new Color(0.19f, 0.25f, 0.45f), around = new Color(0.15f, 0.18f, 0.31f), below = new Color(0.1f, 0.11f, 0.17f), sunSide = new Color(0.3f, 0.17f, 0.16f),
            haze = new Color(0.085f, 0.115f, 0.2f), hazeAmount = 0.005f, lowHaze = 0.007f, sunInHaze = 0.35f,
            skyTop = new Color(0.035f, 0.065f, 0.2f), skyMiddle = new Color(0.1f, 0.17f, 0.38f), skyLow = new Color(1.3f, 0.5f, 0.13f), skyAway = new Color(0.1f, 0.16f, 0.32f), horizonHeight = 0.48f,
            glow = new Color(0.9f, 0.4f, 0.22f), hills = new Color(0.035f, 0.045f, 0.09f), stars = 0.8f, cloudLight = new Color(0.42f, 0.26f, 0.34f), cloudShade = new Color(0.08f, 0.11f, 0.21f), wisps = 0.1f,
            brightness = 0.6f, contrast = 8f, saturation = 4f, tint = new Color(1f, 1f, 1f), darkCorners = 0.26f, cornerColor = new Color(0.02f, 0.03f, 0.08f),
            bloom = 0.4f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.46f, 0.49f, 0.56f), lightTone = new Color(0.54f, 0.5f, 0.46f),
        },
        new Look
        {
            name = "First colors", hour = 5.45f, sun = new Color(0.8f, 0.6f, 0.7f), sunStrength = 0.3f, beams = 0f,
            above = new Color(0.3f, 0.35f, 0.56f), around = new Color(0.3f, 0.29f, 0.42f), below = new Color(0.17f, 0.16f, 0.22f), sunSide = new Color(0.6f, 0.3f, 0.25f),
            haze = new Color(0.24f, 0.22f, 0.34f), hazeAmount = 0.0055f, lowHaze = 0.01f, sunInHaze = 0.5f,
            skyTop = new Color(0.08f, 0.14f, 0.36f), skyMiddle = new Color(0.32f, 0.28f, 0.5f), skyLow = new Color(1.2f, 0.52f, 0.2f), skyAway = new Color(0.24f, 0.27f, 0.47f), horizonHeight = 0.72f,
            glow = new Color(1f, 0.4f, 0.25f), hills = new Color(0.11f, 0.1f, 0.19f), stars = 0.3f, cloudLight = new Color(1f, 0.45f, 0.42f), cloudShade = new Color(0.22f, 0.2f, 0.36f), wisps = 0.15f,
            brightness = 0.5f, contrast = 8f, saturation = 6f, tint = new Color(1f, 1f, 1f), darkCorners = 0.25f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.45f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.42f, 0.46f, 0.6f), lightTone = new Color(0.62f, 0.53f, 0.43f),
        },
        new Look
        {
            name = "Sunrise", hour = 5.95f, sun = new Color(1f, 0.55f, 0.3f), sunStrength = 4f, beams = 0.22f,
            above = new Color(0.36f, 0.42f, 0.62f), around = new Color(0.4f, 0.35f, 0.44f), below = new Color(0.24f, 0.2f, 0.22f), sunSide = new Color(0.85f, 0.5f, 0.35f),
            haze = new Color(0.52f, 0.38f, 0.42f), hazeAmount = 0.005f, lowHaze = 0.009f, sunInHaze = 0.5f,
            skyTop = new Color(0.14f, 0.24f, 0.5f), skyMiddle = new Color(0.5f, 0.42f, 0.6f), skyLow = new Color(1f, 0.56f, 0.3f), skyAway = new Color(0.45f, 0.4f, 0.56f), horizonHeight = 0.95f,
            glow = new Color(1f, 0.58f, 0.32f), hills = new Color(0.28f, 0.2f, 0.3f), stars = 0f, cloudLight = new Color(1f, 0.6f, 0.45f), cloudShade = new Color(0.42f, 0.34f, 0.5f), wisps = 0.2f,
            brightness = 0.4f, contrast = 10f, saturation = 6f, tint = new Color(1f, 1f, 1f), darkCorners = 0.25f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.45f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.42f, 0.46f, 0.6f), lightTone = new Color(0.62f, 0.53f, 0.43f),
        },
        new Look
        {
            name = "First gold", hour = 6.5f, sun = new Color(1f, 0.7f, 0.42f), sunStrength = 4.8f, beams = 0.26f,
            above = new Color(0.42f, 0.5f, 0.68f), around = new Color(0.46f, 0.43f, 0.47f), below = new Color(0.32f, 0.27f, 0.24f), sunSide = new Color(0.8f, 0.56f, 0.38f),
            haze = new Color(0.64f, 0.54f, 0.54f), hazeAmount = 0.004f, lowHaze = 0.006f, sunInHaze = 0.5f,
            skyTop = new Color(0.2f, 0.36f, 0.62f), skyMiddle = new Color(0.58f, 0.58f, 0.7f), skyLow = new Color(1f, 0.7f, 0.42f), skyAway = new Color(0.62f, 0.56f, 0.64f), horizonHeight = 1f,
            glow = new Color(1f, 0.72f, 0.42f), hills = new Color(0.42f, 0.34f, 0.42f), stars = 0f, cloudLight = new Color(1f, 0.78f, 0.58f), cloudShade = new Color(0.6f, 0.52f, 0.64f), wisps = 0.2f,
            brightness = 0.35f, contrast = 10f, saturation = 6f, tint = new Color(1f, 1f, 1f), darkCorners = 0.25f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.45f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.42f, 0.46f, 0.6f), lightTone = new Color(0.62f, 0.53f, 0.43f),
        },
        new Look
        {
            name = "Golden morning", hour = 7.6f, sun = new Color(1f, 0.83f, 0.6f), sunStrength = 3f, beams = 0.2f,
            above = new Color(0.46f, 0.57f, 0.72f), around = new Color(0.5f, 0.5f, 0.5f), below = new Color(0.4f, 0.34f, 0.28f), sunSide = new Color(0.5f, 0.4f, 0.28f),
            haze = new Color(0.66f, 0.68f, 0.68f), hazeAmount = 0.0028f, lowHaze = 0.0018f, sunInHaze = 0.4f,
            skyTop = new Color(0.2f, 0.44f, 0.7f), skyMiddle = new Color(0.5f, 0.68f, 0.8f), skyLow = new Color(0.98f, 0.86f, 0.66f), skyAway = new Color(0.7f, 0.77f, 0.82f), horizonHeight = 1f,
            glow = new Color(1f, 0.84f, 0.58f), hills = new Color(0.44f, 0.47f, 0.5f), stars = 0f, cloudLight = new Color(1f, 0.94f, 0.84f), cloudShade = new Color(0.72f, 0.73f, 0.8f), wisps = 0.2f,
            brightness = 0.25f, contrast = 10f, saturation = 5f, tint = new Color(1f, 1f, 1f), darkCorners = 0.23f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.4f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.45f, 0.48f, 0.57f), lightTone = new Color(0.57f, 0.52f, 0.46f),
        },
        new Look
        {
            name = "Day", hour = 10f, sun = new Color(1f, 0.95f, 0.86f), sunStrength = 1.7f, beams = 0f,
            above = new Color(0.5f, 0.62f, 0.75f), around = new Color(0.52f, 0.54f, 0.55f), below = new Color(0.46f, 0.4f, 0.32f), sunSide = new Color(0.1f, 0.09f, 0.06f),
            haze = new Color(0.62f, 0.73f, 0.77f), hazeAmount = 0.0022f, lowHaze = 0.0008f, sunInHaze = 0.4f,
            skyTop = new Color(0.13f, 0.42f, 0.74f), skyMiddle = new Color(0.4f, 0.66f, 0.84f), skyLow = new Color(0.72f, 0.86f, 0.9f), skyAway = new Color(0.64f, 0.81f, 0.89f), horizonHeight = 1f,
            glow = new Color(1f, 0.95f, 0.82f), hills = new Color(0.4f, 0.5f, 0.5f), stars = 0f, cloudLight = new Color(1f, 0.99f, 0.96f), cloudShade = new Color(0.76f, 0.83f, 0.91f), wisps = 0.12f,
            brightness = 0.1f, contrast = 10f, saturation = 5f, tint = new Color(1f, 1f, 1f), darkCorners = 0.2f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.25f, bloomTint = new Color(1f, 1f, 1f), shadowTone = new Color(0.48f, 0.5f, 0.54f), lightTone = new Color(0.52f, 0.51f, 0.48f),
        },
        new Look
        {
            name = "Afternoon", hour = 15f, sun = new Color(1f, 0.93f, 0.8f), sunStrength = 1.9f, beams = 0f,
            above = new Color(0.5f, 0.61f, 0.74f), around = new Color(0.52f, 0.53f, 0.53f), below = new Color(0.46f, 0.39f, 0.31f), sunSide = new Color(0.2f, 0.16f, 0.1f),
            haze = new Color(0.64f, 0.72f, 0.75f), hazeAmount = 0.0022f, lowHaze = 0.0008f, sunInHaze = 0.4f,
            skyTop = new Color(0.14f, 0.41f, 0.72f), skyMiddle = new Color(0.42f, 0.65f, 0.82f), skyLow = new Color(0.76f, 0.85f, 0.86f), skyAway = new Color(0.65f, 0.79f, 0.87f), horizonHeight = 1f,
            glow = new Color(1f, 0.92f, 0.76f), hills = new Color(0.4f, 0.48f, 0.49f), stars = 0f, cloudLight = new Color(1f, 0.98f, 0.92f), cloudShade = new Color(0.76f, 0.81f, 0.89f), wisps = 0.12f,
            brightness = 0.1f, contrast = 10f, saturation = 5f, tint = new Color(1f, 1f, 1f), darkCorners = 0.2f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.27f, bloomTint = new Color(1f, 0.97f, 0.92f), shadowTone = new Color(0.48f, 0.5f, 0.54f), lightTone = new Color(0.52f, 0.51f, 0.48f),
        },
        new Look
        {
            name = "Late afternoon", hour = 17f, sun = new Color(1f, 0.78f, 0.5f), sunStrength = 3.6f, beams = 0.28f,
            above = new Color(0.45f, 0.52f, 0.67f), around = new Color(0.48f, 0.45f, 0.46f), below = new Color(0.36f, 0.3f, 0.24f), sunSide = new Color(0.7f, 0.5f, 0.32f),
            haze = new Color(0.66f, 0.58f, 0.54f), hazeAmount = 0.0032f, lowHaze = 0.002f, sunInHaze = 0.5f,
            skyTop = new Color(0.24f, 0.42f, 0.64f), skyMiddle = new Color(0.58f, 0.62f, 0.7f), skyLow = new Color(1f, 0.72f, 0.42f), skyAway = new Color(0.6f, 0.6f, 0.68f), horizonHeight = 1.1f,
            glow = new Color(1f, 0.76f, 0.46f), hills = new Color(0.4f, 0.37f, 0.44f), stars = 0f, cloudLight = new Color(1f, 0.85f, 0.66f), cloudShade = new Color(0.64f, 0.6f, 0.7f), wisps = 0.2f,
            brightness = 0.35f, contrast = 10f, saturation = 6f, tint = new Color(1f, 1f, 1f), darkCorners = 0.25f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.45f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.42f, 0.46f, 0.6f), lightTone = new Color(0.62f, 0.53f, 0.43f),
        },
        new Look
        {
            name = "Sunset", hour = 18.15f, sun = new Color(1f, 0.5f, 0.26f), sunStrength = 4.4f, beams = 0.25f,
            above = new Color(0.35f, 0.39f, 0.55f), around = new Color(0.38f, 0.33f, 0.38f), below = new Color(0.24f, 0.2f, 0.2f), sunSide = new Color(0.85f, 0.44f, 0.28f),
            haze = new Color(0.52f, 0.34f, 0.36f), hazeAmount = 0.004f, lowHaze = 0.004f, sunInHaze = 0.5f,
            skyTop = new Color(0.17f, 0.23f, 0.46f), skyMiddle = new Color(0.5f, 0.36f, 0.52f), skyLow = new Color(1f, 0.46f, 0.2f), skyAway = new Color(0.42f, 0.35f, 0.5f), horizonHeight = 1f,
            glow = new Color(1f, 0.5f, 0.24f), hills = new Color(0.26f, 0.18f, 0.29f), stars = 0f, cloudLight = new Color(1f, 0.52f, 0.36f), cloudShade = new Color(0.4f, 0.3f, 0.46f), wisps = 0.25f,
            brightness = 0.4f, contrast = 10f, saturation = 8f, tint = new Color(1f, 1f, 1f), darkCorners = 0.25f, cornerColor = new Color(0.12f, 0.06f, 0.08f),
            bloom = 0.45f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.42f, 0.46f, 0.6f), lightTone = new Color(0.62f, 0.53f, 0.43f),
        },
        new Look
        {
            name = "Dusk", hour = 19.05f, sun = new Color(0.8f, 0.6f, 0.75f), sunStrength = 0.4f, beams = 0f,
            above = new Color(0.27f, 0.31f, 0.52f), around = new Color(0.25f, 0.25f, 0.38f), below = new Color(0.15f, 0.15f, 0.2f), sunSide = new Color(0.45f, 0.22f, 0.22f),
            haze = new Color(0.18f, 0.18f, 0.3f), hazeAmount = 0.005f, lowHaze = 0.004f, sunInHaze = 0.4f,
            skyTop = new Color(0.06f, 0.1f, 0.27f), skyMiddle = new Color(0.2f, 0.2f, 0.42f), skyLow = new Color(0.75f, 0.34f, 0.28f), skyAway = new Color(0.17f, 0.2f, 0.38f), horizonHeight = 0.7f,
            glow = new Color(0.5f, 0.2f, 0.14f), hills = new Color(0.08f, 0.08f, 0.16f), stars = 0.4f, cloudLight = new Color(0.6f, 0.35f, 0.42f), cloudShade = new Color(0.15f, 0.15f, 0.29f), wisps = 0.15f,
            brightness = 0.55f, contrast = 8f, saturation = 4f, tint = new Color(1f, 1f, 1f), darkCorners = 0.25f, cornerColor = new Color(0.02f, 0.03f, 0.08f),
            bloom = 0.4f, bloomTint = new Color(1f, 0.88f, 0.74f), shadowTone = new Color(0.42f, 0.46f, 0.6f), lightTone = new Color(0.54f, 0.5f, 0.46f),
        },
        new Look
        {
            name = "Night again", hour = 20.3f, sun = new Color(0.64f, 0.76f, 1f), sunStrength = 0.9f, beams = 0f,
            above = new Color(0.2f, 0.28f, 0.46f), around = new Color(0.15f, 0.21f, 0.33f), below = new Color(0.1f, 0.12f, 0.17f), sunSide = new Color(0f, 0f, 0f),
            haze = new Color(0.08f, 0.115f, 0.19f), hazeAmount = 0.006f, lowHaze = 0.004f, sunInHaze = 0.35f,
            skyTop = new Color(0.02f, 0.038f, 0.11f), skyMiddle = new Color(0.05f, 0.085f, 0.19f), skyLow = new Color(0.1f, 0.15f, 0.27f), skyAway = new Color(0.08f, 0.13f, 0.24f), horizonHeight = 1f,
            glow = new Color(0f, 0f, 0f), hills = new Color(0.035f, 0.055f, 0.1f), stars = 1f, cloudLight = new Color(0.2f, 0.25f, 0.38f), cloudShade = new Color(0.08f, 0.11f, 0.19f), wisps = 0.1f,
            brightness = 0.75f, contrast = 8f, saturation = -6f, tint = new Color(0.95f, 0.98f, 1f), darkCorners = 0.26f, cornerColor = new Color(0.02f, 0.03f, 0.08f),
            bloom = 0.35f, bloomTint = new Color(0.8f, 0.88f, 1f), shadowTone = new Color(0.46f, 0.49f, 0.56f), lightTone = new Color(0.5f, 0.5f, 0.5f),
        },
    };

    // The look at this hour, between the one before it and the one after it.
    public Look At(float hour)
    {
        int next = Array.FindIndex(looks, l => l.hour > hour);
        Look b = looks[Mathf.Max(next, 0)], a = looks[(Mathf.Max(next, 0) + looks.Length - 1) % looks.Length];
        float between = Mathf.Repeat(b.hour - a.hour, 24f);
        return Look.Between(a, b, Mathf.SmoothStep(0f, 1f, Mathf.Repeat(hour - a.hour, 24f) / Mathf.Max(between, 0.01f)));
    }

    [Serializable]
    public class Look
    {
        public string name;
        [Range(0f, 24f)] public float hour;
        [Tooltip("The sun, or the moon at night.")] public Color sun;
        public float sunStrength;
        [Tooltip("The rays between the trees.")] [Range(0f, 1f)] public float beams;
        [Tooltip("The light in the shadows: from the sky, from all sides, from the ground, and what comes from the side of the sun on top of that.")]
        public Color above, around, below, sunSide;
        [Tooltip("The color of everything far away.")] public Color haze;
        public float hazeAmount;
        [Tooltip("The thin mist that hangs low and drifts, and how bright the sun makes it.")] public float lowHaze, sunInHaze;
        public Color skyTop, skyMiddle;
        [Tooltip("Just above the horizon: on the side of the sun, and on the other side.")] public Color skyLow, skyAway;
        [Tooltip("How far up these two reach. Low = only a thin line.")] [Range(0.2f, 2f)] public float horizonHeight;
        [Tooltip("Around the sun.")] public Color glow;
        public Color hills;
        [Range(0f, 1f)] public float stars;
        public Color cloudLight, cloudShade;
        [Tooltip("The thin clouds very high up.")] [Range(0f, 1f)] public float wisps;

        [Header("Like a filter in front of the camera")]
        public float brightness;
        public float contrast, saturation;
        public Color tint;
        [Range(0f, 1f)] public float darkCorners;
        public Color cornerColor;
        [Tooltip("The soft shine around everything bright.")] [Range(0f, 2f)] public float bloom;
        public Color bloomTint;
        [Tooltip("Grey = no change.")] public Color shadowTone, lightTone;

        public static Look Between(Look a, Look b, float t)
        {
            Color Mix(Color from, Color to) => Color.Lerp(from, to, t);
            float Blend(float from, float to) => Mathf.Lerp(from, to, t);
            return new Look
            {
                sun = Mix(a.sun, b.sun), sunStrength = Blend(a.sunStrength, b.sunStrength), beams = Blend(a.beams, b.beams),
                above = Mix(a.above, b.above), around = Mix(a.around, b.around), below = Mix(a.below, b.below), sunSide = Mix(a.sunSide, b.sunSide),
                haze = Mix(a.haze, b.haze), hazeAmount = Blend(a.hazeAmount, b.hazeAmount), lowHaze = Blend(a.lowHaze, b.lowHaze), sunInHaze = Blend(a.sunInHaze, b.sunInHaze),
                skyTop = Mix(a.skyTop, b.skyTop), skyMiddle = Mix(a.skyMiddle, b.skyMiddle), skyLow = Mix(a.skyLow, b.skyLow), skyAway = Mix(a.skyAway, b.skyAway), horizonHeight = Blend(a.horizonHeight, b.horizonHeight),
                glow = Mix(a.glow, b.glow), hills = Mix(a.hills, b.hills), stars = Blend(a.stars, b.stars), cloudLight = Mix(a.cloudLight, b.cloudLight), cloudShade = Mix(a.cloudShade, b.cloudShade), wisps = Blend(a.wisps, b.wisps),
                brightness = Blend(a.brightness, b.brightness), contrast = Blend(a.contrast, b.contrast), saturation = Blend(a.saturation, b.saturation), tint = Mix(a.tint, b.tint),
                darkCorners = Blend(a.darkCorners, b.darkCorners), cornerColor = Mix(a.cornerColor, b.cornerColor), bloom = Blend(a.bloom, b.bloom), bloomTint = Mix(a.bloomTint, b.bloomTint),
                shadowTone = Mix(a.shadowTone, b.shadowTone), lightTone = Mix(a.lightTone, b.lightTone),
            };
        }
    }
}
