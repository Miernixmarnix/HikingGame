using System;
using UnityEngine;

// The light, the haze and the colors of the spooky trail. Darkness goes from daytime to night, and everything in between.
// Trailhead > Aruba > Trail Look > Daytime and Night set it to 0 and 1.
public class ArubaTrailMood : ScriptableObject
{
    [Range(0f, 1f), Tooltip("0 = daytime, 0.5 = dusk, 1 = night. You see it at once in the open trail scene.")]
    public float darkness;

    public Look day = new Look
    {
        sun = new Color(1f, 0.9f, 0.72f), sunStrength = 1.9f, sunHeight = 43f, sunFrom = 118f,
        above = new Color(0.72f, 0.82f, 0.88f), around = new Color(0.72f, 0.72f, 0.6f), below = new Color(0.58f, 0.52f, 0.39f),
        haze = new Color(0.66f, 0.72f, 0.66f), hazeAmount = 0.007f, lowHaze = 0.006f, sunInHaze = 0.35f,
        skyTop = new Color(0.2f, 0.42f, 0.62f), skyLow = new Color(0.72f, 0.82f, 0.82f), hills = new Color(0.42f, 0.5f, 0.45f),
        brightness = 0.12f, contrast = 8f, saturation = -4f, darkCorners = 0.24f, tint = Color.white,
    };

    public Look night = new Look
    {
        sun = new Color(0.62f, 0.76f, 1f), sunStrength = 0.75f, sunHeight = 40f, sunFrom = 118f,
        above = new Color(0.19f, 0.26f, 0.37f), around = new Color(0.15f, 0.2f, 0.27f), below = new Color(0.09f, 0.11f, 0.13f),
        haze = new Color(0.07f, 0.1f, 0.13f), hazeAmount = 0.03f, lowHaze = 0.025f, sunInHaze = 0.5f,
        skyTop = new Color(0.015f, 0.03f, 0.07f), skyLow = new Color(0.07f, 0.11f, 0.16f), hills = new Color(0.03f, 0.05f, 0.07f), stars = 1f,
        brightness = 0.95f, contrast = 12f, saturation = -28f, darkCorners = 0.38f, tint = new Color(0.94f, 0.98f, 1f),
    };

    [Header("Where it is shady")]
    [Tooltip("How much of the light from the sky is left in the darkest part of the trail.")]
    [Range(0.1f, 1f)] public float skyLightLeft = 0.58f;
    [Tooltip("How much thicker the haze is there.")]
    [Range(1f, 6f)] public float moreHaze = 2.6f;
    [Tooltip("The color that the light gets there.")]
    public Color shadeTint = new Color(0.8f, 1f, 0.82f);

    [Serializable]
    public class Look
    {
        [Tooltip("The sun, or the moon at night.")] public Color sun;
        public float sunStrength;
        [Tooltip("Degrees above the horizon. Low = long shadows.")] public float sunHeight;
        [Tooltip("Where it stands. 0 = north, 90 = east.")] public float sunFrom;
        [Tooltip("The light from the sky, from all sides, and from the ground.")] public Color above, around, below;
        [Tooltip("The color of everything far away.")] public Color haze;
        public float hazeAmount;
        [Tooltip("The thin haze that hangs low and drifts, and how bright the sun makes it.")] public float lowHaze, sunInHaze;
        public Color skyTop, skyLow, hills;
        [Range(0f, 1f)] public float stars;
        public float brightness, contrast, saturation;
        [Range(0f, 1f)] public float darkCorners;
        public Color tint;

        public static Look Between(Look a, Look b, float t) => new Look
        {
            sun = Color.Lerp(a.sun, b.sun, t), sunStrength = Mathf.Lerp(a.sunStrength, b.sunStrength, t), sunHeight = Mathf.Lerp(a.sunHeight, b.sunHeight, t), sunFrom = Mathf.LerpAngle(a.sunFrom, b.sunFrom, t),
            above = Color.Lerp(a.above, b.above, t), around = Color.Lerp(a.around, b.around, t), below = Color.Lerp(a.below, b.below, t),
            haze = Color.Lerp(a.haze, b.haze, t), hazeAmount = Mathf.Lerp(a.hazeAmount, b.hazeAmount, t), lowHaze = Mathf.Lerp(a.lowHaze, b.lowHaze, t), sunInHaze = Mathf.Lerp(a.sunInHaze, b.sunInHaze, t),
            skyTop = Color.Lerp(a.skyTop, b.skyTop, t), skyLow = Color.Lerp(a.skyLow, b.skyLow, t), hills = Color.Lerp(a.hills, b.hills, t), stars = Mathf.Lerp(a.stars, b.stars, t * t),
            brightness = Mathf.Lerp(a.brightness, b.brightness, t), contrast = Mathf.Lerp(a.contrast, b.contrast, t), saturation = Mathf.Lerp(a.saturation, b.saturation, t),
            darkCorners = Mathf.Lerp(a.darkCorners, b.darkCorners, t), tint = Color.Lerp(a.tint, b.tint, t),
        };
    }
}
