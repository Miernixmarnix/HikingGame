using UnityEngine;

// How dark and hazy the spooky trail gets where the trees close above it, at every hour of the day. How shady a part is,
// is in ArubaTrailLayout.asset, and the light of the day itself in ArubaDayLooks.asset.
public class ArubaTrailMood : ScriptableObject
{
    [Range(0f, 1f), Tooltip("Makes the shady part darker and scarier. 0 = as usual, 1 = very dark. The open parts stay as they are.")]
    public float darkness;

    [Tooltip("How much of the light from the sky is left in the darkest part of the trail.")]
    [Range(0.1f, 1f)] public float skyLightLeft = 0.8f;
    [Tooltip("How much thicker the haze is there.")]
    [Range(1f, 6f)] public float moreHaze = 2.4f;
    [Tooltip("The color that the light gets there.")]
    public Color shadeTint = new Color(0.8f, 1f, 0.82f);
}
