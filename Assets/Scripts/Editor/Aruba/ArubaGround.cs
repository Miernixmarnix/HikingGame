using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paint = ArubaLayout.Paint;

// The land of the parking lot: which place is road, sand, trail or scrub, how high it is there, and the
// ground model itself. The triangles follow the edges of the roads and the trail exactly.
internal class ArubaGround
{
    internal enum Kind { Road, Sand, Trail, Gravel, Scrub }

    internal static readonly Rect Land = new Rect(-68f, -50f, 122f, 98f);

    internal readonly Vector2[] mainRoad, sideRoad, trail, leftTrack, rightTrack;
    private readonly ArubaLayout plan;
    private readonly float shift; // of the bumps
    private readonly float[] trailAlong;
    private readonly Vector2[] openMain, openSide; // the parts of the roads where the player can walk
    internal readonly (Vector2 at, Vector2 onward)[] ends;

    internal ArubaGround(ArubaLayout plan)
    {
        this.plan = plan;
        shift = plan.seed % 97 * 3.7f;
        mainRoad = Smooth(plan.mainRoad, 1.5f);
        sideRoad = Smooth(plan.sideRoad, 1.5f);
        trail = Shorten(Smooth(plan.trail, 0.5f), plan.trailLength);
        // It swings to both sides. Its two ends stay.
        trail = trail.Select((p, i) =>
        {
            Vector2 d = Direction(trail, i);
            float t = i / (trail.Length - 1f);
            return p + new Vector2(-d.y, d.x) * (plan.trailCurves * Mathf.Sin(t * Mathf.PI * 3f) * Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) * 5f));
        }).ToArray();
        // The wheels of the jeep, up to where it stands.
        Vector2 nose = new Vector2(Mathf.Sin(plan.jeepTurn * Mathf.Deg2Rad), Mathf.Cos(plan.jeepTurn * Mathf.Deg2Rad));
        Vector2[] drove = Smooth(plan.jeepTracks.Append(plan.jeep - nose * 2.6f).Append(plan.jeep + nose * 1.2f).ToArray(), 0.2f);
        Vector2[] Wheel(float aside) => drove.Select((p, i) => { Vector2 d = Direction(drove, i); return p + new Vector2(-d.y, d.x) * aside; }).ToArray();
        leftTrack = Wheel(ArubaJeep.HalfTrack);
        rightTrack = Wheel(-ArubaJeep.HalfTrack);
        ends = plan.roadEnds.Select(end =>
        {
            bool main = DistanceTo(mainRoad, end, out int i) < DistanceTo(sideRoad, end, out int k);
            Vector2[] road = main ? mainRoad : sideRoad;
            // Away from the lot.
            Vector2 at = road[main ? i : k], onward = Direction(road, main ? i : k);
            return (at, main && end.x < plan.jeep.x ? -onward : onward);
        }).ToArray();
        int[] onMain = ends.Where(e => mainRoad.Contains(e.at)).Select(e => Array.IndexOf(mainRoad, e.at)).ToArray(), onSide = ends.Where(e => !mainRoad.Contains(e.at)).Select(e => Array.IndexOf(sideRoad, e.at)).ToArray();
        openMain = mainRoad.Where((p, i) => i >= onMain.Min() && i <= onMain.Max()).ToArray();
        openSide = sideRoad.Where((p, i) => i <= onSide.Max()).ToArray();
        trailAlong = new float[trail.Length];
        for (int i = 1; i < trail.Length; i++) trailAlong[i] = trailAlong[i - 1] + Vector2.Distance(trail[i], trail[i - 1]);
    }

    // ---- Lines ----

    internal static Vector2[] Smooth(Vector2[] points, float step)
    {
        List<Vector2> smooth = new List<Vector2>();
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector2 a = points[Mathf.Max(i - 1, 0)], b = points[i], c = points[i + 1], d = points[Mathf.Min(i + 2, points.Length - 1)];
            int parts = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(b, c) / step));
            for (int k = 0; k < parts; k++)
            {
                float t = k / (float)parts, t2 = t * t, t3 = t2 * t;
                smooth.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3));
            }
        }
        smooth.Add(points[points.Length - 1]);
        return smooth.ToArray();
    }

    private static Vector2[] Shorten(Vector2[] line, float length)
    {
        List<Vector2> part = new List<Vector2> { line[0] };
        for (int i = 1; i < line.Length && length > 0f; i++)
        {
            float step = Vector2.Distance(line[i], line[i - 1]);
            part.Add(Vector2.Lerp(line[i - 1], line[i], Mathf.Min(1f, length / step)));
            length -= step;
        }
        return part.ToArray();
    }

    internal static Vector2 Direction(Vector2[] line, int i) => (line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;

    internal static float DistanceTo(Vector2[] line, Vector2 p, out int nearest)
    {
        float best = float.MaxValue;
        nearest = 0;
        for (int i = 1; i < line.Length; i++)
        {
            Vector2 a = line[i - 1], ab = line[i] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f)), away = (p - a - ab * t).sqrMagnitude;
            if (away >= best) continue;
            best = away;
            nearest = t < 0.5f ? i - 1 : i;
        }
        return Mathf.Sqrt(best);
    }

    internal static float DistanceTo(Vector2[] line, Vector2 p) => DistanceTo(line, p, out _);

    // Negative inside.
    internal static float DistanceToArea(Vector2[] area, Vector2 p)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = area.Length - 1; i < area.Length; j = i++)
        {
            Vector2 a = area[j], b = area[i], ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            best = Mathf.Min(best, (p - a - ab * t).sqrMagnitude);
            if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside ? -Mathf.Sqrt(best) : Mathf.Sqrt(best);
    }

    // ---- What is where ----

    // From the edge of the asphalt. Negative on it.
    internal float FromRoads(Vector2 p) => Mathf.Min(DistanceTo(mainRoad, p) - plan.mainRoadWidth * 0.5f, DistanceTo(sideRoad, p) - plan.sideRoadWidth * 0.5f, DistanceToArea(plan.junction, p));

    internal float TrailWidth(int i)
    {
        float left = trailAlong[trail.Length - 1] - trailAlong[i], start = Mathf.Lerp(1.5f, 1f, Mathf.Clamp01(trailAlong[i] / 7f));
        return plan.trailWidth * start * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(left / 7f)) * (1f + 0.2f * Mathf.Sin(trailAlong[i] * 0.9f) * Mathf.Sin(trailAlong[i] * 0.37f) + 0.08f * Mathf.Sin(trailAlong[i] * 2.3f));
    }

    internal float FromTrail(Vector2 p)
    {
        float away = DistanceTo(trail, p, out int i);
        return away - TrailWidth(i) * 0.5f;
    }

    // From the lot and the trail, where the player can walk. Negative inside, and positive among the plants.
    internal float FromWalking(Vector2 p) => Mathf.Min(DistanceToArea(plan.lot, p), FromTrail(p));

    // From everything that has no plants on it.
    internal float FromOpen(Vector2 p) => Mathf.Min(FromWalking(p), FromRoads(p));

    // From the middle of the nearest track of the jeep.
    private float FromTracks(Vector2 p) => Mathf.Min(DistanceTo(leftTrack, p), DistanceTo(rightTrack, p));

    // How far inside sand, gravel or the trail. Negative on the asphalt and among the plants.
    private float OnBare(Vector2 p)
    {
        float road = FromRoads(p), verge = DistanceTo(mainRoad, p) - plan.mainRoadWidth * 0.5f < 3f ? 1.5f : 1.1f;
        return Mathf.Min(road, Mathf.Max(-FromWalking(p), verge - road));
    }

    internal Kind KindAt(Vector2 p)
    {
        float road = FromRoads(p);
        if (road < 0f) return Kind.Road;
        if (FromTrail(p) < 0f) return Kind.Trail;
        float main = DistanceTo(mainRoad, p) - plan.mainRoadWidth * 0.5f;
        if (DistanceToArea(plan.lot, p) < 0f) return main < plan.gravelWidth && p.x > -17f ? Kind.Gravel : Kind.Sand;
        return road < (main < 3f ? 1.5f : 1.1f) ? Kind.Gravel : Kind.Scrub;
    }

    internal float Height(Vector2 p)
    {
        float roads = Mathf.Max(FromRoads(p), 0f), lot = Mathf.Max(DistanceToArea(plan.lot, p), 0f);
        float Wave(float size, float offset) => Mathf.PerlinNoise((p.x + 300f + shift) / size + offset, (p.y + 300f) / size + offset) - 0.5f;
        float rough = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(lot / 6f)) * Mathf.SmoothStep(0f, 1f, roads / 5f);
        float height = (Wave(13f, 0f) * 1.7f + Wave(5f, 7f) * 0.55f) * plan.bumps * rough;

        // The trail follows the land, which rises a little to the east.
        float east = Mathf.Clamp01((p.x - plan.trail[0].x - 1f) / 14f);
        height += (Mathf.SmoothStep(0f, 1f, east) + 0.18f * Mathf.Sin(east * 9f) * Mathf.Min(1f, east * 4f)) * plan.riseAlongTrail * Mathf.SmoothStep(0f, 1f, roads / 7f);
        height += Mathf.SmoothStep(0f, 1f, (FromOpen(p) - 2.5f) / plan.plantDepth) * plan.riseBehindPlants * (0.8f + Wave(20f, 3f));
        // The very edge is a bank in the colors of leaves, so between the trunks there is never empty air.
        height += Mathf.SmoothStep(0f, 1f, (FromOpen(p) - plan.plantDepth) / 2f) * 2.4f;
        // The bank that ends the bushes, with the invisible wall in its slope.
        if (roads > 0f) height += Mathf.SmoothStep(0f, 1f, (Limit(p) + 0.7f) / 2.2f) * Mathf.SmoothStep(0f, 1f, (roads - 0.2f) / 1.3f) * Mathf.Clamp01(FromTrail(p) / 1.5f) * plan.bankHeight * (1f + 0.7f * Wave(4f, 31f));

        // Worn a little deeper than the land around it, and it leans to one side and then to the other.
        float trailEdge = FromTrail(p);
        if (trailEdge < 0.8f && roads > 0f)
        {
            float on = Mathf.SmoothStep(1f, 0f, (trailEdge + 0.5f) / 1.3f);
            DistanceTo(trail, p, out int i);
            Vector2 d = Direction(trail, i), to = p - trail[i];
            height += on * ((d.x * to.y - d.y * to.x) * 0.13f * Mathf.Sin(trailAlong[i] * 0.75f - 1f) * Mathf.Clamp01(trailAlong[i] / 3f) - 0.1f);
        }
        // Small dents and humps in the sand, loose sand along the asphalt, and the wheels of the jeep pressed into it.
        float sand = Mathf.SmoothStep(0f, 1f, (OnBare(p) + 0.2f) / 0.6f);
        if (sand > 0f)
        {
            height += sand * (0.045f * Wave(0.45f, 3f) + 0.05f * Wave(1.1f, 13f) + 0.09f * Wave(2.7f, 21f));
            if (roads > 0f) height += 0.03f * Mathf.Exp(-(roads - 0.5f) * (roads - 0.5f) / 0.08f) * (1f + 2f * Wave(1.7f, 5f));
            float track = FromTracks(p);
            height += sand * (track < 0.16f ? -0.035f : 0.02f * Mathf.SmoothStep(1f, 0f, (track - 0.16f) / 0.2f));
        }
        return height;
    }

    internal Vector3 At(Vector2 p, float above = 0f) => new Vector3(p.x, Height(p) + above, p.y);

    // ---- The ground model ----

    internal LandMesh Build()
    {
        System.Random random = new System.Random(plan.seed);
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
        Points points = new Points(Land);

        void Edges(Vector2[] line, Func<int, float> half, float uneven, float gap)
        {
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < line.Length; i++)
                {
                    Vector2 along = Direction(line, i), across = new Vector2(-along.y, along.x);
                    points.Add(line[i] + across * side * (half(i) + R(-uneven, uneven)), gap);
                }
            }
        }
        void Outline(Vector2[] area, float step, float uneven)
        {
            for (int i = 0, j = area.Length - 1; i < area.Length; j = i++)
            {
                int parts = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(area[j], area[i]) / step));
                for (int k = 0; k < parts; k++) points.Add(Vector2.Lerp(area[j], area[i], k / (float)parts) + new Vector2(R(-uneven, uneven), R(-uneven, uneven)), 0.5f);
            }
        }

        // The exact edges first, then everything between them. Points too close to an earlier one are left out.
        Edges(mainRoad, i => plan.mainRoadWidth * 0.5f, 0f, 0.6f);
        Edges(sideRoad, i => plan.sideRoadWidth * 0.5f, 0f, 0.6f);
        Outline(plan.junction, 1f, 0f);
        Edges(trail, TrailWidth2, 0f, 0.4f);
        foreach (int i in new[] { 0, trail.Length - 1 })
        {
            for (int k = 0; k < 7; k++) points.Add(trail[i] + new Vector2(Mathf.Cos(k * 0.9f), Mathf.Sin(k * 0.9f)) * TrailWidth(i) * 0.5f, 0.4f);
        }
        Outline(plan.lot, 1.2f, 0.15f);
        Edges(mainRoad, i => plan.mainRoadWidth * 0.5f + 1.5f, 0.2f, 0.9f);
        Edges(sideRoad, i => plan.sideRoadWidth * 0.5f + 1.1f, 0.2f, 0.9f);
        // Sand and gravel are soft, so their points are close together.
        for (float s = 0f; s < trailAlong[trail.Length - 1]; s += 0.27f)
        {
            int i = Mathf.Clamp(System.Array.FindIndex(trailAlong, a => a >= s), 0, trail.Length - 1);
            Vector2 d = Direction(trail, i);
            float edge = TrailWidth(i) * 0.5f + 0.4f;
            for (float a = -edge; a <= edge; a += 0.27f) points.Add(trail[i] + new Vector2(-d.y, d.x) * (a + R(-0.07f, 0.07f)) + d * R(-0.07f, 0.07f), 0.2f);
        }
        foreach (Vector2[] track in new[] { leftTrack, rightTrack })
        {
            for (int i = 0; i < track.Length; i++)
            {
                Vector2 d = Direction(track, i), across = new Vector2(-d.y, d.x);
                foreach (float a in new[] { -0.2f, -0.1f, 0f, 0.1f, 0.2f }) if (OnBare(track[i]) > 0f) points.Add(track[i] + across * a, 0.085f);
            }
        }
        for (int i = 0; i < 90000; i++)
        {
            Vector2 p = new Vector2(R(plan.lot.Min(q => q.x) - 8f, plan.lot.Max(q => q.x) + 2f), R(plan.lot.Min(q => q.y) - 3f, plan.lot.Max(q => q.y) + 1f));
            if (OnBare(p) > -0.35f && FromRoads(p) > 0.25f) points.Add(p, 0.33f);
        }
        for (int i = 0; i < 60000; i++)
        {
            Vector2 p = new Vector2(R(Land.xMin, Land.xMax), R(Land.yMin, Land.yMax));
            float away = FromOpen(p);
            if (away < plan.plantDepth + 5f) points.Add(p, away < 0f ? 1.25f : Mathf.Lerp(0.95f, 3f, (Limit(p) - 0.5f) / 5f));
        }

        Vector2[] places = points.All.ToArray();
        LandMesh ground = new LandMesh(places.Select(CornerAt).ToArray());
        foreach ((int a, int b, int c) in Triangulate(places))
        {
            Vector2 middle = (places[a] + places[b] + places[c]) / 3f;
            // Everything that touches the plants stays, so there are no holes in the edge.
            float away = Mathf.Min(FromOpen(places[a]), FromOpen(places[b]), FromOpen(places[c]));
            if (away > plan.plantDepth + 1.2f) continue;
            Kind kind = KindAt(middle);
            ground.Add(a, b, c, (int)kind, away, PaintAt(kind, middle, random));
        }
        ground.MakeNormals();
        return ground;
    }

    private LandMesh.Corner CornerAt(Vector2 p)
    {
        float inside = OnBare(p), trailEdge = FromTrail(p), road = FromRoads(p);
        LandMesh.Corner corner = new LandMesh.Corner { at = At(p) };
        corner.path = FromPassage(p) < 0.2f ? 0.6f : Mathf.Clamp01(inside > 0f || road < 0.6f ? 0.5f + inside / 0.8f : 0.5f + inside / 2f);
        // Where the player can walk between the bushes it is as fine as on the path.
        corner.path = Mathf.Max(corner.path, road < 0.6f ? 0f : 0.64f * Mathf.SmoothStep(1f, 0f, (Limit(p) - 1.6f) / 1.5f));
        // Between the plants it is stony here and there.
        float Patch(float size, float offset) => Mathf.Clamp01(0.5f + (Mathf.PerlinNoise((p.x + 700f + shift) / size + offset, (p.y + 700f) / size - offset) - 0.5f) * 1.9f);
        Color C(Paint paint) => plan.colors[(int)paint];
        Color sand = Color.Lerp(Color.Lerp(C(Paint.Sand), C(Paint.SandLight), Patch(3.1f, 1f)), C(Paint.Dirt), 0.45f * Patch(6f, 11f) * Patch(2.2f, 5f));
        Color path = Color.Lerp(Color.Lerp(C(Paint.Trail), C(Paint.TrailLight), Patch(2f, 2f)), C(Paint.PathPale), 0.5f * Patch(4f, 13f));
        sand = Color.Lerp(path, sand, Mathf.SmoothStep(0f, 1f, (trailEdge + 0.3f) / 1.4f));
        float verge = Mathf.SmoothStep(1f, 0f, (road - plan.gravelWidth * 0.6f) / 1.2f);
        sand = Color.Lerp(sand, C(Paint.Gravel), Mathf.Max(verge * 0.8f, 0.55f * Mathf.SmoothStep(0f, 1f, (Patch(3.7f, 23f) - 0.6f) / 0.3f)));
        float track = FromTracks(p), pressed = Mathf.SmoothStep(1f, 0f, (track - 0.12f) / 0.1f);
        // Earth, pale sand and patches of dry leaves under the bushes.
        float under = Mathf.SmoothStep(0f, 1f, Mathf.Min(FromWalking(p) - 0.1f, road - 0.9f) / 1.5f);
        Color floor = Color.Lerp(Color.Lerp(C(Paint.Floor), C(Paint.FloorPale), Patch(5f, 41f)), C(Paint.FloorRed), 0.7f * Patch(9f, 47f));
        floor = Color.Lerp(floor, C(Paint.FloorLitter), 0.8f * Mathf.SmoothStep(0f, 1f, (Patch(2.4f, 53f) - 0.5f) / 0.25f));
        sand = Color.Lerp(sand, floor, under);
        corner.sand = sand * Mathf.Lerp(1f, 0.87f, pressed);
        float packed = Mathf.SmoothStep(0f, 1f, -trailEdge / 0.6f);
        corner.loose = Mathf.Clamp01((Mathf.Lerp(0.34f, 0.2f, packed) + 0.42f * (Patch(2.7f, 31f) - 0.4f) + 0.42f * verge) * (1f - pressed));
        return corner;
    }

    private float TrailWidth2(int i) => TrailWidth(i) * 0.5f;

    private Paint PaintAt(Kind kind, Vector2 p, System.Random random)
    {
        float chance = (float)random.NextDouble(), patch = Mathf.PerlinNoise((p.x + 400f + shift) / 9f, (p.y + 400f) / 9f), red = Mathf.PerlinNoise((p.x + 700f) / 22f, (p.y + 100f + shift) / 22f);
        switch (kind)
        {
            case Kind.Road: return chance < 0.1f ? Paint.AsphaltLight : chance < 0.2f ? Paint.AsphaltDark : Paint.Asphalt;
            case Kind.Sand: return patch + chance * 0.5f > 0.95f ? Paint.SandLight : patch + chance * 0.5f < 0.42f ? Paint.SandDark : Paint.Sand;
            case Kind.Gravel: return chance < 0.3f ? Paint.GravelDark : Paint.Gravel;
            case Kind.Trail: return FromTrail(p) > -0.35f && chance < 0.6f ? Paint.TrailEdge : chance < 0.3f ? Paint.TrailLight : Paint.Trail;
            default:
                if (FromPassage(p) < 0f) return chance < 0.5f ? Paint.TrailEdge : Paint.Trail;
                if (FromOpen(p) > plan.plantDepth + 0.2f) return chance < 0.5f ? Paint.LeafDark : chance < 0.8f ? Paint.KwihiDark : Paint.ShrubDark;
                if (FromTrail(p) < 1.4f && chance < 0.5f) return Paint.TrailEdge;
                if (DistanceToArea(plan.lot, p) < 1.6f && chance < 0.45f) return Paint.SandDark;
                if (patch > 0.6f) return chance < 0.6f ? Paint.FloorPale : Paint.Floor;
                if (red > 0.52f) return chance < 0.7f ? Paint.FloorRed : Paint.Floor;
                return chance < 0.2f ? Paint.FloorLitter : Paint.Floor;
        }
    }

    // A set of points that never come too close to each other.
    internal class Points
    {
        internal readonly List<Vector2> All = new List<Vector2>();
        private readonly Dictionary<Vector2Int, List<Vector2>> squares = new Dictionary<Vector2Int, List<Vector2>>();
        private const float Square = 2f;
        private readonly Rect land;

        internal Points(Rect land) => this.land = land;

        internal void Add(Vector2 p, float gap)
        {
            if (p.x < land.xMin || p.x > land.xMax || p.y < land.yMin || p.y > land.yMax) return;
            int reach = Mathf.CeilToInt(gap / Square);
            Vector2Int at = Vector2Int.FloorToInt(p / Square);
            for (int x = -reach; x <= reach; x++)
            {
                for (int y = -reach; y <= reach; y++)
                {
                    if (squares.TryGetValue(at + new Vector2Int(x, y), out List<Vector2> near) && near.Any(q => (q - p).sqrMagnitude < gap * gap)) return;
                }
            }
            if (!squares.TryGetValue(at, out List<Vector2> own)) squares[at] = own = new List<Vector2>();
            own.Add(p);
            All.Add(p);
        }
    }

    // Delaunay: connects the points with the fattest triangles possible. From left to right, so a triangle whose
    // circle lies completely to the left is finished and never looked at again.
    internal static List<(int, int, int)> Triangulate(Vector2[] corners)
    {
        int n = corners.Length;
        double[] x = new double[n + 3], y = new double[n + 3];
        System.Random random = new System.Random(1);
        for (int i = 0; i < n; i++) { x[i] = corners[i].x + random.NextDouble() * 1e-4; y[i] = corners[i].y + random.NextDouble() * 1e-4; }
        x[n] = -1e5; y[n] = -1e5; x[n + 1] = 1e5; y[n + 1] = -1e5; x[n + 2] = 0; y[n + 2] = 1e5;

        List<(int a, int b, int c, double cx, double cy, double r2)> open = new List<(int, int, int, double, double, double)>();
        List<(int, int, int)> done = new List<(int, int, int)>();
        void Open(int a, int b, int c)
        {
            double bx = x[b] - x[a], by = y[b] - y[a], ex = x[c] - x[a], ey = y[c] - y[a], d = 2 * (bx * ey - by * ex);
            double ux = (ey * (bx * bx + by * by) - by * (ex * ex + ey * ey)) / d, uy = (bx * (ex * ex + ey * ey) - ex * (bx * bx + by * by)) / d;
            open.Add((a, b, c, x[a] + ux, y[a] + uy, ux * ux + uy * uy));
        }
        void Finish(int a, int b, int c) { if (a < n && b < n && c < n) done.Add((a, b, c)); }

        Open(n, n + 1, n + 2);
        Dictionary<(int, int), int> edges = new Dictionary<(int, int), int>();
        foreach (int p in Enumerable.Range(0, n).OrderBy(i => x[i]))
        {
            edges.Clear();
            for (int t = open.Count - 1; t >= 0; t--)
            {
                (int a, int b, int c, double cx, double cy, double r2) = open[t];
                double dx = x[p] - cx, dy = y[p] - cy;
                if (dx > 0 && dx * dx > r2) Finish(a, b, c);
                else if (dx * dx + dy * dy > r2) continue;
                else foreach ((int, int) edge in new[] { (a, b), (b, c), (c, a) })
                {
                    (int, int) key = edge.Item1 < edge.Item2 ? edge : (edge.Item2, edge.Item1);
                    edges[key] = edges.TryGetValue(key, out int count) ? count + 1 : 1;
                }
                open[t] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
            }
            foreach (KeyValuePair<(int, int), int> edge in edges) if (edge.Value == 1) Open(edge.Key.Item1, edge.Key.Item2, p);
        }
        foreach (var t in open) Finish(t.a, t.b, t.c);
        return done;
    }

    // ---- The edge of where the player can go ----

    // Negative where the player can go: the lot, the trail, the roads up to their ends, and into the bushes around them.
    internal float Limit(Vector2 p)
    {
        // Beside the ends of the roads the thick terrain begins at the asphalt.
        float close = 1f, behind = float.MinValue;
        foreach ((Vector2 at, Vector2 onward) in ends)
        {
            Vector2 from = p - at;
            close = Mathf.Min(close, Mathf.SmoothStep(0f, 1f, (from.magnitude - 5f) / 7f));
            // The player stops by themselves before this.
            behind = Mathf.Max(behind, Vector2.Dot(from, onward) - 1.3f - 1.5f * Mathf.Max(0f, Mathf.Abs(from.x * onward.y - from.y * onward.x) - 9f));
        }
        float road = Mathf.Min(DistanceTo(openMain, p) - plan.mainRoadWidth * 0.5f, DistanceTo(openSide, p) - plan.sideRoadWidth * 0.5f, DistanceToArea(plan.junction, p));
        float best = Mathf.Min(road - Mathf.Lerp(0.3f, plan.scrubAcrossRoad, close), DistanceToArea(plan.lot, p) - Mathf.Lerp(0.3f, plan.scrubAroundLot, close));

        float away = DistanceTo(trail, p, out int i), left = trailAlong[trail.Length - 1] - trailAlong[i];
        best = Mathf.Min(best, away - TrailWidth(i) * 0.5f - Mathf.Lerp(plan.intoPlants, plan.scrubBesideTrail, (left - 3f) / 6f));
        return Mathf.Min(Mathf.Max(best, behind), FromPassage(p) - 0.5f);
    }

    // The gap in the bushes at the end of the trail: from its middle line, minus half a narrow path.
    internal float FromPassage(Vector2 p)
    {
        Vector2 end = trail[trail.Length - 1];
        return DistanceTo(new[] { end, end + Inward * 3.2f }, p) - 0.4f;
    }

    internal Vector2 Inward => Direction(trail, trail.Length - 1);

    // The line where 'limit' is zero, in straight pieces.
    internal static List<(Vector2 a, Vector2 b)> Border(Rect land, Func<Vector2, float> limit)
    {
        const float step = 0.5f;
        int columns = Mathf.CeilToInt(land.width / step), rows = Mathf.CeilToInt(land.height / step);
        Vector2 Corner(int cx, int cy) => new Vector2(land.xMin + cx * step, land.yMin + cy * step);
        float[,] value = new float[columns + 1, rows + 1];
        for (int cx = 0; cx <= columns; cx++) for (int cy = 0; cy <= rows; cy++) value[cx, cy] = limit(Corner(cx, cy));

        // Walk around every square of the grid: where the sign changes, the edge goes through. The inside is left of a to b.
        Dictionary<(int, int, bool), (int, int, bool)> next = new Dictionary<(int, int, bool), (int, int, bool)>();
        Vector2 Place((int cx, int cy, bool up) e)
        {
            float from = value[e.cx, e.cy], to = e.up ? value[e.cx, e.cy + 1] : value[e.cx + 1, e.cy];
            return Corner(e.cx, e.cy) + (e.up ? Vector2.up : Vector2.right) * step * Mathf.Clamp01(from / (from - to));
        }
        for (int cx = 0; cx < columns; cx++)
        {
            for (int cy = 0; cy < rows; cy++)
            {
                (int, int)[] around = { (cx, cy), (cx + 1, cy), (cx + 1, cy + 1), (cx, cy + 1) };
                (int, int, bool)[] sides = { (cx, cy, false), (cx + 1, cy, true), (cx, cy + 1, false), (cx, cy, true) };
                List<(int, int, bool)> leaving = new List<(int, int, bool)>(), entering = new List<(int, int, bool)>();
                for (int s = 0; s < 4; s++)
                {
                    bool a = value[around[s].Item1, around[s].Item2] < 0f, b = value[around[(s + 1) % 4].Item1, around[(s + 1) % 4].Item2] < 0f;
                    if (a && !b) leaving.Add(sides[s]);
                    if (!a && b) entering.Add(sides[s]);
                }
                for (int i = 0; i < leaving.Count; i++) next[leaving[i]] = entering[i];
            }
        }

        List<(Vector2, Vector2)> border = new List<(Vector2, Vector2)>();
        while (next.Count > 0)
        {
            var first = next.Keys.First();
            List<Vector2> loop = new List<Vector2>();
            for (var at = first; next.TryGetValue(at, out var to); at = to) { loop.Add(Place(at)); next.Remove(at); }
            if (loop.Count < 4) continue;
            List<Vector2> simple = new List<Vector2>();
            int half = loop.Count / 2;
            loop.Add(loop[0]);
            Simplify(loop, 0, half, 0.12f, simple);
            Simplify(loop, half, loop.Count - 1, 0.12f, simple);
            for (int i = 0; i < simple.Count; i++) border.Add((simple[i], simple[(i + 1) % simple.Count]));
        }
        return border;
    }

    private static void Simplify(List<Vector2> line, int from, int to, float allowed, List<Vector2> result)
    {
        float worst = 0f;
        int at = -1;
        for (int i = from + 1; i < to; i++)
        {
            Vector2 a = line[from], ab = line[to] - a;
            float t = Mathf.Clamp01(Vector2.Dot(line[i] - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f)), away = (line[i] - a - ab * t).magnitude;
            if (away > worst) { worst = away; at = i; }
        }
        if (worst > allowed)
        {
            Simplify(line, from, at, allowed, result);
            Simplify(line, at, to, allowed, result);
        }
        else result.Add(line[from]);
    }
}
