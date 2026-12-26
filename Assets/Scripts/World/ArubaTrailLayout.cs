using System;
using UnityEngine;

// Everything about the spooky trail that can be changed: where it goes, how wide, how high, and what grows there.
// All places are in meters from the start of the trail: x = east, y = north. The bends were traced from the pictures;
// how long it really is, is a guess, and Scale changes that in one go. The heights are a guess too.
//
// After a change: run Trailhead > Aruba > Build Spooky Trail. The light and the haze are in ArubaTrailMood.asset, and
// the colors of the plants and the grass in ArubaLayout.asset.
public class ArubaTrailLayout : ScriptableObject
{
    [Tooltip("Another number gives other plants and bumps. The trail stays.")]
    public int seed = 4;

    [Header("The trail")]
    [Tooltip("1.2 = all of it 20% longer, with the same bends.")]
    [Range(0.4f, 2f)] public float scale = 1f;
    [Tooltip("Add points at the end to continue the trail later.")]
    public Vector2[] route =
    {
        new Vector2(0f, 0f), new Vector2(3.1f, -2.2f), new Vector2(5.2f, -6.9f), new Vector2(6.5f, -12.5f), new Vector2(7.9f, -18.1f), new Vector2(8.5f, -23.8f), new Vector2(10.6f, -27.5f),
        new Vector2(14.4f, -29f), new Vector2(18.8f, -28.5f), new Vector2(24.4f, -27.5f), new Vector2(29.4f, -26.5f), new Vector2(32.8f, -22.5f), new Vector2(35.6f, -17.8f), new Vector2(38.1f, -13.5f),
        new Vector2(41f, -9.4f), new Vector2(45.6f, -6.5f), new Vector2(50.5f, 1.6f), new Vector2(54.8f, 9.1f), new Vector2(59.8f, 15.5f), new Vector2(66.3f, 25.8f), new Vector2(71.5f, 33.2f),
        new Vector2(74.6f, 40.6f), new Vector2(75.6f, 48.7f), new Vector2(75.7f, 55f), new Vector2(77.8f, 61.7f), new Vector2(83.9f, 65.8f), new Vector2(90f, 67.7f), new Vector2(98.5f, 72.6f),
        new Vector2(107f, 77.5f), new Vector2(113.5f, 80.4f), new Vector2(122.7f, 86f), new Vector2(134.4f, 91.3f), new Vector2(144.6f, 95.7f), new Vector2(159.1f, 99.5f),
    };
    [Tooltip("Meters. Small extra bends.")]
    [Range(0f, 1.5f)] public float wiggle = 0.45f;
    [Tooltip("The bare sandy place in the first bend.")]
    public Vector2[] openPlace =
    {
        new Vector2(16.8f, -30.2f), new Vector2(19f, -31.7f), new Vector2(22.3f, -31.4f), new Vector2(24.6f, -30f), new Vector2(25.2f, -27f), new Vector2(23.2f, -25.3f), new Vector2(20f, -25.1f), new Vector2(17.3f, -26.5f),
    };
    [Tooltip("The path to the south that is closed by thorns. The player can walk the first meters of it.")]
    public Vector2[] sidePath = { new Vector2(26.6f, -27.2f), new Vector2(29f, -30f), new Vector2(30.6f, -33.2f), new Vector2(32f, -36f) };
    public float sidePathOpen = 4f;

    [Header("Stretches")]
    [Tooltip("Each begins at a distance from the start, in meters at scale 1, and goes on until the next.")]
    public Stretch[] stretches =
    {
        new Stretch { name = "Footpath", from = 0f, width = 1.35f, soil = Soil.Pale, trees = 0.2f, green = 0.7f, shade = 0.08f },
        new Stretch { name = "Open place", from = 38f, width = 1.7f, soil = Soil.Sand, trees = 0.15f, green = 0.35f, shade = 0f },
        new Stretch { name = "Bare dirt", from = 60f, width = 2.7f, soil = Soil.Sand, trees = 0.35f, green = 0.4f, shade = 0.15f },
        new Stretch { name = "Dark trees", from = 85f, width = 1.1f, soil = Soil.Overgrown, trees = 1f, green = 0.95f, shade = 1f },
        new Stretch { name = "Bend", from = 156f, width = 1.5f, soil = Soil.Sand, trees = 0.65f, green = 0.8f, shade = 0.55f },
        new Stretch { name = "Climb", from = 178f, width = 1.15f, soil = Soil.Pale, trees = 0.6f, green = 0.4f, shade = 0.5f },
        new Stretch { name = "Last trees", from = 222f, width = 1.05f, soil = Soil.Overgrown, trees = 0.9f, green = 0.6f, shade = 0.8f },
    };

    [Header("Height")]
    [Tooltip("The trail is about level up to here, in meters from the start at scale 1.")]
    public float climbFrom = 85f;
    [Tooltip("Meters that the end is higher than the start.")]
    public float climb = 12f;
    [Tooltip("Meters. Dips in the trail, and bumps beside it.")]
    public float dips = 0.3f, bumps = 0.45f;
    [Tooltip("Meters. Low steps of rock and roots in the climb.")]
    [Range(0f, 0.3f)] public float steps = 0.14f;

    [Header("Edges")]
    [Tooltip("Meters from the edge of the path to the invisible wall, which stands in thorns, cacti and rocks.")]
    public float border = 1.5f;
    [Tooltip("The same around the open place.")]
    public float borderAtOpenPlace = 1.9f;
    [Tooltip("Meters of plants on each side. The land ends right behind them.")]
    public float plantDepth = 6.5f;

    [Header("Plants")]
    [Range(0.2f, 2f)] public float trees = 1f;
    [Range(0.2f, 2f)] public float deadTrees = 1f, shrubs = 1f, cacti = 1f, grass = 1f;
    [Tooltip("Where the trade wind blows to, in degrees: 0 = north, 90 = east. The divi-divi trees lean that way.")]
    public float windTo = 235f;

    public enum Soil { Pale, Sand, Overgrown }

    [Serializable]
    public class Stretch
    {
        public string name;
        public float from, width;
        public Soil soil;
        [Range(0f, 1f), Tooltip("Trees that lean over the path.")] public float trees;
        [Range(0f, 1f), Tooltip("0 = dry and brown, 1 = green.")] public float green;
        [Range(0f, 1f), Tooltip("How dark, hazy and quiet it is.")] public float shade;
    }
}
