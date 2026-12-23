using UnityEngine;

// The dark, foggy look of the night scene. Trailhead > Setup Night Mood adds it, together with the
// drifting fog on this object, and Trailhead > Restore Old Night Look puts the old look back.
// The rest of the look is in the Directional Light, DistantScenery and the Global Volume.
public class NightMood : MonoBehaviour
{
    // How everything was before, for Restore Old Night Look.
    [HideInInspector] public DayMood.Look oldLook;
    [HideInInspector] public float oldStars;
}
