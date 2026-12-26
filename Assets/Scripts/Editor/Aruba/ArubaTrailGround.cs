using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paint = ArubaLayout.Paint;
using Soil = ArubaTrailLayout.Soil;
using Stretch = ArubaTrailLayout.Stretch;

// The land of the spooky trail: a narrow strip that follows the path, and nothing else.
internal class ArubaTrailGround
{
    internal struct Triangle
    {
        public Vector3 a, b, c;
        public Paint paint;
        public int section;
        public float away;
        public Vector3 Middle => (a + b + c) / 3f;
    }

    internal const float SectionLength = 16f, PassageLength = 3.2f;

    internal readonly Vector2[] path, side, open;
    internal readonly float[] along;        // meters from the start, for every point of the path
    internal readonly Rect land;
    internal readonly List<float> steps = new List<float>();

    private readonly ArubaTrailLayout plan;
    private readonly float[] heights;
    private readonly float shift;

    internal float Length => along[along.Length - 1];
    internal int Sections => Mathf.CeilToInt(Length / SectionLength);

    internal ArubaTrailGround(ArubaTrailLayout plan)
    {
        this.plan = plan;
        shift = plan.seed % 97 * 3.7f;
        Vector2[] Scaled(Vector2[] points) => points.Select(p => p * plan.scale).ToArray();
        Vector2[] line = ArubaGround.Smooth(Scaled(plan.route), 0.55f);
        side = ArubaGround.Smooth(Scaled(plan.sidePath), 0.6f);
        Vector2 middle = Scaled(plan.openPlace).Aggregate((a, b) => a + b) / plan.openPlace.Length;
        open = plan.openPlace.Select(p => middle + (p * plan.scale - middle) / plan.scale).ToArray(); // stays as big

        // Small bends to the left and the right of the traced line. The first and last meters stay where they are.
        float[] far = Lengths(line);
        path = new Vector2[line.Length];
        for (int i = 0; i < line.Length; i++)
        {
            float s = far[i], ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(s, far[line.Length - 1] - s) / 7f);
            Vector2 d = ArubaGround.Direction(line, i);
            path[i] = line[i] + new Vector2(-d.y, d.x) * (plan.wiggle * ends * (0.62f * Mathf.Sin(s * 0.57f + shift) + 0.38f * Mathf.Sin(s * 1.03f + shift * 2f)));
        }
        along = Lengths(path);

        float room = plan.plantDepth + 5f;
        Vector2 min = path.Concat(side).Aggregate(Vector2.Min) - Vector2.one * room, max = path.Concat(side).Aggregate(Vector2.Max) + Vector2.one * room;
        land = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

        float climbFrom = plan.climbFrom * plan.scale;
        for (float s = climbFrom + 9f; s < Length - 6f; s += 7f + 5f * Mathf.PerlinNoise(s * 0.7f, shift)) steps.Add(s);
        heights = along.Select(s =>
        {
            float t = Mathf.Clamp01((s - climbFrom) / (Length - climbFrom)), level = 1f - Mathf.Clamp01((s - climbFrom) / 12f);
            float height = (plan.climb - steps.Count * plan.steps) * (t + 0.03f * Mathf.Sin(t * Mathf.PI * 6f));
            height += plan.dips * (0.6f * Mathf.Sin(s * 0.21f) + 0.4f * Mathf.Sin(s * 0.093f + 1f)) * Mathf.Lerp(0.35f, 1f, level) * Mathf.Clamp01(s / 8f);
            return height + steps.Sum(at => plan.steps * Mathf.SmoothStep(0f, 1f, (s - at) / 0.5f + 0.5f));
        }).ToArray();
    }

    private static float[] Lengths(Vector2[] line)
    {
        float[] far = new float[line.Length];
        for (int i = 1; i < line.Length; i++) far[i] = far[i - 1] + Vector2.Distance(line[i], line[i - 1]);
        return far;
    }

    // ---- Along the path ----

    internal int IndexAt(float s)
    {
        int i = Array.BinarySearch(along, s);
        return Mathf.Clamp(i < 0 ? ~i : i, 0, path.Length - 1);
    }

    internal Vector2 Direction(int i) => ArubaGround.Direction(path, i);
    internal Vector2 Beside(int i, float away) { Vector2 d = Direction(i); return path[i] + new Vector2(-d.y, d.x) * away; } // positive = left
    internal Vector2 Inward => -Direction(0);

    // The numbers of the stretches flow into each other over eight meters.
    internal float Along(float s, Func<Stretch, float> value)
    {
        float result = value(plan.stretches[0]);
        foreach (Stretch next in plan.stretches.Skip(1)) result = Mathf.Lerp(result, value(next), Mathf.SmoothStep(0f, 1f, (s - next.from * plan.scale + 4f) / 8f));
        return result;
    }

    internal Soil SoilAt(float s) => plan.stretches.Last(e => e.from * plan.scale <= s || e == plan.stretches[0]).soil;

    internal float Half(int i)
    {
        float s = along[i], ends = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((Length - s) / 6f));
        return 0.5f * ends * Along(s, e => e.width) * (1f + 0.13f * Mathf.Sin(s * 1.7f) * Mathf.Sin(s * 0.67f + 1f));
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

    // From the edge of everything that is bare. Negative on it.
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

    // Negative where the player can go.
    internal float Limit(Vector2 p)
    {
        float byPath = FromPath(p, out int i), ends = Mathf.Clamp01((Length - along[i]) / 5f);
        return Mathf.Min(byPath - Mathf.Lerp(0.7f, plan.border, ends), ArubaGround.DistanceToArea(open, p) - plan.borderAtOpenPlace, FromOpenSide(p) - 0.8f, FromPassage(p) - 0.5f);
    }

    internal int SectionAt(Vector2 p)
    {
        FromPath(p, out int i);
        return Mathf.Clamp((int)(along[i] / SectionLength), 0, Sections - 1);
    }

    internal float Height(Vector2 p)
    {
        // Of the path beside this place, evened out between the two sides of a bend.
        float nearest = path.Min(q => (q - p).sqrMagnitude), sum = 0f, weights = 0f;
        for (int i = 0; i < path.Length; i++)
        {
            float extra = (path[i] - p).sqrMagnitude - nearest;
            if (extra > 12f) continue;
            float weight = Mathf.Exp(-extra * Mathf.Lerp(3f, 0.35f, nearest / 9f));
            sum += heights[i] * weight;
            weights += weight;
        }
        float height = sum / weights, away = FromBare(p);
        float Wave(float size, float offset) => Mathf.PerlinNoise((p.x + 300f + shift) / size + offset, (p.y + 300f) / size + offset) - 0.5f;
        height += (Wave(7f, 0f) + Wave(2.6f, 7f) * 0.5f) * plan.bumps * Mathf.Lerp(0.15f, 1f, away / 2f);
        // The path is worn into the land, and the sides rise towards the trees.
        height -= 0.09f * Mathf.SmoothStep(1f, 0f, (away + 0.4f) / 1.1f);
        height += Mathf.SmoothStep(0f, 1f, (away - 0.6f) / plan.plantDepth) * 1.3f;
        // The very edge is a bank in the colors of leaves, so between the trunks there is never empty air.
        return height + Mathf.SmoothStep(0f, 1f, (away - plan.plantDepth) / 1.6f) * 2.2f;
    }

    // ---- The ground model ----

    internal List<Triangle> Build()
    {
        System.Random random = new System.Random(plan.seed);
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
        ArubaGround.Points points = new ArubaGround.Points(land);

        void Edges(Vector2[] line, Func<int, float> half)
        {
            for (int i = 0; i < line.Length; i++)
            {
                Vector2 d = ArubaGround.Direction(line, i), across = new Vector2(-d.y, d.x) * half(i);
                points.Add(line[i] + across, 0.45f);
                points.Add(line[i] - across, 0.45f);
            }
        }
        Edges(path, Half);
        Edges(side, SideHalf);
        for (int i = 0, j = open.Length - 1; i < open.Length; j = i++)
        {
            for (int k = 0; k < 4; k++) points.Add(Vector2.Lerp(open[j], open[i], k / 4f) + new Vector2(R(-0.15f, 0.15f), R(-0.15f, 0.15f)), 0.5f);
        }
        int tries = Mathf.RoundToInt(Length * (plan.plantDepth + 3f) * 9f);
        for (int k = 0; k < tries; k++)
        {
            Vector2 p = k % 9 == 0 ? new Vector2(R(side.Min(q => q.x), side.Max(q => q.x)), R(side.Min(q => q.y), side.Max(q => q.y))) + new Vector2(R(-8f, 8f), R(-8f, 8f)) : Beside(random.Next(path.Length), R(-1f, 1f) * (plan.plantDepth + 6f));
            float away = FromBare(p);
            if (away < plan.plantDepth + 3.5f) points.Add(p, away < 1f ? 0.75f : Mathf.Lerp(0.95f, 2.1f, away / plan.plantDepth));
        }
        // Behind both ends too.
        for (int k = 0; k < 900; k++) points.Add((k % 2 == 0 ? path[0] : path[path.Length - 1]) + new Vector2(R(-10f, 10f), R(-10f, 10f)), 1.3f);

        Vector2[] corners = points.All.ToArray();
        float[] high = corners.Select(Height).ToArray(), far = corners.Select(FromBare).ToArray();
        List<Triangle> ground = new List<Triangle>();
        foreach ((int a, int b, int c) in ArubaGround.Triangulate(corners))
        {
            if (Mathf.Min(far[a], far[b], far[c]) > plan.plantDepth + 1f) continue;
            Vector2 middle = (corners[a] + corners[b] + corners[c]) / 3f;
            Vector3 P(int i) => new Vector3(corners[i].x, high[i], corners[i].y);
            ground.Add(new Triangle { a = P(a), b = P(b), c = P(c), paint = PaintAt(middle, random), section = SectionAt(middle), away = FromBare(middle) });
        }
        return ground;
    }

    private Paint PaintAt(Vector2 p, System.Random random)
    {
        float chance = (float)random.NextDouble(), away = FromPath(p, out int i), s = along[i], shade = Along(s, e => e.shade), green = Along(s, e => e.green);
        float patch = Mathf.PerlinNoise((p.x + 400f + shift) / 3.5f, (p.y + 400f) / 3.5f);
        if (ArubaGround.DistanceToArea(open, p) < 0f || FromSide(p) < 0f && away > 0f) return patch + chance * 0.5f > 0.9f ? Paint.DirtLight : patch + chance * 0.5f < 0.5f ? Paint.DirtDark : Paint.Dirt;
        if (away < 0f)
        {
            // Two stretches mix where they meet.
            Soil soil = SoilAt(s + ((float)random.NextDouble() - 0.5f) * 7f);
            if (soil == Soil.Overgrown) return away > -0.25f && chance < 0.55f ? Paint.Litter : chance < 0.3f ? Paint.TrailEdge : chance < 0.45f ? Paint.Moss : Paint.DirtDark;
            if (soil == Soil.Sand) return away > -0.3f && chance < 0.5f ? Paint.DirtDark : chance < 0.35f ? Paint.DirtLight : Paint.Dirt;
            return away > -0.2f && chance < 0.45f ? Paint.TrailEdge : chance < 0.4f ? Paint.PathPaleLight : Paint.PathPale;
        }
        float bare = FromBare(p);
        if (bare > plan.plantDepth + 0.2f) return chance < 0.5f ? Paint.GloomDark : chance < 0.8f ? Paint.LeafDark : Paint.ShrubDark;
        if (FromPassage(p) < 0f) return chance < 0.5f ? Paint.Litter : Paint.TrailEdge;
        if (bare < 0.6f && chance < 0.4f) return Paint.TrailEdge;
        if (patch + shade * 0.45f > 0.72f) return chance < 0.35f ? Paint.LitterDark : chance < 0.35f + green * 0.3f ? Paint.Moss : Paint.Litter;
        return patch < 0.35f && green < 0.6f ? Paint.FloorPale : chance < 0.3f ? Paint.FloorLitter : Paint.Floor;
    }
}
