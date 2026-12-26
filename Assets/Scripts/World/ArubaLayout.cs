using System;
using UnityEngine;

// Everything about the parking lot in Aruba that can be changed: where things are, how big and how high.
// All places are in meters from the middle of the lot: x = east, y = north. They were measured
// from the satellite picture of the real place. Heights are a guess, because a picture from above doesn't show them.
//
// After a change: open ArubaStartScene and run Trailhead > Aruba > Build Parking Lot.
public class ArubaLayout : ScriptableObject
{
    [Tooltip("Another number gives other plants and bumps. The roads, the lot and the trail stay.")]
    public int seed = 2026;

    [Header("Roads")]
    [Tooltip("The middle of the main road along the lot. Both ends bend away behind the plants.")]
    public Vector2[] mainRoad =
    {
        new Vector2(-39.5f, -36f), new Vector2(-43.6f, -30f), new Vector2(-45.5f, -23f), new Vector2(-44f, -17.5f), new Vector2(-40.5f, -12.4f), new Vector2(-34f, -9.6f), new Vector2(-21.5f, -9.1f),
        new Vector2(-3.3f, -10f), new Vector2(11.3f, -11.3f), new Vector2(20.5f, -13.4f), new Vector2(26.3f, -17.6f), new Vector2(27.6f, -22.5f), new Vector2(25.5f, -26.5f), new Vector2(20.5f, -30.5f), new Vector2(13.5f, -32.5f),
    };
    public float mainRoadWidth = 5.8f;
    [Tooltip("The middle of the side road, from the main road to the north.")]
    public Vector2[] sideRoad =
    {
        new Vector2(-35.5f, -8f), new Vector2(-34f, -3f), new Vector2(-31f, 2.5f), new Vector2(-26.5f, 10f), new Vector2(-25.4f, 16f), new Vector2(-28.5f, 21.5f), new Vector2(-33.5f, 24.5f), new Vector2(-40f, 25.5f), new Vector2(-46.5f, 23f),
    };
    public float sideRoadWidth = 4.8f;
    [Tooltip("The wide mouth of the side road.")]
    public Vector2[] junction =
    {
        new Vector2(-22.6f, 8f), new Vector2(-24.9f, 2.4f), new Vector2(-24.3f, -2.2f), new Vector2(-21.6f, -4.9f), new Vector2(-16.5f, -6.4f), new Vector2(-16.5f, -9f),
        new Vector2(-40f, -11.6f), new Vector2(-39.4f, -7.4f), new Vector2(-37.6f, -3.2f), new Vector2(-34.8f, 1.9f), new Vector2(-29f, 9f),
    };
    [Tooltip("Where the player doesn't want to go on along a road: thick terrain closes in from both sides, and a Thought Border stands across it. West, east and north.")]
    public Vector2[] roadEnds = { new Vector2(-42.4f, -14.9f), new Vector2(23.2f, -15.2f), new Vector2(-25.8f, 13f) };
    [Tooltip("The painted orange curbs on the corners.")]
    public Line[] orangeCurbs =
    {
        new Line { points = new[] { new Vector2(-22.3f, 7.6f), new Vector2(-24.7f, 4.4f), new Vector2(-25.4f, 1f), new Vector2(-24.6f, -2f), new Vector2(-22.2f, -4.5f), new Vector2(-17.2f, -6f) }, width = 1.7f },
        new Line { points = new[] { new Vector2(-39.9f, -7f), new Vector2(-38f, -3.2f), new Vector2(-36.2f, -0.2f), new Vector2(-34.4f, 2.8f) }, width = 1.4f },
    };
    public float curbHeight = 0.09f;

    [Header("The lot")]
    public Vector2[] lot =
    {
        new Vector2(-20.6f, 13.6f), new Vector2(-15.5f, 11f), new Vector2(-10.6f, 11.8f), new Vector2(-5.2f, 11.4f), new Vector2(0.3f, 8.3f), new Vector2(5.2f, 4.6f),
        new Vector2(7f, -1f), new Vector2(11f, -3f), new Vector2(17f, -3.9f), new Vector2(19.6f, -5f), new Vector2(18.8f, -7.6f), new Vector2(15.5f, -9.1f), new Vector2(11.5f, -8.6f),
        new Vector2(-17f, -6.4f), new Vector2(-22.4f, -4.4f), new Vector2(-24.8f, -1.8f), new Vector2(-25.4f, 1.2f), new Vector2(-24.4f, 5f), new Vector2(-22f, 8.6f),
    };
    [Tooltip("Pale gravel along the main road, in meters from the edge of the asphalt.")]
    public float gravelWidth = 2.2f;
    [Tooltip("The blue jeep, and where its nose points: 0 = north, 90 = east. The backpack, the stick and the knife are on it.")]
    public Vector2 jeep = new Vector2(3.6f, -0.9f);
    public float jeepTurn = 66f;
    [Tooltip("Where the jeep drove in from the road. Its tracks end at its wheels.")]
    public Vector2[] jeepTracks = { new Vector2(-16.5f, -7.6f), new Vector2(-11.5f, -5.6f), new Vector2(-6f, -4.1f), new Vector2(-1.5f, -2.9f) };
    [Tooltip("Where a new hike begins, and the point that the player looks at.")]
    public Vector2 start = new Vector2(-1.4f, -4.2f), startLooksAt = new Vector2(20f, -4.9f);

    [Header("The trail")]
    [Tooltip("The path stops after Trail Length. Add points here to continue it later.")]
    public Vector2[] trail = { new Vector2(16.5f, -6f), new Vector2(21.5f, -5.7f), new Vector2(26f, -4.7f), new Vector2(29.6f, -2f), new Vector2(31.8f, 2f), new Vector2(33f, 7f) };
    public float trailWidth = 2.1f;
    [Tooltip("Meters. The path swings this far to both sides.")]
    [Range(0f, 2f)] public float trailCurves = 0.9f;
    [Tooltip("Meters. The dead end is here. Make it longer to continue the trail.")]
    public float trailLength = 18f;

    [Header("Where the trail begins")]
    [Tooltip("The big tree that leans over the path, and where it leans to: 0 = north, 90 = east. Its model is ArubaBigTree.prefab.")]
    public Vector2 bigTree = new Vector2(20.9f, -8.35f);
    public float bigTreeLeans = -8f, bigTreeSize = 1f;
    [Tooltip("The sign with HIXZ Trail, and where someone reading it looks: 90 = east.")]
    public Vector2 trailSign = new Vector2(18.2f, -3.75f);
    public float trailSignTurn = 82f;

    [Header("Edges")]
    [Tooltip("Meters that the player can walk into the bushes, until a bank with thorns, cacti and rocks: across the road, around the lot, and beside the trail.")]
    public float scrubAcrossRoad = 7f;
    public float scrubAroundLot = 5f, scrubBesideTrail = 2.2f;
    [Tooltip("The same at the end of the trail, where the bushes close in.")]
    public float intoPlants = 0.7f;
    [Tooltip("Meters. How high the bank is.")]
    public float bankHeight = 1.3f;
    [Tooltip("Meters of plants around the lot, the trail and the roads. The land ends a little behind them.")]
    public float plantDepth = 11f;

    [Header("Ground")]
    [Tooltip("Meters. Gentle bumps.")]
    public float bumps = 0.32f;
    [Tooltip("Meters that the land is higher at the end of the trail, and behind the plants.")]
    public float riseAlongTrail = 0.9f, riseBehindPlants = 2.2f;

    [Header("Plants")]
    [Range(0.2f, 2f)] public float trees = 1f;
    [Range(0.2f, 2f)] public float shrubs = 1f, pricklyPears = 1f;

    [Header("Grass (here and on the spooky trail)")]
    [Tooltip("How much grass.")]
    [Range(0f, 2f)] public float dryGrass = 1f;
    [Tooltip("Dried by the sun, half dry, and fresh. Every tuft is one of these or something in between.")]
    public Color grassStraw = new Color(0.78f, 0.69f, 0.4f), grassOlive = new Color(0.55f, 0.56f, 0.29f), grassGreen = new Color(0.39f, 0.53f, 0.25f);

    [Header("Wind")]
    [Tooltip("Where the trade wind blows to, in degrees: 0 = north, 90 = east. The divi-divi trees lean that way.")]
    public float windTo = 235f;

    [Header("Colors")]
    [Tooltip("In the order of the Paint list in ArubaLayout.cs.")]
    public Color[] colors = DefaultColors();

    [Serializable] public class Line { public Vector2[] points; public float width; }

    public enum Paint
    {
        Asphalt, AsphaltLight, AsphaltDark, RoadLine, Orange, OrangeWorn,
        Sand, SandLight, SandDark, Track, Gravel, GravelDark, TrailLight, Trail, TrailEdge, Floor, FloorRed, FloorPale, FloorLitter,
        Bark, BarkGrey, BarkDark, BarkPale,
        KwihiLight, Kwihi, KwihiDark, DiviLight, Divi, DiviDark, LeafLight, Leaf, LeafDark, ShrubLight, Shrub, ShrubDark,
        CactusLight, Cactus, CactusDark, PadLight, Pad, PadDark, PadYellow, Fruit, Flower, MelonCap, AloeLight, Aloe, AloeTip,
        DryGrass, RockLight, Rock, RockDark,
        CarGreen, CarGreenDust, CarLight, CarLightDust, CarRed, CarRedDust, Glass, Tire, Hub, Bumper, Headlight, Taillight, Plate,
        PathPale, PathPaleLight, Dirt, DirtLight, DirtDark, Litter, LitterDark, Moss, GloomLight, Gloom, GloomDark,
        ShocoBack, ShocoSpot, ShocoFace, ShocoEye, ShocoPupil, Beak, ShocoLeg, LizardBlue, LizardBack, LizardSpot, LizardBrown, DoveBack, DoveBreast, DoveHead, DoveSpot, DoveBeak, DoveLeg, Burrow,
        TreeLight, TreeLeaf, TreeDark, SignWood, SignDark, SignText, Sea,
    }

    // A paint that was added later gets its usual color.
    public Color[] CompleteColors()
    {
        Color[] all = DefaultColors();
        if (colors.Length < all.Length)
        {
            Array.Copy(colors, all, colors.Length);
            colors = all;
        }
        return colors;
    }

    public static Color[] DefaultColors()
    {
        Color[] c = new Color[Enum.GetValues(typeof(Paint)).Length];
        void Set(Paint paint, string hex) { ColorUtility.TryParseHtmlString("#" + hex, out c[(int)paint]); }
        Set(Paint.Asphalt, "77757A"); Set(Paint.AsphaltLight, "828085"); Set(Paint.AsphaltDark, "6C6A70"); Set(Paint.RoadLine, "CFCCC4"); Set(Paint.Orange, "DD6A45"); Set(Paint.OrangeWorn, "D58362");
        Set(Paint.Sand, "C2AC82"); Set(Paint.SandLight, "CCB891"); Set(Paint.SandDark, "B59E74"); Set(Paint.Track, "B8A278"); Set(Paint.Gravel, "C4BBA9"); Set(Paint.GravelDark, "B4AA97");
        Set(Paint.TrailLight, "C79F78"); Set(Paint.Trail, "B58C67"); Set(Paint.TrailEdge, "9A7253"); Set(Paint.Floor, "9A7C58"); Set(Paint.FloorRed, "91684A"); Set(Paint.FloorPale, "B79C73"); Set(Paint.FloorLitter, "7F6A4C");
        Set(Paint.Bark, "6F5B4B"); Set(Paint.BarkGrey, "8D8072"); Set(Paint.BarkDark, "54443A"); Set(Paint.BarkPale, "A99C8B");
        Set(Paint.KwihiLight, "929C54"); Set(Paint.Kwihi, "788547"); Set(Paint.KwihiDark, "5C6A3A"); Set(Paint.DiviLight, "8E9C54"); Set(Paint.Divi, "6D8044"); Set(Paint.DiviDark, "4E6036");
        Set(Paint.LeafLight, "6C8A45"); Set(Paint.Leaf, "4B6B38"); Set(Paint.LeafDark, "344F2D"); Set(Paint.ShrubLight, "A5A06A"); Set(Paint.Shrub, "87854F"); Set(Paint.ShrubDark, "66673D");
        Set(Paint.CactusLight, "7FA06A"); Set(Paint.Cactus, "5E8054"); Set(Paint.CactusDark, "416043"); Set(Paint.PadLight, "8FB05A"); Set(Paint.Pad, "6E9549"); Set(Paint.PadDark, "527A3F"); Set(Paint.PadYellow, "A9A654");
        Set(Paint.Fruit, "A8324A"); Set(Paint.Flower, "F0D23C"); Set(Paint.MelonCap, "C2503C"); Set(Paint.AloeLight, "9DB37C"); Set(Paint.Aloe, "7B9866"); Set(Paint.AloeTip, "B58A5A");
        Set(Paint.DryGrass, "CDB56B"); Set(Paint.RockLight, "B9A58D"); Set(Paint.Rock, "9C8973"); Set(Paint.RockDark, "7D6D5C");
        Set(Paint.CarGreen, "26332D"); Set(Paint.CarGreenDust, "57564A"); Set(Paint.CarLight, "CFD2C6"); Set(Paint.CarLightDust, "BDB297"); Set(Paint.CarRed, "7C2427"); Set(Paint.CarRedDust, "845243");
        Set(Paint.Glass, "1F262C"); Set(Paint.Tire, "24221F"); Set(Paint.Hub, "8F8E8A"); Set(Paint.Bumper, "34332F"); Set(Paint.Headlight, "E9E4CF"); Set(Paint.Taillight, "9C2320"); Set(Paint.Plate, "D9C77A");
        Set(Paint.PathPale, "C3AE8E"); Set(Paint.PathPaleLight, "D0BD9F"); Set(Paint.Dirt, "BE8D61"); Set(Paint.DirtLight, "CC9F73"); Set(Paint.DirtDark, "A77850");
        Set(Paint.Litter, "6F5C40"); Set(Paint.LitterDark, "57492F"); Set(Paint.Moss, "5E6A38"); Set(Paint.GloomLight, "5D7340"); Set(Paint.Gloom, "42582F"); Set(Paint.GloomDark, "2D4026");
        Set(Paint.ShocoBack, "86694A"); Set(Paint.ShocoSpot, "E3D7BD"); Set(Paint.ShocoFace, "F1EADB"); Set(Paint.ShocoEye, "FFC815"); Set(Paint.ShocoPupil, "15120F"); Set(Paint.Beak, "B9A860"); Set(Paint.ShocoLeg, "CDBB95");
        Set(Paint.LizardBlue, "2FA7A0"); Set(Paint.LizardBack, "6F7A54"); Set(Paint.LizardSpot, "A7E3EC"); Set(Paint.LizardBrown, "8A6E4C");
        Set(Paint.DoveBack, "9C8B7C"); Set(Paint.DoveBreast, "C59C92"); Set(Paint.DoveHead, "A9B4C1"); Set(Paint.DoveSpot, "3E3340"); Set(Paint.DoveBeak, "CF5B48"); Set(Paint.DoveLeg, "DB8E8A"); Set(Paint.Burrow, "1D130C");
        Set(Paint.TreeLight, "9AC552"); Set(Paint.TreeLeaf, "6FA43F"); Set(Paint.TreeDark, "44702F"); Set(Paint.SignWood, "9A7A57"); Set(Paint.SignDark, "5E4938"); Set(Paint.SignText, "F3E8CC"); Set(Paint.Sea, "5F9AA6");
        return c;
    }
}
