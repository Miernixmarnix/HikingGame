using UnityEngine;
using Paint = ArubaLayout.Paint;

// The three parked cars. The nose of a car points to +Z.
internal static class ArubaCars
{
    // One slice of the lower body: how far forward, half the width, the underside, the widest line and the top.
    private struct Slice
    {
        public float z, half, low, middle, top;
        public Slice(float z, float half, float low, float middle, float top) { this.z = z; this.half = half; this.low = low; this.middle = middle; this.top = top; }
    }

    internal static LowPoly Make(ArubaLayout.CarModel model)
    {
        switch (model)
        {
            case ArubaLayout.CarModel.SuvGreen: return Suv();
            case ArubaLayout.CarModel.HatchbackLight: return Hatchback();
            default: return Pickup();
        }
    }

    private static LowPoly Suv()
    {
        LowPoly car = new LowPoly();
        Body(car, Paint.CarGreen, Paint.CarGreenDust, new Slice(-2.28f, 0.8f, 0.5f, 0.74f, 0.98f), new Slice(-2.14f, 0.92f, 0.38f, 0.78f, 1.08f), new Slice(0.75f, 0.94f, 0.36f, 0.78f, 1.08f), new Slice(1.95f, 0.9f, 0.4f, 0.76f, 1.0f), new Slice(2.22f, 0.76f, 0.5f, 0.72f, 0.88f));
        Cabin(car, Paint.CarGreen, 1.06f, 1.76f, -2.1f, 0.95f, -1.95f, 0.35f, 0.88f, 0.74f, 3);
        Wheels(car, 0.38f, 0.84f, 1.38f, -1.36f);
        Face(car, 2.2f, 0.7f, 0.8f, -2.27f, 0.82f);
        car.Box(new Vector3(0f, 0.52f, 2.2f), new Vector3(1.6f, 0.2f, 0.16f), Paint.Bumper);
        car.Box(new Vector3(0f, 0.52f, -2.25f), new Vector3(1.66f, 0.2f, 0.16f), Paint.Bumper);
        car.Box(new Vector3(0f, 0.98f, -2.36f), new Vector3(0.58f, 0.58f, 0.18f), Paint.Tire); // spare wheel
        foreach (int side in Sides) car.Box(new Vector3(side * 0.62f, 1.82f, -0.8f), new Vector3(0.05f, 0.06f, 1.9f), Paint.Bumper);
        return car;
    }

    private static LowPoly Hatchback()
    {
        LowPoly car = new LowPoly();
        Body(car, Paint.CarLight, Paint.CarLightDust, new Slice(-1.92f, 0.72f, 0.36f, 0.6f, 0.86f), new Slice(-1.8f, 0.83f, 0.26f, 0.62f, 0.94f), new Slice(0.6f, 0.84f, 0.24f, 0.62f, 0.92f), new Slice(1.6f, 0.8f, 0.26f, 0.6f, 0.78f), new Slice(1.9f, 0.62f, 0.34f, 0.54f, 0.66f));
        Cabin(car, Paint.CarLight, 0.92f, 1.47f, -1.84f, 1.05f, -1.45f, 0.12f, 0.79f, 0.6f, 2);
        Wheels(car, 0.3f, 0.76f, 1.2f, -1.18f);
        Face(car, 1.86f, 0.56f, 0.6f, -1.9f, 0.74f);
        car.Box(new Vector3(0f, 0.38f, 1.86f), new Vector3(1.2f, 0.12f, 0.12f), Paint.CarLightDust);
        car.Box(new Vector3(0f, 0.4f, -1.9f), new Vector3(1.4f, 0.14f, 0.12f), Paint.CarLightDust);
        return car;
    }

    private static LowPoly Pickup()
    {
        LowPoly car = new LowPoly();
        Body(car, Paint.CarRed, Paint.CarRedDust, new Slice(-2.6f, 0.86f, 0.46f, 0.7f, 0.72f), new Slice(-2.5f, 0.9f, 0.4f, 0.7f, 0.72f), new Slice(-0.62f, 0.9f, 0.38f, 0.7f, 0.72f));
        Body(car, Paint.CarRed, Paint.CarRedDust, new Slice(-0.62f, 0.9f, 0.38f, 0.74f, 1.04f), new Slice(1.05f, 0.9f, 0.38f, 0.74f, 1.02f), new Slice(2.2f, 0.87f, 0.4f, 0.72f, 0.96f), new Slice(2.46f, 0.74f, 0.48f, 0.68f, 0.84f));
        Cabin(car, Paint.CarRed, 1.02f, 1.7f, -0.6f, 1.2f, -0.45f, 0.5f, 0.84f, 0.7f, 2);

        // The bed: three sides around a dark floor.
        car.Box(new Vector3(0f, 0.735f, -1.6f), new Vector3(1.6f, 0.04f, 1.9f), Paint.Bumper);
        foreach (int side in Sides) car.Box(new Vector3(side * 0.85f, 0.88f, -1.6f), new Vector3(0.1f, 0.34f, 1.98f), Paint.CarRed);
        car.Box(new Vector3(0f, 0.88f, -2.55f), new Vector3(1.8f, 0.34f, 0.09f), Paint.CarRed);

        Wheels(car, 0.38f, 0.82f, 1.5f, -1.62f);
        Face(car, 2.44f, 0.68f, 0.76f, -2.6f, 0.8f);
        car.Box(new Vector3(0f, 0.5f, 2.46f), new Vector3(1.62f, 0.2f, 0.16f), Paint.Bumper);
        car.Box(new Vector3(0f, 0.5f, -2.64f), new Vector3(1.6f, 0.14f, 0.14f), Paint.Bumper);
        return car;
    }

    private static readonly int[] Sides = { -1, 1 };

    private static void Body(LowPoly car, Paint color, Paint dust, params Slice[] slices)
    {
        Vector3[] Corners(Slice s) => new[]
        {
            new Vector3(-s.half * 0.94f, s.low, s.z), new Vector3(-s.half, s.middle, s.z), new Vector3(-s.half * 0.93f, s.top, s.z),
            new Vector3(s.half * 0.93f, s.top, s.z), new Vector3(s.half, s.middle, s.z), new Vector3(s.half * 0.94f, s.low, s.z),
        };
        Vector3 Middle(Slice s) => new Vector3(0f, (s.low + s.top) * 0.5f, s.z);
        Paint[] paints = { dust, color, color, color, dust, Paint.Bumper };
        for (int i = 1; i < slices.Length; i++)
        {
            Vector3[] a = Corners(slices[i - 1]), b = Corners(slices[i]);
            Vector3 inside = (Middle(slices[i - 1]) + Middle(slices[i])) * 0.5f;
            for (int c = 0; c < 6; c++) car.Quad(a[c], a[(c + 1) % 6], b[(c + 1) % 6], b[c], inside, paints[c]);
        }
        foreach (int end in new[] { 0, slices.Length - 1 })
        {
            Vector3[] a = Corners(slices[end]);
            Vector3 inside = Middle(slices[end == 0 ? 1 : end - 1]);
            car.Quad(a[0], a[1], a[4], a[5], inside, dust);
            car.Quad(a[1], a[2], a[3], a[4], inside, color);
        }
    }

    // The part with the windows. The glass lies one centimeter on top of the painted metal.
    private static void Cabin(LowPoly car, Paint color, float low, float high, float back, float front, float roofBack, float roofFront, float halfLow, float halfHigh, int sideWindows)
    {
        Vector3 inside = new Vector3(0f, (low + high) * 0.5f, (roofBack + roofFront) * 0.5f);
        Vector3 P(int side, bool top, bool isFront) => new Vector3(side * (top ? halfHigh : halfLow), top ? high : low, top ? (isFront ? roofFront : roofBack) : (isFront ? front : back));
        car.Quad(P(-1, true, true), P(1, true, true), P(1, true, false), P(-1, true, false), inside, color);

        void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int windows, float edge) // a and b below, c above b, d above a
        {
            car.Quad(a, b, c, d, inside, color);
            Vector3 outward = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(outward, a - inside) < 0f) outward = -outward;
            Vector3 At(float x, float y) => Vector3.Lerp(Vector3.Lerp(a, b, x), Vector3.Lerp(d, c, x), y) + outward * 0.012f;
            float pillar = edge * 0.5f, room = (1f - edge * 2f - pillar * (windows - 1)) / windows;
            for (int i = 0; i < windows; i++)
            {
                float from = edge + i * (room + pillar);
                car.Quad(At(from, 0.1f), At(from + room, 0.1f), At(from + room, 0.88f), At(from, 0.88f), inside, Paint.Glass);
            }
        }
        foreach (int side in Sides) Side(P(side, false, false), P(side, false, true), P(side, true, true), P(side, true, false), sideWindows, 0.06f);
        Side(P(-1, false, true), P(1, false, true), P(1, true, true), P(-1, true, true), 1, 0.05f);
        Side(P(-1, false, false), P(1, false, false), P(1, true, false), P(-1, true, false), 1, 0.08f);
        foreach (int side in Sides) car.Box(new Vector3(side * (halfLow + 0.13f), low + 0.12f, front - 0.32f), new Vector3(0.18f, 0.13f, 0.09f), Paint.Bumper);
    }

    private static void Wheels(LowPoly car, float radius, float aside, float front, float back)
    {
        foreach (int side in Sides)
        {
            foreach (float z in new[] { front, back })
            {
                Vector3 inner = new Vector3(side * (aside - 0.12f), radius, z), outer = new Vector3(side * (aside + 0.12f), radius, z);
                car.Tube(new[] { inner, inner + Vector3.right * side * 0.17f }, new[] { radius * 1.16f, radius * 1.16f }, 12, s => Paint.Bumper, closed: true); // the dark wheel arch
                car.Tube(new[] { inner, outer }, new[] { radius, radius }, 12, s => Paint.Tire, closed: true);
                car.Tube(new[] { inner, outer + Vector3.right * side * 0.012f }, new[] { radius * 0.58f, radius * 0.5f }, 6, s => Paint.Hub);
            }
        }
    }

    // Lights, grille and the empty plates.
    private static void Face(LowPoly car, float front, float half, float frontHeight, float back, float backHeight)
    {
        foreach (int side in Sides)
        {
            car.Box(new Vector3(side * half * 0.8f, frontHeight, front - 0.03f), new Vector3(half * 0.42f, 0.13f, 0.14f), Paint.Headlight);
            car.Box(new Vector3(side * half * 1.02f, backHeight, back + 0.03f), new Vector3(0.14f, 0.22f, 0.12f), Paint.Taillight);
        }
        car.Box(new Vector3(0f, frontHeight - 0.01f, front - 0.02f), new Vector3(half * 0.95f, 0.12f, 0.13f), Paint.Bumper);
        car.Box(new Vector3(0f, backHeight - 0.24f, back - 0.09f), new Vector3(0.34f, 0.12f, 0.03f), Paint.Plate);
    }
}
