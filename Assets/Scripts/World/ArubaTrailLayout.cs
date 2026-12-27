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
    [Tooltip("From the bushes to the fallen tree. What comes after it is under The Climb.")]
    public Vector2[] route =
    {
        new Vector2(0f, 0f), new Vector2(3.1f, -2.2f), new Vector2(5.2f, -6.9f), new Vector2(6.5f, -12.5f), new Vector2(7.9f, -18.1f), new Vector2(8.5f, -23.8f), new Vector2(10.6f, -27.5f),
        new Vector2(14.4f, -29f), new Vector2(18.8f, -28.5f), new Vector2(24.4f, -27.5f), new Vector2(29.4f, -26.5f), new Vector2(32.8f, -22.5f), new Vector2(35.6f, -17.8f), new Vector2(38.1f, -13.5f),
        new Vector2(41f, -9.4f), new Vector2(45.6f, -6.5f), new Vector2(50.5f, 1.6f), new Vector2(54.8f, 9.1f), new Vector2(59.8f, 15.5f), new Vector2(66.3f, 25.8f), new Vector2(71.5f, 33.2f),
        new Vector2(74.6f, 40.6f), new Vector2(75.6f, 48.7f), new Vector2(75.7f, 55f), new Vector2(77.8f, 61.7f), new Vector2(83.9f, 65.8f), new Vector2(90f, 67.7f), new Vector2(98.5f, 72.6f),
        new Vector2(107f, 77.5f), new Vector2(113.5f, 80.4f), new Vector2(122.7f, 86f), new Vector2(134.4f, 91.3f), new Vector2(144.6f, 95.7f), new Vector2(159.1f, 99.5f),
    };
    [Tooltip("Meters. Small extra bends.")]
    [Range(0f, 1.5f)] public float wiggle = 0.4f;
    [Tooltip("Meters. How far the big S-curves on the straight parts swing to both sides.")]
    [Range(0f, 3f)] public float curves = 2.3f;
    [Tooltip("Meters from one S-curve to the next.")]
    [Range(12f, 50f)] public float curveLength = 25f;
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
    public Stretch[] stretches = DefaultStretches();

    [Tooltip("Places where the plants step back on one side.")]
    public Pocket[] pockets = DefaultPockets();

    [Header("Animals")]
    [Tooltip("Meters from the start: the burrow of the shocos, and the lonely shoco up in a dead tree. Side: 1 = left, -1 = right.")]
    public float burrowAt = 74f;
    public float burrowSide = 1f, treeShocoAt = 199f, treeShocoSide = -1f;

    [Header("Height")]
    [Tooltip("The trail is about level up to here, in meters from the start at scale 1.")]
    public float climbFrom = 85f;
    [Tooltip("Meters that the end is higher than the start.")]
    public float climb = 12f;
    [Tooltip("Meters. Dips in the trail, and bumps beside it.")]
    public float dips = 0.3f, bumps = 0.45f;
    [Tooltip("Meters. Low steps of rock and roots in the climb.")]
    [Range(0f, 0.3f)] public float steps = 0.14f;
    [Tooltip("Degrees that the path leans to one side at most.")]
    [Range(0f, 15f)] public float tilt = 9f;
    [Tooltip("Meters. Humps in the path, and gullies that the rain washed out across it.")]
    public float humps = 0.13f, gullies = 0.12f;

    [Header("Edges")]
    [Tooltip("How far the plants stand from the path is set per stretch. This makes all of it wider or narrower.")]
    [Range(0.3f, 2f)] public float room = 1f;
    [Tooltip("Meters around the open place.")]
    public float borderAtOpenPlace = 2.2f;
    [Tooltip("Meters of plants behind the invisible wall. The land ends right behind them.")]
    public float plantDepth = 5.2f;

    [Header("Plants")]
    [Range(0.2f, 2f)] public float trees = 1f;
    [Range(0.2f, 2f)] public float deadTrees = 1f, shrubs = 1f, cacti = 1f, grass = 1f;
    [Tooltip("Where the trade wind blows to, in degrees: 0 = north, 90 = east. The divi-divi trees lean that way.")]
    public float windTo = 235f;

    [Header("The climb, behind the fallen tree")]
    [Tooltip("Goes on from the last point of Route. The last point here is where the player stops for now, just below the top. Add points to go on.")]
    public Vector2[] climbRoute =
    {
        new Vector2(160.8f, 101.6f), new Vector2(162.9f, 105.6f), new Vector2(167.1f, 108.5f), new Vector2(171.5f, 111.8f), new Vector2(164.7f, 113f), new Vector2(157f, 113.9f), new Vector2(154.1f, 119.2f),
        new Vector2(153.8f, 125.1f), new Vector2(155.5f, 132.5f), new Vector2(156.4f, 138.1f), new Vector2(159.4f, 142.9f), new Vector2(163.2f, 147.6f), new Vector2(162.6f, 153.2f), new Vector2(161.2f, 160.6f),
        new Vector2(160.9f, 169.5f), new Vector2(160.3f, 178.4f), new Vector2(159.7f, 187.3f), new Vector2(160.3f, 193.2f), new Vector2(162.1f, 197.7f), new Vector2(161.2f, 202.7f), new Vector2(163.8f, 208.6f),
        new Vector2(164.7f, 216.9f), new Vector2(165.3f, 224.3f), new Vector2(167.1f, 233.2f), new Vector2(168f, 241.2f), new Vector2(168.3f, 250.9f), new Vector2(169.5f, 259.8f), new Vector2(170.6f, 266.6f),
    };
    [Tooltip("Meters. How far the S-curves swing on the climb.")]
    [Range(0f, 3f)] public float climbCurves = 1.9f;
    [Tooltip("How steep it is, in degrees. Each begins at a distance from the fallen tree, in meters at scale 1.")]
    public Pitch[] pitches = DefaultPitches();
    [Tooltip("1.2 = the whole climb 20% steeper and higher.")]
    [Range(0.3f, 1.4f)] public float steepness = 0.92f;
    [Tooltip("Meters. The ledges of rock and the roots on the climb.")]
    [Range(0f, 0.2f)] public float climbSteps = 0.11f;
    [Tooltip("Meters. How high the banks beside the path are: at the low places, and at the high ones. They keep the big view for the top.")]
    public Vector2 banks = new Vector2(2.4f, 4.8f);
    [Tooltip("Meters that the path seems to go on behind the last point.")]
    public float overTheTop = 9f;
    [Tooltip("Begin at a distance from the fallen tree.")]
    public Stretch[] climbStretches = DefaultClimbStretches();
    public Pocket[] climbPockets = DefaultClimbPockets();
    [Tooltip("Gaps in the bushes where an open slope begins. There the player stops by themselves and thinks this.")]
    public Opening[] openings = { new Opening { at = 81f, side = 1f }, new Opening { at = 120f, side = -1f }, new Opening { at = 157f, side = 1f } };
    public string openingText = "Better stay on the trail.", endText = "Almost at the top...";
    [Tooltip("Bushes on the slopes and in the valley around it.")]
    [Range(0f, 2f)] public float scrub = 1f;

    public enum Soil { Pale, Sand, Overgrown }

    [Serializable]
    public class Pitch
    {
        public float from, degrees;
    }

    [Serializable]
    public class Opening
    {
        public float at;
        [Tooltip("1 = left, -1 = right.")] public float side;
    }

    [Serializable]
    public class Stretch
    {
        public string name;
        public float from;
        [Tooltip("Meters. The path itself gets wider and narrower around this.")] public float width;
        [Tooltip("Meters from the path to the plants: at the tight spots, and at the wide ones.")] public float near, far;
        public Soil soil;
        [Range(0f, 1f), Tooltip("Trees that lean over the path and stand beside it.")] public float trees;
        [Range(0f, 1f)] public float cacti, rocks, shrubs;
        [Range(0f, 1.5f)] public float grass;
        [Range(0f, 1f), Tooltip("0 = dry and brown, 1 = green.")] public float green;
        [Range(0f, 1f), Tooltip("How dark, hazy and quiet it is.")] public float shade;
    }

    [Serializable]
    public class Pocket
    {
        public string name;
        public float at;
        [Tooltip("1 = left, -1 = right.")] public float side;
        [Tooltip("Meters from the path to the plants, and meters along the path.")] public float room, length;
    }

    public static Stretch[] DefaultStretches() => new[]
    {
        new Stretch { name = "Dry grass", from = 0f, width = 1.75f, near = 0.9f, far = 4f, soil = Soil.Pale, trees = 0.12f, cacti = 0.2f, rocks = 0.1f, shrubs = 0.9f, grass = 1.4f, green = 0.35f, shade = 0f },
        new Stretch { name = "Open place", from = 36f, width = 2.3f, near = 1f, far = 4.5f, soil = Soil.Sand, trees = 0.25f, cacti = 0.35f, rocks = 0.2f, shrubs = 0.5f, grass = 0.6f, green = 0.5f, shade = 0f },
        new Stretch { name = "Cactus field", from = 58f, width = 2.5f, near = 2.2f, far = 7.5f, soil = Soil.Sand, trees = 0f, cacti = 1f, rocks = 0.45f, shrubs = 0.2f, grass = 0.25f, green = 0.1f, shade = 0f },
        new Stretch { name = "Kwihi trees", from = 87f, width = 1.75f, near = 0.6f, far = 3.6f, soil = Soil.Pale, trees = 0.75f, cacti = 0.05f, rocks = 0.1f, shrubs = 0.7f, grass = 0.9f, green = 0.8f, shade = 0.4f },
        new Stretch { name = "Dark trees", from = 104f, width = 1.3f, near = 0.5f, far = 1.7f, soil = Soil.Overgrown, trees = 1f, cacti = 0f, rocks = 0.1f, shrubs = 1f, grass = 0.7f, green = 1f, shade = 1f },
        new Stretch { name = "Rocks", from = 149f, width = 2.2f, near = 1f, far = 6f, soil = Soil.Sand, trees = 0.1f, cacti = 0.3f, rocks = 1f, shrubs = 0.35f, grass = 0.4f, green = 0.4f, shade = 0.1f },
        new Stretch { name = "Divi-divi climb", from = 172f, width = 1.55f, near = 0.6f, far = 3.5f, soil = Soil.Pale, trees = 0.65f, cacti = 0.1f, rocks = 0.3f, shrubs = 0.7f, grass = 1.1f, green = 0.55f, shade = 0.35f },
        new Stretch { name = "Cactus view", from = 191f, width = 1.95f, near = 1.8f, far = 7f, soil = Soil.Pale, trees = 0f, cacti = 0.85f, rocks = 0.6f, shrubs = 0.25f, grass = 0.5f, green = 0.15f, shade = 0f },
        new Stretch { name = "Shrubs", from = 211f, width = 1.6f, near = 0.7f, far = 3.4f, soil = Soil.Sand, trees = 0.25f, cacti = 0.15f, rocks = 0.2f, shrubs = 1f, grass = 1.2f, green = 0.45f, shade = 0.1f },
        new Stretch { name = "Last trees", from = 228f, width = 1.3f, near = 0.5f, far = 1.5f, soil = Soil.Overgrown, trees = 0.95f, cacti = 0f, rocks = 0.1f, shrubs = 1f, grass = 0.6f, green = 0.8f, shade = 0.85f },
    };

    public static Pitch[] DefaultPitches()
    {
        (float from, float degrees)[] all = { (0f, 3f), (14f, 5f), (30f, 9f), (42f, 20f), (54f, 5f), (62f, 22f), (76f, 4f), (84f, 17f), (99f, 24f), (112f, 4f), (123f, 21f), (138f, 11f), (144f, 24f), (154f, 4f), (162f, 19f), (176f, 9f), (188f, 13f) };
        return Array.ConvertAll(all, p => new Pitch { from = p.from, degrees = p.degrees });
    }

    public static Stretch[] DefaultClimbStretches() => new[]
    {
        new Stretch { name = "Through the thorns", from = 4f, width = 1.3f, near = 0.5f, far = 1.7f, soil = Soil.Overgrown, trees = 0.95f, cacti = 0f, rocks = 0.1f, shrubs = 1f, grass = 0.6f, green = 0.8f, shade = 0.7f },
        new Stretch { name = "Sandy bend", from = 12f, width = 2.3f, near = 0.7f, far = 2.8f, soil = Soil.Sand, trees = 0.6f, cacti = 0.1f, rocks = 0.15f, shrubs = 0.9f, grass = 0.8f, green = 0.6f, shade = 0.4f },
        new Stretch { name = "Green gully", from = 33f, width = 1.6f, near = 0.6f, far = 2.8f, soil = Soil.Pale, trees = 0.65f, cacti = 0.1f, rocks = 0.3f, shrubs = 0.85f, grass = 1f, green = 0.65f, shade = 0.28f },
        new Stretch { name = "First open sky", from = 62f, width = 1.7f, near = 1.2f, far = 4.5f, soil = Soil.Sand, trees = 0.4f, cacti = 0.3f, rocks = 0.45f, shrubs = 0.6f, grass = 1f, green = 0.45f, shade = 0.08f },
        new Stretch { name = "Stony slope", from = 92f, width = 1.6f, near = 1.6f, far = 6f, soil = Soil.Pale, trees = 0.25f, cacti = 0.45f, rocks = 0.7f, shrubs = 0.45f, grass = 0.9f, green = 0.3f, shade = 0f },
        new Stretch { name = "Sandy shoulder", from = 114f, width = 2.2f, near = 2f, far = 7f, soil = Soil.Sand, trees = 0.15f, cacti = 0.5f, rocks = 0.55f, shrubs = 0.4f, grass = 0.8f, green = 0.2f, shade = 0f },
        new Stretch { name = "Dry grass hill", from = 129f, width = 1.6f, near = 2f, far = 7.5f, soil = Soil.Pale, trees = 0.08f, cacti = 0.35f, rocks = 0.6f, shrubs = 0.3f, grass = 1.4f, green = 0.12f, shade = 0f },
        new Stretch { name = "Orange sand", from = 151f, width = 2f, near = 2f, far = 7f, soil = Soil.Sand, trees = 0.04f, cacti = 0.55f, rocks = 0.75f, shrubs = 0.25f, grass = 0.7f, green = 0.1f, shade = 0f },
        new Stretch { name = "Below the top", from = 167f, width = 1.7f, near = 1.8f, far = 6.5f, soil = Soil.Pale, trees = 0f, cacti = 0.3f, rocks = 1f, shrubs = 0.25f, grass = 1.1f, green = 0.05f, shade = 0f },
    };

    public static Pocket[] DefaultClimbPockets() => new[]
    {
        new Pocket { name = "In the bend", at = 24f, side = -1f, room = 4.5f, length = 9f },
        new Pocket { name = "First rest", at = 80f, side = 1f, room = 7f, length = 11f },
        new Pocket { name = "Shoulder", at = 119f, side = -1f, room = 8f, length = 13f },
        new Pocket { name = "Shoulder, other side", at = 116f, side = 1f, room = 6.5f, length = 10f },
        new Pocket { name = "Last rest", at = 157f, side = 1f, room = 8f, length = 12f },
    };

    public static Pocket[] DefaultPockets() => new[]
    {
        new Pocket { name = "First look around", at = 14f, side = -1f, room = 6f, length = 9f },
        new Pocket { name = "The burrow", at = 74f, side = 1f, room = 8.2f, length = 13f },
        new Pocket { name = "Under the kwihi", at = 95f, side = -1f, room = 5.5f, length = 8f },
        new Pocket { name = "Between the rocks", at = 160f, side = 1f, room = 7f, length = 11f },
        new Pocket { name = "The view", at = 199f, side = -1f, room = 7.5f, length = 13f },
        new Pocket { name = "Last open spot", at = 219f, side = 1f, room = 5f, length = 8f },
    };
}
