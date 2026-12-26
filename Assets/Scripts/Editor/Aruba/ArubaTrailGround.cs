using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paint = ArubaLayout.Paint;
using Soil = ArubaTrailLayout.Soil;
using Stretch = ArubaTrailLayout.Stretch;

// The land of the spooky trail: a strip that follows the path, sometimes narrow and sometimes wide, and nothing else.
internal class ArubaTrailGround
{
    internal const float SectionLength = 16f, PassageLength = 3.2f;

    internal readonly Vector2[] path, side, open;
    internal readonly float[] along;        // meters from the start, for every point of the path
    internal readonly Rect land;
    internal readonly List<float> steps = new List<float>();

    private readonly ArubaTrailLayout plan;
    private readonly ArubaLayout look;
    private readonly float[] heights, halves, tilts, left, right; // for every point of the path
    private readonly Vector2[] ways;                              // where the path goes there
    private readonly List<(Vector2 at, Vector2 across, float reach)> gullies = new List<(Vector2, Vector2, float)>();
    private readonly float shift, longer; // the path is this much longer than the traced line

    internal float Length => along[along.Length - 1];
    internal int Sections => Mathf.CeilToInt(Length / SectionLength);

    internal ArubaTrailGround(ArubaTrailLayout plan, ArubaLayout look)
    {
        this.plan = plan;
        this.look = look;
        shift = plan.seed % 97 * 3.7f;
        Vector2[] Scaled(Vector2[] points) => points.Select(p => p * plan.scale).ToArray();
        Vector2[] line = ArubaGround.Smooth(Scaled(plan.route), 0.45f);
        side = ArubaGround.Smooth(Scaled(plan.sidePath), 0.6f);
        Vector2 middle = Scaled(plan.openPlace).Aggregate((a, b) => a + b) / plan.openPlace.Length;
        open = plan.openPlace.Select(p => middle + (p * plan.scale - middle) / plan.scale).ToArray(); // stays as big

        // The traced line, with S-curves where it is straight and small bends everywhere. Its own big bends, the open
        // place and both ends stay where they are.
        float[] far = Lengths(line);
        int count = line.Length;
        float all = far[count - 1];
        int At(float s) => Mathf.Clamp(Array.BinarySearch(far, s) is int i && i < 0 ? ~i : i, 0, count - 1);
        float[] swing = new float[count];
        for (int i = 0; i < count; i++)
        {
            float bend = Vector2.Angle(ArubaGround.Direction(line, At(far[i] - 7f)), ArubaGround.Direction(line, At(far[i] + 7f)));
            swing[i] = Mathf.SmoothStep(1f, 0.12f, (bend - 14f) / 40f) * Mathf.SmoothStep(0.1f, 1f, (ArubaGround.DistanceToArea(open, line[i]) - 1.5f) / 8f);
        }
        float[] smooth = swing.Select((_, i) => Enumerable.Range(-14, 29).Average(k => swing[Mathf.Clamp(i + k, 0, count - 1)])).ToArray();
        path = new Vector2[count];
        float turn = shift;
        for (int i = 0; i < count; i++)
        {
            float s = far[i], ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(s, all - s) / 9f);
            if (i > 0) turn += (s - far[i - 1]) * Mathf.PI * 2f / (plan.curveLength * Mathf.Lerp(0.78f, 1.25f, Mathf.PerlinNoise(s * 0.03f, shift)));
            Vector2 d = (line[Mathf.Min(i + 4, count - 1)] - line[Mathf.Max(i - 4, 0)]).normalized;
            float aside = plan.curves * smooth[i] * Mathf.Sin(turn) * Mathf.Lerp(0.7f, 1.1f, Mathf.PerlinNoise(s * 0.05f, shift + 9f));
            aside += plan.wiggle * (0.62f * Mathf.Sin(s * 0.57f + shift) + 0.38f * Mathf.Sin(s * 1.03f + shift * 2f));
            path[i] = line[i] + new Vector2(-d.y, d.x) * (aside * ends);
        }
        along = Lengths(path);
        longer = Length / all;
        ways = path.Select((_, i) => (path[Mathf.Min(i + 2, count - 1)] - path[Mathf.Max(i - 2, 0)]).normalized).ToArray();

        halves = along.Select(s =>
        {
            float ends = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((Length - s) / 6f)) * Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(s / 5f));
            float uneven = 0.75f + 0.62f * Wave(s, 6.5f, 3f) + 0.3f * (Wave(s, 2.1f, 8f) - 0.5f);
            return Mathf.Max(0.38f, 0.5f * ends * Along(s, e => e.width) * uneven);
        }).ToArray();
        left = along.Select(s => Room(s, 1f)).ToArray();
        right = along.Select(s => Room(s, -1f)).ToArray();
        tilts = along.Select(s =>
        {
            // Between leaning left and leaning right there are level parts.
            float lean = Mathf.Clamp((Wave(s, 13f, 21f) - 0.5f) * 4.4f, -1f, 1f);
            return Mathf.Tan(plan.tilt * Mathf.Deg2Rad) * lean * Mathf.SmoothStep(0f, 1f, Mathf.Min(s, Length - s) / 9f);
        }).ToArray();

        float room = plan.plantDepth + 11f;
        Vector2 min = path.Concat(side).Aggregate(Vector2.Min) - Vector2.one * room, max = path.Concat(side).Aggregate(Vector2.Max) + Vector2.one * room;
        land = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

        float climbFrom = FromPlan(plan.climbFrom);
        for (float s = climbFrom + 9f; s < Length - 6f; s += 9f + 7f * Mathf.PerlinNoise(s * 0.7f, shift)) steps.Add(s);
        for (float s = 11f; s < Length - 8f; s += 11f + 13f * Mathf.PerlinNoise(s * 0.37f, shift + 4f))
        {
            if (steps.Any(at => Mathf.Abs(at - s) < 2.5f)) continue;
            int i = IndexAt(s);
            float slanted = (gullies.Count % 2 == 0 ? 1f : -1f) * 34f * Mathf.Deg2Rad;
            Vector2 d = ways[i];
            gullies.Add((path[i], new Vector2(d.x * Mathf.Cos(slanted) - d.y * Mathf.Sin(slanted), d.x * Mathf.Sin(slanted) + d.y * Mathf.Cos(slanted)), 3.5f));
        }
        heights = along.Select(s =>
        {
            float t = Mathf.Clamp01((s - climbFrom) / (Length - climbFrom)), level = 1f - Mathf.Clamp01((s - climbFrom) / 12f), begin = Mathf.Clamp01(s / 8f);
            float height = (plan.climb - steps.Count * plan.steps) * (t + 0.03f * Mathf.Sin(t * Mathf.PI * 6f));
            height += plan.dips * (0.6f * Mathf.Sin(s * 0.21f) + 0.4f * Mathf.Sin(s * 0.093f + 1f)) * Mathf.Lerp(0.35f, 1f, level) * begin;
            height += plan.humps * 2f * (Wave(s, 3.4f, 31f) - 0.5f) * begin;
            return height + steps.Sum(at => plan.steps * Mathf.SmoothStep(0f, 1f, (s - at) / 0.6f + 0.5f));
        }).ToArray();
    }

    // Smooth noise along the path, from 0 to 1.
    private float Wave(float s, float size, float offset) => Mathf.Clamp01(Mathf.PerlinNoise(s / size + offset + 100f, shift + offset * 1.7f + 100f));

    // Meters from the edge of the path to the invisible wall, on one side.
    private float Room(float s, float side)
    {
        float near = Along(s, e => e.near), far = Along(s, e => e.far), offset = side > 0f ? 40f : 73f;
        float wide = Mathf.SmoothStep(0f, 1f, (Wave(s, 8.5f, offset) * 0.75f + Wave(s, 3.7f, offset + 5f) * 0.25f - 0.28f) / 0.44f), room = Mathf.Lerp(near, far, wide);
        foreach (ArubaTrailLayout.Pocket pocket in plan.pockets)
        {
            if (pocket.side * side <= 0f) continue;
            room = Mathf.Lerp(room, pocket.room, Mathf.SmoothStep(1f, 0f, (Mathf.Abs(s - FromPlan(pocket.at)) - pocket.length * 0.28f) / (pocket.length * 0.4f)));
        }
        room *= plan.room;
        return Mathf.Lerp(0.55f, room, Mathf.SmoothStep(0f, 1f, Mathf.Min(s - 1.5f, Length - s - 1f) / 6f));
    }

    private static float[] Lengths(Vector2[] line)
    {
        float[] far = new float[line.Length];
        for (int i = 1; i < line.Length; i++) far[i] = far[i - 1] + Vector2.Distance(line[i], line[i - 1]);
        return far;
    }

    // ---- Along the path ----

    // A distance in the settings is along the traced line.
    internal float FromPlan(float s) => s * plan.scale * longer;

    internal int IndexAt(float s)
    {
        int i = Array.BinarySearch(along, s);
        return Mathf.Clamp(i < 0 ? ~i : i, 0, path.Length - 1);
    }

    internal Vector2 Direction(int i) => ways[i];
    internal Vector2 Beside(int i, float away) { Vector2 d = ways[i]; return path[i] + new Vector2(-d.y, d.x) * away; } // positive = left
    internal Vector2 Inward => -ways[0];
    internal float RoomAt(int i, float side) => side > 0f ? left[i] : right[i];
    internal float Half(int i) => halves[i];

    // The numbers of the stretches flow into each other over eight meters.
    internal float Along(float s, Func<Stretch, float> value)
    {
        float result = value(plan.stretches[0]);
        foreach (Stretch next in plan.stretches.Skip(1)) result = Mathf.Lerp(result, value(next), Mathf.SmoothStep(0f, 1f, (s - FromPlan(next.from) + 4f) / 8f));
        return result;
    }

    internal Soil SoilAt(float s) => plan.stretches.Last(e => FromPlan(e.from) <= s || e == plan.stretches[0]).soil;

    // The sandy bank with the burrow of the shocos, and the point of the path from where it is nearest.
    internal Vector2 BurrowPlace(out int near)
    {
        near = IndexAt(FromPlan(plan.burrowAt));
        return Beside(near, plan.burrowSide * (Half(near) + RoomAt(near, plan.burrowSide) - 1.1f));
    }

    private float SideHalf(int i) => Mathf.Lerp(0.55f, 0.25f, i / (side.Length - 1f));

    // ---- What is where ----

    internal float FromPath(Vector2 p, out int nearest)
    {
        float away = ArubaGround.DistanceTo(path, p, out nearest);
        return away - Half(nearest);
    }

    internal float FromSide(Vector2 p)
    {
        float away = ArubaGround.DistanceTo(side, p, out int i);
        return away - SideHalf(i);
    }

    internal float FromPassage(Vector2 p) => ArubaGround.DistanceTo(new[] { path[0], path[0] + Inward * PassageLength }, p) - 0.4f;

    // From the edge of the paths and the open place. Negative on them.
    internal float FromBare(Vector2 p) => Mathf.Min(FromPath(p, out _), ArubaGround.DistanceToArea(open, p), FromSide(p));

    // The part of the path to the south that isn't closed by thorns.
    private float FromOpenSide(Vector2 p)
    {
        float best = float.MaxValue, far = 0f;
        for (int i = 1; i < side.Length && far < plan.sidePathOpen; i++)
        {
            best = Mathf.Min(best, ArubaGround.DistanceTo(new[] { side[i - 1], side[i] }, p));
            far += Vector2.Distance(side[i - 1], side[i]);
        }
        return best - 0.55f;
    }

    // Negative where the player can go. Around every point of the path there is a flat oval, as wide as the room there.
    internal float Limit(Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < path.Length; i++)
        {
            Vector2 to = p - path[i], d = ways[i];
            float square = to.sqrMagnitude;
            if (square > 130f) continue;
            float forward = Vector2.Dot(to, d), aside = d.x * to.y - d.y * to.x, away = Mathf.Sqrt(aside * aside + forward * forward * 3.2f);
            float room = Mathf.Lerp(right[i], left[i], Mathf.SmoothStep(0f, 1f, aside / Mathf.Max(away, 0.01f) * 1.2f + 0.5f));
            best = Mathf.Min(best, away - halves[i] - room);
        }
        if (best == float.MaxValue) best = FromPath(p, out _);
        return Mathf.Min(best, ArubaGround.DistanceToArea(open, p) - plan.borderAtOpenPlace, FromOpenSide(p) - 0.8f, FromPassage(p) - 0.5f);
    }

    internal int SectionAt(Vector2 p)
    {
        FromPath(p, out int i);
        return Mathf.Clamp((int)(along[i] / SectionLength), 0, Sections - 1);
    }

    internal float Height(Vector2 p) => Height(p, Limit(p));

    private float Height(Vector2 p, float limit)
    {
        // Of the path beside this place, with its tilt, evened out between the two sides of a bend.
        float nearest = path.Min(q => (q - p).sqrMagnitude), sum = 0f, weights = 0f;
        for (int i = 0; i < path.Length; i++)
        {
            Vector2 to = p - path[i], d = ways[i];
            float extra = to.sqrMagnitude - nearest;
            if (extra > 12f) continue;
            float weight = Mathf.Exp(-extra * Mathf.Lerp(3f, 0.35f, nearest / 9f)), aside = Mathf.Clamp(d.x * to.y - d.y * to.x, -2.6f, 2.6f);
            sum += (heights[i] + aside * tilts[i]) * weight;
            weights += weight;
        }
        float height = sum / weights, away = FromBare(p);
        float Wave2(float size, float offset) => Mathf.PerlinNoise((p.x + 300f + shift) / size + offset, (p.y + 300f) / size + offset) - 0.5f;
        height += (Wave2(7f, 0f) + Wave2(2.6f, 7f) * 0.5f) * plan.bumps * Mathf.Lerp(0.15f, 1f, away / 2f);
        // The path is worn into the land, with a low edge of loose sand, small dents, and here and there a rut.
        height -= 0.1f * Mathf.SmoothStep(1f, 0f, (away + 0.35f) / 1f);
        height += 0.035f * Mathf.Exp(-(away - 0.12f) * (away - 0.12f) / 0.05f) * (1f + 2f * Wave2(1.9f, 4f));
        float on = Mathf.SmoothStep(1f, 0f, (away + 0.1f) / 0.3f);
        if (on > 0f)
        {
            height += on * (0.045f * Wave2(0.42f, 3f) + 0.03f * Wave2(0.95f, 13f));
            float off = ArubaGround.DistanceTo(path, p, out int at), rut = Mathf.Abs(off - 0.3f * halves[at] / 0.6f);
            height -= on * 0.03f * Mathf.SmoothStep(1f, 0f, rut / 0.16f) * Mathf.SmoothStep(0f, 1f, (Wave(along[at], 5f, 17f) - 0.45f) / 0.2f);
        }
        foreach ((Vector2 middle, Vector2 across, float reach) in gullies)
        {
            Vector2 to = p - middle;
            float far = to.magnitude;
            if (far > reach) continue;
            float off = Vector2.Dot(to, across) + 0.12f * Mathf.Sin(far * 2.4f);
            height -= plan.gullies * Mathf.Exp(-off * off / 0.12f) * Mathf.SmoothStep(1f, 0f, far / reach);
        }
        // Behind the wall it rises towards the trees, and the very edge is a bank, so between the trunks there is never empty air.
        height += Mathf.SmoothStep(0f, 1f, (limit + 0.4f) / plan.plantDepth) * 1.2f;
        return height + Mathf.SmoothStep(0f, 1f, (limit - plan.plantDepth + 0.8f) / 1.8f) * 2.3f;
    }

    // ---- The ground model ----

    internal LandMesh Build()
    {
        System.Random random = new System.Random(plan.seed);
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
        ArubaGround.Points points = new ArubaGround.Points(land);

        // Close together on the path, and wider apart towards the plants.
        for (float s = 0f; s < Length; s += 0.26f)
        {
            int i = IndexAt(s);
            float edge = Half(i) + 0.45f;
            for (float a = -edge; a <= edge; a += 0.27f) points.Add(Beside(i, a + R(-0.07f, 0.07f)) + ways[i] * R(-0.07f, 0.07f), 0.2f);
        }
        Rect around = Rect.MinMaxRect(open.Concat(side).Min(p => p.x) - 1f, open.Concat(side).Min(p => p.y) - 1f, open.Concat(side).Max(p => p.x) + 1f, open.Concat(side).Max(p => p.y) + 1f);
        for (float x = around.xMin; x < around.xMax; x += 0.36f)
        {
            for (float y = around.yMin; y < around.yMax; y += 0.36f)
            {
                Vector2 p = new Vector2(x + R(-0.1f, 0.1f), y + R(-0.1f, 0.1f));
                if (Mathf.Min(ArubaGround.DistanceToArea(open, p), FromSide(p)) < 0.4f) points.Add(p, 0.24f);
            }
        }
        for (float s = -1f; s < Length + 1f; s += 0.5f)
        {
            int i = IndexAt(s);
            foreach (float sign in new[] { -1f, 1f })
            {
                float a = Half(i) + 0.75f, wall = Half(i) + RoomAt(i, sign);
                while (a < wall + plan.plantDepth + 2.5f)
                {
                    float gap = a < wall ? Mathf.Lerp(0.55f, 0.95f, (a - Half(i)) / 4f) : Mathf.Lerp(0.95f, 1.9f, (a - wall) / plan.plantDepth);
                    points.Add(Beside(i, sign * a) + new Vector2(R(-0.4f, 0.4f), R(-0.4f, 0.4f)) * gap, gap);
                    a += gap * 0.8f;
                }
            }
        }
        // Behind both ends, and around the open place.
        for (int k = 0; k < 1100; k++) points.Add((k % 2 == 0 ? path[0] : path[path.Length - 1]) + new Vector2(R(-10f, 10f), R(-10f, 10f)), 1.3f);
        for (int k = 0; k < 2500; k++) points.Add(new Vector2(R(around.xMin - 8f, around.xMax + 8f), R(around.yMin - 8f, around.yMax + 6f)), 1.1f);

        Vector2[] places = points.All.ToArray();
        float[] limits = places.Select(Limit).ToArray();
        LandMesh.Corner[] corners = places.Select((p, k) => CornerAt(p, limits[k], random)).ToArray();
        LandMesh ground = new LandMesh(corners);
        foreach ((int a, int b, int c) in ArubaGround.Triangulate(places))
        {
            if (Mathf.Min(limits[a], limits[b], limits[c]) > plan.plantDepth + 1f) continue;
            Vector2 middle = (places[a] + places[b] + places[c]) / 3f;
            // No long thin triangles across the inside of a bend.
            if (Mathf.Max((places[a] - places[b]).sqrMagnitude, (places[b] - places[c]).sqrMagnitude, (places[c] - places[a]).sqrMagnitude) > 30f && Limit(middle) > plan.plantDepth + 1f) continue;
            ground.Add(a, b, c, SectionAt(middle), Mathf.Min(limits[a], limits[b], limits[c]));
        }
        ground.MakeNormals();
        return ground;
    }

    private LandMesh.Corner CornerAt(Vector2 p, float limit, System.Random random)
    {
        float away = FromPath(p, out int i), s = along[i], bare = Mathf.Min(away, ArubaGround.DistanceToArea(open, p), FromSide(p) + 0.1f);
        float stony = Mathf.Max(Along(s, e => e.cacti), Along(s, e => e.rocks) * 0.9f) * Mathf.SmoothStep(1f, 0.3f, (limit + 1f) / 5f);
        LandMesh.Corner corner = new LandMesh.Corner { at = new Vector3(p.x, Height(p, limit), p.y), paint = PaintAt(p, limit, s, random) };
        corner.path = Mathf.Max(Mathf.Clamp01(bare < 0f ? 0.5f - bare / 0.75f : 0.5f - bare / 2.2f), 0.47f * stony, FromPassage(p) < 0.2f ? 0.6f : 0f);

        // Pale sand, orange earth and grey grit, in patches that flow into each other.
        float Patch(float size, float offset) => Mathf.Clamp01(0.5f + (Mathf.PerlinNoise((p.x + 700f + shift) / size + offset, (p.y + 700f) / size - offset) - 0.5f) * 1.9f);
        Color C(Paint paint) => look.colors[(int)paint];
        Color SandOf(Soil soil) => soil == Soil.Pale ? Color.Lerp(Color.Lerp(C(Paint.PathPale), C(Paint.PathPaleLight), Patch(2.2f, 1f)), C(Paint.Dirt), 0.55f * Patch(5f, 11f))
            : soil == Soil.Sand ? Color.Lerp(Color.Lerp(C(Paint.Dirt), C(Paint.DirtLight), Patch(2.4f, 2f)), C(Paint.PathPale), 0.6f * Patch(4.5f, 13f))
            : Color.Lerp(Color.Lerp(C(Paint.DirtDark), C(Paint.TrailEdge), Patch(1.6f, 3f)), C(Paint.Litter), 0.65f * Patch(1.1f, 17f));
        Color sand = Color.Lerp(SandOf(SoilAt(s - 3f)), SandOf(SoilAt(s + 3f)), SoilAt(s - 3f) == SoilAt(s + 3f) ? 0f : 0.5f);
        sand = Color.Lerp(sand, C(Paint.GravelDark), 0.5f * Mathf.SmoothStep(0f, 1f, (Patch(3.1f, 23f) - 0.55f) / 0.35f));
        float packed = Mathf.SmoothStep(0f, 1f, -bare / 0.55f);
        corner.sand = sand * Mathf.Lerp(0.88f, 1.05f, packed);
        // Loose stones roll to the sides, and lie everywhere where the rain washed the sand away.
        corner.loose = Mathf.Clamp01(Mathf.Lerp(0.52f, 0.2f, packed) + 0.4f * (Patch(2.7f, 31f) - 0.4f) + 0.12f * Along(s, e => e.rocks));
        return corner;
    }

    private Paint PaintAt(Vector2 p, float limit, float s, System.Random random)
    {
        float chance = (float)random.NextDouble(), shade = Along(s, e => e.shade), green = Along(s, e => e.green), dry = Mathf.Max(Along(s, e => e.cacti), Along(s, e => e.rocks));
        float patch = Mathf.PerlinNoise((p.x + 400f + shift) / 3.5f, (p.y + 400f) / 3.5f);
        if (FromPassage(p) < 0.3f) return chance < 0.5f ? Paint.Litter : Paint.TrailEdge;
        if (limit > plan.plantDepth - 0.3f)
        {
            // The bank behind everything: a stony hill where it is dry, and leaves where it is green.
            if (random.NextDouble() < dry * 1.1f) return chance < 0.35f ? Paint.FloorPale : chance < 0.6f ? Paint.RockDark : chance < 0.85f ? Paint.Floor : Paint.ShrubDark;
            return chance < 0.5f ? Paint.GloomDark : chance < 0.8f ? Paint.LeafDark : Paint.ShrubDark;
        }
        if (patch + shade * 0.45f > 0.72f) return chance < 0.35f ? Paint.LitterDark : chance < 0.35f + green * 0.3f ? Paint.Moss : Paint.Litter;
        if (random.NextDouble() < dry * 0.7f) return chance < 0.6f ? Paint.FloorPale : chance < 0.8f ? Paint.FloorRed : Paint.Floor;
        return patch < 0.35f && green < 0.6f ? Paint.FloorPale : chance < 0.3f ? Paint.FloorLitter : Paint.Floor;
    }
}
