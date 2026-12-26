using System;
using System.Collections.Generic;
using UnityEngine;
using Paint = ArubaLayout.Paint;

// The plants of Aruba. Every kind has a few variants. A divi-divi leans to its own +Z, so all of them can be
// turned to where the trade wind blows. The other plants may be turned any way.
internal class ArubaPlants
{
    internal enum Kind { Kwihi, Divi, Leafy, Bare, Shrub, DryShrub, RoundBush, Column, PricklyPear, SmallPear, Melon, Aloe, Branch, Boulder, Stone, Arch, Snag, Root, Step, Fallen, Gap, Pebbles }

    internal static readonly (Kind kind, int variants)[] Kinds =
    {
        (Kind.Kwihi, 5), (Kind.Divi, 4), (Kind.Leafy, 3), (Kind.Bare, 2), (Kind.Shrub, 4), (Kind.DryShrub, 3), (Kind.RoundBush, 1), (Kind.Column, 5),
        (Kind.PricklyPear, 6), (Kind.SmallPear, 4), (Kind.Melon, 2), (Kind.Aloe, 2), (Kind.Branch, 3), (Kind.Boulder, 4), (Kind.Stone, 3), (Kind.Pebbles, 6),
    };

    internal static readonly (Kind kind, int variants)[] GapKinds = { (Kind.Gap, 1) };

    // Only on the spooky trail.
    internal static readonly (Kind kind, int variants)[] SpookyKinds = { (Kind.Arch, 5), (Kind.Snag, 4), (Kind.Root, 3), (Kind.Step, 3), (Kind.Fallen, 3) };

    private readonly System.Random random;
    private LowPoly shape;

    internal ArubaPlants(int seed) => random = new System.Random(seed);

    internal LowPoly Make(Kind kind, int variant)
    {
        shape = new LowPoly();
        switch (kind)
        {
            case Kind.Kwihi: Kwihi(3.4f + variant * 0.6f); break;
            case Kind.Divi: Divi(3.3f + variant * 0.45f); break;
            case Kind.Leafy: Leafy(3.2f + variant * 0.8f); break;
            case Kind.Bare: Bare(2.8f + variant * 0.9f); break;
            case Kind.Shrub: Shrub(1.1f + variant * 0.35f, false); break;
            case Kind.DryShrub: Shrub(1f + variant * 0.35f, true); break;
            case Kind.RoundBush: RoundBush(); break;
            case Kind.Column: Column(3f + variant * 0.75f, 2 + variant); break;
            case Kind.PricklyPear: PricklyPear(5 + variant, 1f, 3); break;
            case Kind.SmallPear: PricklyPear(3 + variant, 0.72f, 2); break;
            case Kind.Melon: Melon(1 + variant * 2); break;
            case Kind.Aloe: Aloe(0.55f + variant * 0.3f, variant == 1); break;
            case Kind.Branch: Branch(); break;
            case Kind.Boulder: Boulder(0.9f + variant * 0.35f); break;
            case Kind.Arch: Arch(3.3f + variant * 0.2f, variant == 4); break;
            case Kind.Snag: Snag(2.6f + variant * 0.55f); break;
            case Kind.Root: Root(); break;
            case Kind.Step: Step(); break;
            case Kind.Gap: Gap(); break;
            case Kind.Pebbles: Pebbles(); break;
            case Kind.Fallen: if (variant == 2) BrokenTree(); else Fallen(3.2f + variant * 0.8f); break;
            case Kind.Stone: shape.Blob(Vector3.up * 0.05f, new Vector3(R(0.25f, 0.45f), R(0.18f, 0.3f), R(0.22f, 0.4f)), 0, 0.16f, random, Paint.RockLight, Paint.Rock, Paint.RockDark); break;
        }
        return shape;
    }

    private float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
    private static Vector3 Around(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));
    private Paint Pick(params Paint[] paints) => paints[random.Next(paints.Length)];

    // A crooked branch. Returns its points, so other branches can start from it.
    private List<Vector3> Limb(Vector3 from, Vector3 direction, float length, float thick, float thin, int parts, float crooked, float bendUp, Paint paint, int sides = 5)
    {
        List<Vector3> line = new List<Vector3> { from };
        List<float> radii = new List<float> { thick };
        Vector3 going = direction.normalized;
        for (int i = 1; i <= parts; i++)
        {
            going = (going + new Vector3(R(-1f, 1f), R(-0.5f, 0.5f), R(-1f, 1f)) * crooked + Vector3.up * bendUp).normalized;
            line.Add(line[i - 1] + going * (length / parts));
            radii.Add(Mathf.Lerp(thick, thin, i / (float)parts));
        }
        shape.Tube(line, radii, sides, s => paint);
        return line;
    }

    // Low and wide: several crooked trunks from one foot, and a thin crown in flat layers, like an umbrella.
    private void Kwihi(float height)
    {
        int trunks = random.Next(2, 5);
        float turn = R(0f, 360f);
        Paint bark = Pick(Paint.BarkGrey, Paint.Bark);
        for (int i = 0; i < trunks; i++)
        {
            Vector3 outward = Around(turn + i * 360f / trunks + R(-25f, 25f));
            float reach = height * R(0.75f, 0.95f);
            List<Vector3> trunk = Limb(outward * 0.1f + Vector3.down * 0.35f, outward * R(0.45f, 0.8f) + Vector3.up, reach, height * R(0.032f, 0.045f), height * 0.018f, 5, 0.28f, 0.02f, bark);
            for (int b = 0; b < 3; b++)
            {
                Vector3 side = (Around(turn + i * 360f / trunks + (b - 1) * 55f + R(-15f, 15f)) + Vector3.up * R(0.25f, 0.6f)).normalized;
                List<Vector3> branch = Limb(trunk[3 + b % 3], side, height * R(0.3f, 0.42f), height * 0.016f, height * 0.006f, 3, 0.25f, 0.05f, bark, 4);
                Vector3 end = branch[branch.Count - 1];
                end.y = Mathf.Max(end.y, height * 0.56f);
                Layer(end + Vector3.up * height * 0.03f, height * R(0.36f, 0.48f), height * R(0.14f, 0.19f));
                for (int k = 0; k < 2; k++) Layer(end + Around(R(0f, 360f)) * height * R(0.14f, 0.22f) + Vector3.up * height * R(-0.03f, 0.08f), height * R(0.2f, 0.3f), height * R(0.09f, 0.14f));
                if (b != 1) Layer(Vector3.Lerp(end, trunk[5], 0.45f) + Vector3.up * height * R(0.06f, 0.13f), height * R(0.3f, 0.42f), height * R(0.13f, 0.18f));
            }
        }
    }

    private void Layer(Vector3 middle, float wide, float high) =>
        shape.Blob(middle, new Vector3(wide * R(0.85f, 1.15f), high, wide * R(0.85f, 1.15f)), 0, 0.24f, random, Pick(Paint.KwihiLight, Paint.KwihiLight, Paint.Kwihi), Paint.Kwihi, Paint.KwihiDark, R(0f, 360f));

    // Watapana: a short twisted trunk that gives in to the wind, and a crown combed flat behind it.
    private void Divi(float height)
    {
        List<Vector3> trunk = new List<Vector3> { Vector3.down * 0.35f };
        List<float> radii = new List<float> { height * 0.075f };
        int parts = 7;
        for (int i = 1; i <= parts; i++)
        {
            float t = i / (float)parts;
            trunk.Add(new Vector3(Mathf.Sin(t * 5f + height) * 0.13f * height * 0.4f, height * 0.72f * Mathf.Sin(t * 1.45f), height * 0.75f * t * t));
            radii.Add(height * Mathf.Lerp(0.062f, 0.028f, t));
        }
        shape.Tube(trunk, radii, 6, s => s % 3 == 0 ? Paint.BarkGrey : Paint.Bark);

        for (int side = -1; side <= 1; side++)
        {
            Vector3 way = new Vector3(side * 0.62f, 0.2f, 1f);
            List<Vector3> branch = Limb(trunk[side == 0 ? parts : parts - 1 - (side + 1) / 2], way, height * R(0.75f, 0.95f), height * 0.026f, height * 0.01f, 4, 0.14f, -0.02f, Paint.Bark, 4);
            for (int i = 1; i <= 4; i++)
            {
                float along = i / 4f, wide = height * Mathf.Lerp(0.52f, 0.34f, along);
                Vector3 size = new Vector3(wide * R(0.8f, 1f), height * Mathf.Lerp(0.2f, 0.1f, along), wide * 1.35f);
                shape.Blob(branch[i] + new Vector3(R(-0.1f, 0.1f), height * 0.07f, 0f), size, 0, 0.16f, random, Paint.DiviLight, Paint.Divi, Paint.DiviDark, R(-15f, 15f));
            }
        }
    }

    // The dense dark green trees along the real trail, with leaves almost down to the ground.
    private void Leafy(float height)
    {
        float turn = R(0f, 360f);
        for (int i = 0; i < 4; i++)
        {
            Vector3 outward = Around(turn + i * 90f + R(-20f, 20f));
            Limb(outward * 0.12f + Vector3.down * 0.35f, outward * R(0.3f, 0.6f) + Vector3.up, height * 0.7f, height * R(0.028f, 0.04f), height * 0.014f, 4, 0.2f, 0.03f, Pick(Paint.BarkDark, Paint.Bark));
        }
        Crown(Vector3.up * height * 0.6f, new Vector3(height * 0.98f, height * 0.78f, height * 0.94f), 24, height * 0.3f, Paint.LeafLight, Paint.Leaf, Paint.LeafDark);
    }

    // Many small clumps of leaves around a dark middle, with loose leaves that stick out.
    private void Crown(Vector3 middle, Vector3 size, int clumps, float clump, Paint light, Paint normal, Paint dark)
    {
        shape.Blob(middle, size * 0.72f, 0, 0.12f, random, normal, dark, dark, R(0f, 360f));
        float turn = R(0f, 360f);
        for (int i = 0; i < clumps; i++)
        {
            float up = Mathf.Lerp(0.95f, -0.72f, (i + 0.5f) / clumps);
            Vector3 way = Around(turn + i * 137.5f) * Mathf.Sqrt(1f - up * up) + Vector3.up * up;
            Vector3 at = middle + Vector3.Scale(way, size * 0.5f) * R(0.68f, 0.92f);
            float wide = clump * R(0.7f, 1.25f);
            shape.Blob(at, new Vector3(wide, wide * R(0.6f, 0.8f), wide), 0, 0.27f, random, random.Next(3) == 0 ? normal : light, random.Next(4) == 0 ? light : normal, dark, R(0f, 360f));
            for (int k = 0; k < 3; k++)
            {
                Vector3 leaf = (way + new Vector3(R(-0.9f, 0.9f), R(-0.5f, 0.7f), R(-0.9f, 0.9f))).normalized, side = Vector3.Cross(leaf, Around(R(0f, 360f)) + Vector3.up * 0.3f).normalized * wide * 0.13f;
                Vector3 foot = at + leaf * wide * 0.36f;
                shape.BothSides(foot - side, foot + side, foot + leaf * wide * R(0.3f, 0.5f), k == 0 ? light : normal);
            }
        }
    }

    // A dead tree: grey and without leaves.
    private void Bare(float height)
    {
        float turn = R(0f, 360f);
        for (int i = 0; i < 3; i++)
        {
            Vector3 outward = Around(turn + i * 120f + R(-30f, 30f));
            List<Vector3> trunk = Limb(outward * 0.08f + Vector3.down * 0.3f, outward * R(0.35f, 0.7f) + Vector3.up, height * R(0.8f, 1f), height * 0.034f, height * 0.01f, 5, 0.3f, 0f, Pick(Paint.BarkPale, Paint.BarkGrey));
            for (int b = 0; b < 4; b++) Limb(trunk[2 + b % 4], outward + Around(R(0f, 360f)) * 1.1f + Vector3.up * R(0.1f, 0.9f), height * R(0.25f, 0.4f), height * 0.013f, height * 0.004f, 3, 0.3f, 0f, Paint.BarkPale, 3);
        }
    }

    // Thorny: thin grey sticks with loose tufts of small leaves.
    private void Shrub(float height, bool dry)
    {
        int sticks = dry ? 9 : 7;
        float turn = R(0f, 360f);
        for (int i = 0; i < sticks; i++)
        {
            Vector3 outward = Around(turn + i * 360f / sticks + R(-20f, 20f));
            List<Vector3> stick = Limb(outward * 0.06f + Vector3.down * 0.15f, outward * R(0.4f, 1f) + Vector3.up, height * R(0.75f, 1.1f), 0.026f, 0.009f, 3, 0.25f, 0f, Pick(Paint.BarkPale, Paint.BarkGrey), 3);
            if (dry && i % 3 != 0) continue;
            for (int k = 0; k < 2; k++) shape.Blob(stick[2 + k] * R(0.85f, 1.05f) + Around(R(0f, 360f)) * height * 0.12f, new Vector3(R(0.2f, 0.32f), R(0.14f, 0.2f), R(0.2f, 0.32f)) * height, 0, 0.25f, random, Paint.ShrubLight, Paint.Shrub, Paint.ShrubDark);
            float size = height * R(0.32f, 0.5f);
            Paint light = dry ? Paint.ShrubLight : Pick(Paint.ShrubLight, Paint.KwihiLight), normal = dry ? Paint.Shrub : Pick(Paint.Shrub, Paint.Kwihi);
            shape.Blob(stick[3] * R(0.78f, 0.95f), new Vector3(size, size * R(0.5f, 0.75f), size), 0, 0.22f, random, light, normal, Paint.ShrubDark);
        }
        if (!dry) Crown(Vector3.up * height * 0.42f, new Vector3(height * 1.05f, height * 0.75f, height), 9, height * 0.36f, Paint.Kwihi, Paint.Shrub, Paint.ShrubDark);
    }

    // The one round bush beside the start of the trail.
    private void RoundBush()
    {
        for (int i = 0; i < 4; i++) Limb(Around(i * 90f) * 0.15f + Vector3.down * 0.3f, Around(i * 90f + 20f) * 0.5f + Vector3.up, 1.7f, 0.09f, 0.05f, 3, 0.15f, 0f, Paint.BarkDark);
        Crown(Vector3.up * 1.4f, new Vector3(4.4f, 3.1f, 4.3f), 46, 0.95f, Paint.LeafLight, Paint.Leaf, Paint.LeafDark);
    }

    // Kadushi: straight ribbed columns next to each other, all from one short trunk.
    private void Column(float height, int arms)
    {
        ColumnArm(Vector3.down * 0.3f, Vector3.zero, height, 0.17f);
        float turn = R(0f, 360f);
        for (int i = 0; i < arms; i++)
        {
            Vector3 outward = Around(turn + i * 360f / arms + R(-25f, 25f));
            float start = R(0.35f, 0.9f), away = R(0.32f, 0.6f);
            ColumnArm(Vector3.up * start, outward * away, height * R(0.55f, 0.95f), R(0.11f, 0.15f));
        }
    }

    private void ColumnArm(Vector3 from, Vector3 aside, float top, float radius)
    {
        List<Vector3> line = new List<Vector3> { from };
        List<float> radii = new List<float> { radius * 0.8f };
        if (aside != Vector3.zero)
        {
            line.Add(from + aside * 0.65f + Vector3.up * 0.12f); radii.Add(radius * 0.9f);
            line.Add(from + aside + Vector3.up * 0.42f); radii.Add(radius);
        }
        Vector3 foot = line[line.Count - 1];
        int parts = 3;
        for (int i = 1; i <= parts; i++)
        {
            float t = i / (float)parts;
            line.Add(new Vector3(foot.x + aside.x * 0.12f * t + R(-0.03f, 0.03f), Mathf.Lerp(foot.y, top, t), foot.z + aside.z * 0.12f * t + R(-0.03f, 0.03f)));
            radii.Add(radius * (i == parts ? 0.8f : R(0.95f, 1.08f)));
        }
        shape.Tube(line, radii, 12, s => s % 4 < 2 ? Paint.CactusLight : s % 4 == 2 ? Paint.Cactus : Paint.CactusDark, 0.26f, true);
    }

    // Tuna: flat pads growing out of each other.
    private void PricklyPear(int plants, float size, int generations)
    {
        for (int i = 0; i < plants; i++)
        {
            Vector3 at = i == 0 ? Vector3.zero : Around(R(0f, 360f)) * R(0.15f, 0.62f) * size * Mathf.Sqrt(plants) * 0.55f;
            Vector3 up = (Vector3.up + new Vector3(at.x, 0f, at.z) * 0.35f + new Vector3(R(-0.2f, 0.2f), 0f, R(-0.2f, 0.2f))).normalized;
            Pad(at + Vector3.down * 0.06f, up, R(0f, 360f), R(0.36f, 0.5f) * size, generations - (i > 2 ? 1 : 0));
        }
    }

    private void Pad(Vector3 foot, Vector3 up, float turn, float length, int generations)
    {
        Vector3 face = Vector3.ProjectOnPlane(Around(turn), up).normalized, side = Vector3.Cross(up, face);
        float wide = length * R(0.32f, 0.4f), thick = length * 0.09f;
        Vector3 middle = foot + up * length * 0.52f;
        Vector3[] rim = new Vector3[7];
        for (int i = 0; i < 7; i++)
        {
            float angle = (i + 0.5f) * Mathf.PI * 2f / 7f + Mathf.PI, narrow = Mathf.Cos(angle) < -0.5f ? 0.62f : 1f;
            rim[i] = middle + up * (Mathf.Cos(angle) * length * 0.53f) + side * (Mathf.Sin(angle) * wide * narrow);
        }
        bool old = random.Next(17) == 0;
        for (int i = 0; i < 7; i++)
        {
            Vector3 a = rim[i], b = rim[(i + 1) % 7];
            bool upper = Vector3.Dot((a + b) * 0.5f - middle, up) > 0f;
            shape.Facing(a, b, middle + face * thick, middle, old ? Paint.PadYellow : upper ? Paint.PadLight : Paint.Pad);
            shape.Facing(a, b, middle - face * thick, middle, old ? Paint.PadYellow : upper ? Paint.Pad : Paint.PadDark);
        }

        if (generations <= 1)
        {
            if (random.Next(7) != 0) return;
            Vector3 top = foot + up * length * 1.04f;
            shape.Blob(top, new Vector3(0.055f, 0.085f, 0.055f), 0, 0f, random, Paint.Fruit, Paint.Fruit, Paint.Fruit);
            if (random.Next(3) == 0) shape.Blob(top + up * 0.05f, new Vector3(0.1f, 0.05f, 0.1f), 0, 0.1f, random, Paint.Flower, Paint.Flower, Paint.Flower);
            return;
        }
        int children = random.Next(1, 4);
        for (int i = 0; i < children; i++)
        {
            float aside = children == 1 ? R(-0.4f, 0.4f) : Mathf.Lerp(-0.75f, 0.75f, i / (children - 1f)) + R(-0.15f, 0.15f);
            Vector3 start = middle + (up * Mathf.Cos(aside) * length * 0.48f + side * Mathf.Sin(aside) * wide * 0.9f);
            Pad(start, (up * 1f + side * aside * 0.9f + face * R(-0.35f, 0.35f) + Vector3.up * 0.35f).normalized, turn + R(-50f, 50f), length * R(0.78f, 0.98f), generations - 1);
        }
    }

    // A small round cactus with a red cap.
    private void Melon(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 at = i == 0 ? Vector3.zero : Around(i * 140f) * 0.3f;
            float size = i == 0 ? 0.16f : R(0.09f, 0.13f);
            Vector3[] line = { at + Vector3.down * size * 0.4f, at + Vector3.up * size * 0.35f, at + Vector3.up * size * 1.15f, at + Vector3.up * size * 1.6f };
            shape.Tube(line, new[] { size * 0.7f, size, size * 0.86f, size * 0.4f }, 12, s => s % 2 == 0 ? Paint.CactusLight : Paint.Cactus, 0.2f);
            shape.Tube(new[] { at + Vector3.up * size * 1.5f, at + Vector3.up * size * 2.05f }, new[] { size * 0.42f, size * 0.34f }, 7, s => s % 2 == 0 ? Paint.MelonCap : Paint.Fruit);
        }
    }

    private void Aloe(float size, bool agave)
    {
        int leaves = agave ? 15 : 11;
        for (int i = 0; i < leaves; i++)
        {
            float around = i * 137.5f, steep = Mathf.Lerp(0.35f, 1.9f, i / (float)leaves);
            Vector3 outward = Around(around), way = (outward + Vector3.up * steep).normalized, side = Vector3.Cross(Vector3.up, outward) * size * 0.11f;
            Vector3 foot = outward * size * 0.07f, bend = foot + way * size * 0.55f, tip = bend + (way + Vector3.up * 0.35f).normalized * size * 0.5f, below = bend - Vector3.Cross(side.normalized, way) * size * -0.05f;
            Vector3 inside = below + (Vector3.down + outward * 0.2f) * size;
            shape.Facing(foot - side, bend - side * 0.9f, below, inside + Vector3.up * size * 2f, Paint.Aloe);
            shape.Facing(foot + side, bend + side * 0.9f, below, inside + Vector3.up * size * 2f, Paint.Aloe);
            shape.BothSides(foot - side, foot + side, below, Paint.Aloe);
            shape.BothSides(bend - side * 0.9f, tip, below, Paint.AloeLight);
            shape.BothSides(bend + side * 0.9f, tip, below, i % 3 == 0 ? Paint.AloeTip : Paint.Aloe);
            shape.BothSides(foot - side, bend - side * 0.9f, below, Paint.AloeLight);
            shape.BothSides(foot + side, bend + side * 0.9f, below, Paint.Aloe);
        }
    }

    // A dead branch on the ground.
    private void Branch()
    {
        List<Vector3> main = Limb(new Vector3(-0.8f, 0.04f, 0f), new Vector3(1f, 0.05f, R(-0.2f, 0.2f)), R(1.5f, 2.3f), 0.05f, 0.014f, 5, 0.18f, 0f, Paint.BarkPale, 4);
        for (int i = 1; i < 5; i++) Limb(main[i], new Vector3(0.7f, R(0.1f, 0.7f), i % 2 == 0 ? 0.9f : -0.9f), R(0.35f, 0.75f), 0.022f, 0.006f, 3, 0.25f, 0f, Paint.BarkPale, 3);
    }

    // ---- The spooky trail ----

    // An old twisted kwihi that leans over the path, to its own +Z. Its crown hangs above the middle of the path, and
    // the one from the other side meets it there. Dead ones only have claws.
    private void Arch(float height, bool dead)
    {
        const float reach = 2.9f;
        int parts = 8;
        float twist = R(0f, 6f), wobble = R(0.16f, 0.26f);
        Paint bark = dead ? Paint.BarkPale : Pick(Paint.BarkGrey, Paint.Bark, Paint.BarkDark);
        for (int trunkIndex = 0; trunkIndex < 2; trunkIndex++)
        {
            bool main = trunkIndex == 0;
            float tall = main ? height : height * 0.86f, aside = main ? 0f : R(0.7f, 1.1f) * (random.Next(2) * 2 - 1);
            List<Vector3> trunk = new List<Vector3>();
            List<float> radii = new List<float>();
            for (int i = 0; i <= parts; i++)
            {
                float t = i / (float)parts, bent = Mathf.Pow(t, 1.5f);
                trunk.Add(new Vector3(Mathf.Sin(t * 7f + twist + trunkIndex) * wobble * Mathf.Min(1f, t * 3f) + aside * t, tall * Mathf.Sin(t * 1.5f) - 0.35f * (1f - t), reach * bent * (main ? 1f : 0.75f) + Mathf.Cos(t * 8f + twist) * 0.1f * Mathf.Min(1f, t * 3f)));
                radii.Add(Mathf.Lerp(main ? 0.19f : 0.12f, 0.05f, Mathf.Sqrt(t)));
            }
            shape.Tube(trunk, radii, 6, s => s % 3 == 0 && !dead ? Paint.BarkGrey : bark);

            for (int b = 0; b < (main ? 6 : 4); b++)
            {
                Vector3 from = trunk[Mathf.Min(parts, 4 + b % 5)], way = new Vector3((b % 2 == 0 ? 1f : -1f) * R(0.5f, 1.1f), R(0.05f, 0.5f), R(0.1f, 1f));
                List<Vector3> branch = Limb(from, way, R(0.9f, 1.5f), 0.045f, 0.014f, 4, 0.34f, 0.02f, bark, 4);
                Vector3 end = branch[branch.Count - 1];
                if (dead)
                {
                    for (int k = 0; k < 3; k++) Limb(branch[2 + k % 3], new Vector3(R(-1f, 1f), R(-0.5f, 0.5f), R(-0.4f, 1f)), R(0.35f, 0.7f), 0.016f, 0.004f, 3, 0.4f, -0.04f, bark, 3);
                    continue;
                }
                for (int k = 0; k < 2; k++)
                {
                    Vector3 middle = Vector3.Lerp(end, branch[1], k * 0.6f) + new Vector3(R(-0.2f, 0.2f), R(0.05f, 0.25f), R(-0.2f, 0.2f));
                    middle.y = Mathf.Max(middle.y, 2.65f);
                    float wide = R(0.85f, 1.35f);
                    shape.Blob(middle, new Vector3(wide, R(0.32f, 0.5f), wide * R(0.8f, 1.1f)), 0, 0.26f, random, Paint.GloomLight, Paint.Gloom, Paint.GloomDark, R(0f, 360f));
                }
                // Thin dry twigs that hang down.
                if (end.y > 2.5f && b % 2 == 0) Limb(end, new Vector3(R(-0.3f, 0.3f), -1f, R(-0.3f, 0.3f)), R(0.35f, 0.6f), 0.014f, 0.004f, 3, 0.3f, 0f, Paint.BarkGrey, 3);
            }
        }
    }

    // Two bushes that grew together, with a dark narrow gap between them. Its own +Z leads inside.
    private void Gap()
    {
        void Leaves(float x, float y, float z, float size, bool deep) => shape.Blob(new Vector3(x + R(-0.06f, 0.06f), y, z + R(-0.12f, 0.12f)), new Vector3(size, size * 0.86f, size * 1.05f), 0, 0.14f, random,
            deep ? Paint.Gloom : Pick(Paint.LeafLight, Paint.Leaf, Paint.ShrubLight), deep ? Paint.GloomDark : Pick(Paint.Leaf, Paint.Kwihi), deep ? Paint.GloomDark : Paint.LeafDark, R(0f, 360f));
        for (int row = 0; row < 5; row++)
        {
            float z = 0.55f + row * 0.75f, open = 0.52f - row * 0.03f;
            bool deep = row > 0;
            foreach (float side in new[] { -1f, 1f })
            {
                Leaves(side * (open + 0.58f), 0.42f, z, R(1.1f, 1.2f), deep);
                Leaves(side * (open + 0.5f), 1.12f, z + 0.15f, R(1f, 1.12f), deep);
                Leaves(side * (open + 0.44f), 1.8f, z, R(0.98f, 1.1f), deep);
                if (row % 2 == 0) Leaves(side * (open + 1.25f), R(0.7f, 1.3f), z + 0.2f, R(1.3f, 1.5f), false);
                Limb(new Vector3(side * (open + 0.7f), -0.2f, z), new Vector3(-side * 0.12f, 1f, R(-0.2f, 0.2f)), 2.2f, 0.05f, 0.02f, 4, 0.2f, 0f, Paint.BarkDark, 4);
            }
            Leaves(R(-0.15f, 0.15f), 2.5f + row * 0.05f, z, R(1.25f, 1.4f), deep);
            Leaves(-0.75f, 2.45f, z + 0.3f, R(1.1f, 1.3f), false);
            Leaves(0.75f, 2.4f, z + 0.3f, R(1.1f, 1.3f), false);
        }
        // Nothing but darkness at the end of it.
        shape.Box(new Vector3(0f, 1.3f, 4f), new Vector3(2.2f, 3.2f, 0.2f), Paint.GloomDark);
        // Twigs that hang into the gap.
        for (int i = 0; i < 5; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            List<Vector3> twig = Limb(new Vector3(side * 0.55f, R(1.3f, 2.1f), 0.35f + i * 0.2f), new Vector3(-side, R(-0.5f, 0.1f), R(-0.4f, 0.2f)), R(0.35f, 0.55f), 0.014f, 0.005f, 3, 0.3f, -0.05f, Paint.BarkGrey, 3);
            shape.Blob(twig[3], new Vector3(0.2f, 0.13f, 0.2f), 0, 0.25f, random, Paint.LeafLight, Paint.Leaf, Paint.LeafDark);
        }
    }

    // What is left of a big tree: a grey twisted trunk with a few bent claws.
    private void Snag(float height)
    {
        float lean = R(0f, 360f);
        List<Vector3> trunk = Limb(Vector3.down * 0.35f, Around(lean) * R(0.1f, 0.35f) + Vector3.up, height, 0.2f, 0.05f, 7, 0.24f, 0.05f, Paint.BarkPale, 6);
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = Around(lean + i * 137f) * 1.1f + Vector3.up * R(-0.05f, 0.7f);
            List<Vector3> claw = Limb(trunk[3 + i % 5], way, height * R(0.22f, 0.4f), 0.055f, 0.012f, 4, 0.42f, 0.07f, i % 2 == 0 ? Paint.BarkGrey : Paint.BarkPale, 4);
            for (int k = 0; k < 2; k++) Limb(claw[2 + k], way + Around(R(0f, 360f)) * 1.2f, height * R(0.08f, 0.16f), 0.016f, 0.004f, 2, 0.4f, 0f, Paint.BarkPale, 3);
        }
        for (int i = 0; i < 4; i++) Limb(Vector3.up * 0.12f, Around(lean + i * 90f + R(-20f, 20f)) + Vector3.down * 0.3f, R(0.4f, 0.7f), 0.09f, 0.03f, 3, 0.2f, 0f, Paint.BarkGrey, 4);
    }

    // Roots across the path, along their own X.
    private void Root()
    {
        for (int i = 0; i < 3; i++)
        {
            List<Vector3> line = new List<Vector3>();
            List<float> radii = new List<float>();
            float at = (i - 1) * 0.28f + R(-0.08f, 0.08f), bend = R(0f, 6f);
            for (int k = 0; k <= 7; k++)
            {
                float t = k / 7f;
                line.Add(new Vector3((t - 0.5f) * R(2.1f, 2.3f), 0.035f - 0.1f * Mathf.Pow(Mathf.Abs(t - 0.5f) * 2f, 3f), at + Mathf.Sin(t * 5f + bend) * 0.13f));
                radii.Add(Mathf.Lerp(0.065f, 0.025f, t) * R(0.85f, 1.15f));
            }
            shape.Tube(line, radii, 5, s => i == 1 ? Paint.BarkGrey : Paint.Bark);
        }
    }

    // Flat rocks that lie across the path like a stair.
    private void Step()
    {
        float x = -0.75f;
        for (int i = 0; i < 3; i++)
        {
            float wide = R(0.5f, 0.75f);
            shape.Blob(new Vector3(x + wide * 0.4f, -0.02f, R(-0.1f, 0.1f)), new Vector3(wide, 0.17f, R(0.4f, 0.55f)), 1, 0.12f, random, Paint.RockLight, Paint.Rock, Paint.RockDark, R(-15f, 15f));
            x += wide * 0.85f;
        }
    }

    // A dead tree that fell across, along its own X.
    private void Fallen(float length)
    {
        List<Vector3> trunk = Limb(new Vector3(-length * 0.5f, 0.22f, 0f), new Vector3(1f, 0.06f, 0f), length, 0.2f, 0.09f, 6, 0.07f, 0f, Paint.BarkGrey, 6);
        for (int i = 1; i < 7; i++)
        {
            List<Vector3> branch = Limb(trunk[i], new Vector3(R(0.2f, 0.9f), R(0.5f, 1.3f), i % 2 == 0 ? 0.8f : -0.8f), R(0.9f, 1.5f), 0.06f, 0.012f, 4, 0.32f, 0.02f, i % 3 == 0 ? Paint.BarkGrey : Paint.BarkPale, 4);
            for (int k = 1; k < 4; k++) Limb(branch[k], new Vector3(R(-0.5f, 1f), R(0f, 1f), R(-1f, 1f)), R(0.3f, 0.6f), 0.02f, 0.005f, 3, 0.35f, 0f, Paint.BarkPale, 3);
        }
    }

    // The same tree, broken in the middle where people walk. Only a splintered piece still lies across, low enough to step over.
    private void BrokenTree()
    {
        const float gap = 0.95f;
        foreach (int side in new[] { -1, 1 })
        {
            float length = side < 0 ? 2.1f : 2.6f;
            List<Vector3> trunk = Limb(new Vector3(side * gap, side < 0 ? 0.24f : 0.13f, side * 0.12f), new Vector3(side, side < 0 ? 0.13f : 0.05f, side * 0.22f), length, side < 0 ? 0.22f : 0.18f, side < 0 ? 0.17f : 0.08f, 5, 0.06f, 0f, Paint.BarkGrey, 7);
            // Splinters at the break.
            for (int k = 0; k < 5; k++) Limb(trunk[0] + new Vector3(0f, R(-0.1f, 0.12f), R(-0.12f, 0.12f)), new Vector3(-side, R(-0.1f, 0.35f), R(-0.3f, 0.3f)), R(0.1f, 0.26f), 0.045f, 0.004f, 1, 0f, 0f, Paint.BarkPale, 4);
            for (int i = 1; i < 6; i++)
            {
                List<Vector3> branch = Limb(trunk[i], new Vector3(side * R(0.4f, 1.1f), R(0.5f, 1.3f), i % 2 == 0 ? 0.8f : -0.8f), R(0.9f, 1.5f), 0.06f, 0.012f, 4, 0.3f, 0.02f, i % 3 == 0 ? Paint.BarkGrey : Paint.BarkPale, 4);
                for (int k = 1; k < 4; k++) Limb(branch[k], new Vector3(side * R(0f, 1f), R(0f, 1f), R(-1f, 1f)), R(0.3f, 0.6f), 0.02f, 0.005f, 3, 0.35f, 0f, Paint.BarkPale, 3);
            }
        }
        Limb(new Vector3(-0.62f, 0.03f, 0.2f), new Vector3(1f, 0.02f, -0.25f), 1.25f, 0.075f, 0.05f, 3, 0.05f, 0f, Paint.BarkGrey, 6);
        for (int k = 0; k < 7; k++) Limb(new Vector3(R(-0.8f, 0.8f), 0.025f, R(-0.5f, 0.6f)), new Vector3(R(-1f, 1f), 0.05f, R(-1f, 1f)), R(0.12f, 0.32f), 0.018f, 0.008f, 1, 0f, 0f, Paint.BarkPale, 3);
    }

    // What brushes past the eyes in the bushes, along its own X.
    internal static LowPoly Twig(System.Random random)
    {
        float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
        LowPoly twig = new LowPoly();
        Vector3[] line = { new Vector3(-0.32f, 0f, 0f), new Vector3(-0.1f, 0.03f, 0.01f), new Vector3(0.12f, 0.01f, -0.01f), new Vector3(0.34f, 0.05f, 0f) };
        twig.Tube(line, new[] { 0.009f, 0.007f, 0.005f, 0.003f }, 3, s => Paint.Bark);
        for (int i = 0; i < 13; i++)
        {
            float along = i / 12f;
            Vector3 foot = Vector3.Lerp(line[0], line[3], 0.1f + along * 0.9f), way = new Vector3(R(0.3f, 0.9f), i % 2 == 0 ? 1f : -1f, R(-0.6f, 0.6f)).normalized;
            Vector3 side = Vector3.Cross(way, new Vector3(R(-0.3f, 0.3f), 0f, 1f)).normalized * R(0.028f, 0.042f);
            float size = R(0.11f, 0.17f);
            Vector3 middle = foot + way * size * 0.5f, tip = foot + way * size;
            twig.BothSides(foot, middle + side, tip, i % 3 == 0 ? Paint.LeafLight : Paint.Leaf);
            twig.BothSides(foot, tip, middle - side, i % 3 == 1 ? Paint.LeafDark : Paint.Leaf);
        }
        return twig;
    }

    // Loose stones on the path, half in the sand.
    private void Pebbles()
    {
        int count = random.Next(8, 14);
        for (int i = 0; i < count; i++)
        {
            float size = Mathf.Lerp(0.022f, 0.085f, Mathf.Pow(R(0f, 1f), 2.2f)), high = size * R(0.28f, 0.6f), turn = R(0f, 360f), stretch = R(0.65f, 1f);
            Vector3 at = Around(R(0f, 360f)) * Mathf.Sqrt(R(0f, 1f)) * 0.42f, lean = new Vector3(R(-0.3f, 0.3f), 0f, R(-0.3f, 0.3f)) * size;
            Paint light = Pick(Paint.RockLight, Paint.Gravel, Paint.PathPaleLight), side = Pick(Paint.Rock, Paint.GravelDark, Paint.RockLight);
            int corners = random.Next(5, 7);
            Vector3[] low = new Vector3[corners], top = new Vector3[corners];
            for (int k = 0; k < corners; k++)
            {
                Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.Scale(Around((k + R(-0.25f, 0.25f)) * 360f / corners), new Vector3(1f, 1f, stretch));
                low[k] = at + way * size * 1.12f + Vector3.down * 0.1f;
                top[k] = at + lean * 0.5f + way * size * R(0.45f, 0.72f) + Vector3.up * high * R(0.6f, 1.1f);
            }
            Vector3 middle = at + Vector3.up * high * 0.3f;
            for (int k = 0; k < corners; k++)
            {
                int next = (k + 1) % corners;
                shape.Quad(low[k], low[next], top[next], top[k], middle, side);
                shape.Facing(top[k], top[next], at + lean * 0.5f + Vector3.up * high * 1.15f, middle, light);
            }
        }
    }

    private void Boulder(float size)
    {
        shape.Blob(Vector3.up * size * 0.28f, new Vector3(size * R(1.2f, 1.6f), size * R(0.95f, 1.2f), size * R(1f, 1.4f)), 1, 0.12f, random, Paint.RockLight, Paint.Rock, Paint.RockDark);
        shape.Blob(new Vector3(size * 0.62f, size * 0.12f, size * R(-0.4f, 0.4f)), new Vector3(size * 0.7f, size * 0.5f, size * 0.6f), 0, 0.14f, random, Paint.RockLight, Paint.Rock, Paint.RockDark);
    }
}
