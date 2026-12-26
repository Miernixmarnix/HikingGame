using System;
using UnityEngine;

// The light, the sky and the colors of Aruba through the day, for the parking lot and the spooky trail. Every look
// belongs to an hour, and in between they flow into each other. A new hike begins at Start Hour.
// Open one of the two scenes and move Preview Hour on the object "Aruba Day" to see an hour.
public class ArubaDayLooks : ScriptableObject
{
    [Tooltip("The time at which a new hike begins. 6 = when the sun has just come up.")]
    [Range(0f, 23.9f)] public float startHour = 6f;

    [Header("Path of the sun and the moon")]
    [Tooltip("Where the sun comes up. 0 = north, 90 = east. On the parking lot that is above the start of the trail.")]
    public float sunriseFrom = 97f;
    [Tooltip("The hours at which the sun touches the horizon.")]
    public float comesUp = 5.3f, goesDown = 18.5f;
    [Tooltip("Degrees above the horizon at noon and at midnight.")]
    [Range(25f, 85f)] public float noonHeight = 66f;
    [Range(25f, 85f)] public float moonHeight = 52f;

    [Tooltip("In the order of the hours.")]
    public Look[] looks =
    {
        new Look
        {
            name = "Night", hour = 4.3f, sun = new Color(0.64f, 0.76f, 1f), sunStrength = 0.85f,
            above = new Color(0.25f, 0.34f, 0.52f), around = new Color(0.2f, 0.27f, 0.4f), below = new Color(0.13f, 0.15f, 0.2f),
            haze = new Color(0.1f, 0.14f, 0.22f), hazeAmount = 0.007f, lowHaze = 0.004f, sunInHaze = 0.35f,
            skyTop = new Color(0.025f, 0.045f, 0.12f), skyMiddle = new Color(0.06f, 0.1f, 0.2f), skyLow = new Color(0.12f, 0.17f, 0.28f), skyAway = new Color(0.1f, 0.15f, 0.26f),
            glow = Color.black, hills = new Color(0.05f, 0.08f, 0.13f), stars = 1f, cloudLight = new Color(0.22f, 0.27f, 0.4f), cloudShade = new Color(0.1f, 0.13f, 0.21f), wisps = 0.15f,
            brightness = 0.75f, contrast = 8f, saturation = -10f, darkCorners = 0.26f, tint = new Color(0.95f, 0.98f, 1f),
        },
        new Look
        {
            name = "Dawn", hour = 5.35f, sun = new Color(1f, 0.55f, 0.42f), sunStrength = 0.6f,
            above = new Color(0.45f, 0.43f, 0.62f), around = new Color(0.55f, 0.4f, 0.47f), below = new Color(0.32f, 0.25f, 0.27f),
            haze = new Color(0.62f, 0.42f, 0.46f), hazeAmount = 0.008f, lowHaze = 0.012f, sunInHaze = 0.7f,
            skyTop = new Color(0.13f, 0.19f, 0.42f), skyMiddle = new Color(0.45f, 0.36f, 0.58f), skyLow = new Color(1f, 0.5f, 0.38f), skyAway = new Color(0.45f, 0.38f, 0.56f),
            glow = new Color(1f, 0.5f, 0.3f), hills = new Color(0.27f, 0.2f, 0.33f), stars = 0.25f, cloudLight = new Color(1f, 0.52f, 0.45f), cloudShade = new Color(0.36f, 0.31f, 0.48f), wisps = 0.8f,
            brightness = 0.3f, contrast = 8f, saturation = 6f, darkCorners = 0.24f, tint = Color.white,
        },
        new Look
        {
            name = "Six in the morning", hour = 6f, sun = new Color(1f, 0.66f, 0.38f), sunStrength = 5.5f,
            above = new Color(0.62f, 0.66f, 0.82f), around = new Color(0.78f, 0.66f, 0.62f), below = new Color(0.52f, 0.42f, 0.37f),
            haze = new Color(0.96f, 0.68f, 0.55f), hazeAmount = 0.0045f, lowHaze = 0.0085f, sunInHaze = 0.55f,
            skyTop = new Color(0.27f, 0.45f, 0.74f), skyMiddle = new Color(0.72f, 0.64f, 0.78f), skyLow = new Color(1f, 0.68f, 0.42f), skyAway = new Color(0.86f, 0.62f, 0.68f),
            glow = new Color(1f, 0.72f, 0.4f), hills = new Color(0.5f, 0.36f, 0.45f), stars = 0f, cloudLight = new Color(1f, 0.76f, 0.58f), cloudShade = new Color(0.66f, 0.52f, 0.66f), wisps = 1f,
            brightness = 0.3f, contrast = 10f, saturation = 12f, darkCorners = 0.22f, tint = Color.white,
        },
        new Look
        {
            name = "Golden morning", hour = 7.4f, sun = new Color(1f, 0.8f, 0.54f), sunStrength = 3.1f,
            above = new Color(0.6f, 0.7f, 0.85f), around = new Color(0.7f, 0.64f, 0.57f), below = new Color(0.52f, 0.43f, 0.34f),
            haze = new Color(0.86f, 0.76f, 0.66f), hazeAmount = 0.005f, lowHaze = 0.008f, sunInHaze = 0.8f,
            skyTop = new Color(0.17f, 0.43f, 0.76f), skyMiddle = new Color(0.55f, 0.72f, 0.86f), skyLow = new Color(1f, 0.85f, 0.63f), skyAway = new Color(0.76f, 0.78f, 0.84f),
            glow = new Color(1f, 0.84f, 0.58f), hills = new Color(0.5f, 0.48f, 0.5f), stars = 0f, cloudLight = new Color(1f, 0.93f, 0.8f), cloudShade = new Color(0.76f, 0.75f, 0.83f), wisps = 0.8f,
            brightness = 0.12f, contrast = 9f, saturation = 7f, darkCorners = 0.2f, tint = Color.white,
        },
        new Look { name = "Day", hour = 9.6f, sunStrength = 1.6f },
        new Look { name = "Afternoon", hour = 15.6f, sun = new Color(1f, 0.93f, 0.78f), sunStrength = 1.9f },
        new Look
        {
            name = "Late afternoon", hour = 17.1f, sun = new Color(1f, 0.78f, 0.5f), sunStrength = 2.7f,
            above = new Color(0.58f, 0.66f, 0.82f), around = new Color(0.72f, 0.62f, 0.52f), below = new Color(0.52f, 0.42f, 0.32f),
            haze = new Color(0.88f, 0.74f, 0.6f), hazeAmount = 0.005f, lowHaze = 0.004f, sunInHaze = 0.7f,
            skyTop = new Color(0.16f, 0.38f, 0.7f), skyMiddle = new Color(0.6f, 0.68f, 0.78f), skyLow = new Color(1f, 0.8f, 0.52f), skyAway = new Color(0.7f, 0.7f, 0.78f),
            glow = new Color(1f, 0.78f, 0.48f), hills = new Color(0.48f, 0.42f, 0.44f), stars = 0f, cloudLight = new Color(1f, 0.88f, 0.7f), cloudShade = new Color(0.74f, 0.68f, 0.75f), wisps = 0.7f,
            brightness = 0.12f, contrast = 9f, saturation = 6f, darkCorners = 0.22f, tint = Color.white,
        },
        new Look
        {
            name = "Sunset", hour = 18.1f, sun = new Color(1f, 0.5f, 0.26f), sunStrength = 3f,
            above = new Color(0.5f, 0.47f, 0.66f), around = new Color(0.68f, 0.46f, 0.44f), below = new Color(0.4f, 0.29f, 0.27f),
            haze = new Color(0.86f, 0.5f, 0.38f), hazeAmount = 0.006f, lowHaze = 0.005f, sunInHaze = 0.8f,
            skyTop = new Color(0.19f, 0.25f, 0.52f), skyMiddle = new Color(0.66f, 0.42f, 0.55f), skyLow = new Color(1f, 0.46f, 0.2f), skyAway = new Color(0.6f, 0.44f, 0.58f),
            glow = new Color(1f, 0.5f, 0.24f), hills = new Color(0.36f, 0.22f, 0.32f), stars = 0f, cloudLight = new Color(1f, 0.52f, 0.36f), cloudShade = new Color(0.46f, 0.34f, 0.5f), wisps = 1f,
            brightness = 0.2f, contrast = 10f, saturation = 10f, darkCorners = 0.24f, tint = Color.white,
        },
        new Look
        {
            name = "Dusk", hour = 19f, sun = new Color(0.8f, 0.6f, 0.75f), sunStrength = 0.5f,
            above = new Color(0.36f, 0.38f, 0.6f), around = new Color(0.38f, 0.33f, 0.46f), below = new Color(0.22f, 0.2f, 0.26f),
            haze = new Color(0.32f, 0.28f, 0.42f), hazeAmount = 0.007f, lowHaze = 0.004f, sunInHaze = 0.4f,
            skyTop = new Color(0.07f, 0.1f, 0.27f), skyMiddle = new Color(0.22f, 0.22f, 0.42f), skyLow = new Color(0.62f, 0.34f, 0.4f), skyAway = new Color(0.22f, 0.24f, 0.42f),
            glow = new Color(0.35f, 0.14f, 0.12f), hills = new Color(0.13f, 0.12f, 0.24f), stars = 0.4f, cloudLight = new Color(0.55f, 0.38f, 0.5f), cloudShade = new Color(0.2f, 0.2f, 0.35f), wisps = 0.6f,
            brightness = 0.5f, contrast = 8f, saturation = 0f, darkCorners = 0.25f, tint = Color.white,
        },
        new Look
        {
            name = "Night again", hour = 20.3f, sun = new Color(0.64f, 0.76f, 1f), sunStrength = 0.85f,
            above = new Color(0.25f, 0.34f, 0.52f), around = new Color(0.2f, 0.27f, 0.4f), below = new Color(0.13f, 0.15f, 0.2f),
            haze = new Color(0.1f, 0.14f, 0.22f), hazeAmount = 0.007f, lowHaze = 0.004f, sunInHaze = 0.35f,
            skyTop = new Color(0.025f, 0.045f, 0.12f), skyMiddle = new Color(0.06f, 0.1f, 0.2f), skyLow = new Color(0.12f, 0.17f, 0.28f), skyAway = new Color(0.1f, 0.15f, 0.26f),
            glow = Color.black, hills = new Color(0.05f, 0.08f, 0.13f), stars = 1f, cloudLight = new Color(0.22f, 0.27f, 0.4f), cloudShade = new Color(0.1f, 0.13f, 0.21f), wisps = 0.15f,
            brightness = 0.75f, contrast = 8f, saturation = -10f, darkCorners = 0.26f, tint = new Color(0.95f, 0.98f, 1f),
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

    // The colors here are those of the day.
    [Serializable]
    public class Look
    {
        public string name;
        [Range(0f, 24f)] public float hour;
        [Tooltip("The sun, or the moon at night.")] public Color sun = new Color(1f, 0.95f, 0.84f);
        public float sunStrength = 1.8f;
        [Tooltip("The light from the sky, from all sides, and from the ground.")]
        public Color above = new Color(0.62f, 0.72f, 0.84f), around = new Color(0.66f, 0.63f, 0.57f), below = new Color(0.56f, 0.48f, 0.38f);
        [Tooltip("The color of everything far away.")] public Color haze = new Color(0.7f, 0.79f, 0.81f);
        public float hazeAmount = 0.0035f;
        [Tooltip("The thin mist that hangs low and drifts, and how bright the sun makes it.")] public float lowHaze = 0.0012f, sunInHaze = 0.5f;
        public Color skyTop = new Color(0.09f, 0.4f, 0.78f), skyMiddle = new Color(0.38f, 0.66f, 0.88f);
        [Tooltip("Just above the horizon: on the side of the sun, and on the other side.")]
        public Color skyLow = new Color(0.72f, 0.88f, 0.94f), skyAway = new Color(0.66f, 0.84f, 0.93f);
        [Tooltip("Around the sun.")] public Color glow = new Color(1f, 0.93f, 0.78f);
        public Color hills = new Color(0.45f, 0.54f, 0.5f);
        [Range(0f, 1f)] public float stars;
        public Color cloudLight = new Color(1f, 0.98f, 0.94f), cloudShade = new Color(0.8f, 0.86f, 0.93f);
        [Tooltip("The thin clouds very high up.")] [Range(0f, 1f)] public float wisps = 0.35f;
        public float brightness = -0.2f, contrast = 8f, saturation = 2f;
        [Range(0f, 1f)] public float darkCorners = 0.2f;
        public Color tint = Color.white;

        public static Look Between(Look a, Look b, float t) => new Look
        {
            sun = Color.Lerp(a.sun, b.sun, t), sunStrength = Mathf.Lerp(a.sunStrength, b.sunStrength, t),
            above = Color.Lerp(a.above, b.above, t), around = Color.Lerp(a.around, b.around, t), below = Color.Lerp(a.below, b.below, t),
            haze = Color.Lerp(a.haze, b.haze, t), hazeAmount = Mathf.Lerp(a.hazeAmount, b.hazeAmount, t), lowHaze = Mathf.Lerp(a.lowHaze, b.lowHaze, t), sunInHaze = Mathf.Lerp(a.sunInHaze, b.sunInHaze, t),
            skyTop = Color.Lerp(a.skyTop, b.skyTop, t), skyMiddle = Color.Lerp(a.skyMiddle, b.skyMiddle, t), skyLow = Color.Lerp(a.skyLow, b.skyLow, t), skyAway = Color.Lerp(a.skyAway, b.skyAway, t),
            glow = Color.Lerp(a.glow, b.glow, t), hills = Color.Lerp(a.hills, b.hills, t), stars = Mathf.Lerp(a.stars, b.stars, t),
            cloudLight = Color.Lerp(a.cloudLight, b.cloudLight, t), cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, t), wisps = Mathf.Lerp(a.wisps, b.wisps, t),
            brightness = Mathf.Lerp(a.brightness, b.brightness, t), contrast = Mathf.Lerp(a.contrast, b.contrast, t), saturation = Mathf.Lerp(a.saturation, b.saturation, t),
            darkCorners = Mathf.Lerp(a.darkCorners, b.darkCorners, t), tint = Color.Lerp(a.tint, b.tint, t),
        };
    }
}
