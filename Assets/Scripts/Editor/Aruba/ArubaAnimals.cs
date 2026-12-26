using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = ArubaPlants.Kind;
using Object = UnityEngine.Object;
using Paint = ArubaLayout.Paint;

// The animals of Aruba: the models of the shoco, the ground dove and the lizard, and where they live. The builders of the
// parking lot and the trail say where; how they behave is in Assets/Scripts/Animals.
internal abstract partial class ArubaBuilder
{
    private AnimalPlaces animals;
    private System.Random animalLuck;
    private readonly Dictionary<string, Mesh> parts = new Dictionary<string, Mesh>();

    protected AnimalPlaces MakeAnimals(ArubaDay day)
    {
        animalLuck = new System.Random(77);
        animals = new GameObject("Animals").AddComponent<AnimalPlaces>();
        animals.transform.SetParent(root, false);
        animals.field = file;
        animals.day = day;
        animals.player = Object.FindAnyObjectByType<PlayerMovement>();
        return animals;
    }

    // ---- Where doves can land ----

    // Open spots, not too close together, without a leaf above them.
    protected void FindLandings(System.Func<Vector2, bool> allowed)
    {
        List<Vector3> found = new List<Vector3>();
        foreach (Vector3 place in root.GetComponentInChildren<WalkableArea>().places)
        {
            Vector2 at = new Vector2(place.x, place.z);
            if (!allowed(at) || found.Any(f => (f - place).sqrMagnitude < 5f)) continue;
            // They walk about on the ground, so nothing may lie there either.
            bool free = !plants.Any(p => (p.at - at).magnitude < 0.6f + (p.kind == Kind.Pebbles ? 0f : p.kind == Kind.Root || p.kind == Kind.Step || p.kind == Kind.Fallen ? 1.3f : Room(p.kind) * 0.4f * p.size));
            int column = Mathf.FloorToInt(at.x - file.land.xMin), row = Mathf.FloorToInt(at.y - file.land.yMin);
            if (column >= 0 && row >= 0 && column < file.columns && row * file.columns + column < file.tops.Length && file.tops[row * file.columns + column] > place.y + 0.6f) free = false;
            if (free) found.Add(place);
        }
        animals.landings = found.ToArray();
    }

    protected void MakeFlock(Vector2 near, int count)
    {
        if (animals.landings.Length == 0) return;
        Vector3 spot = animals.landings.OrderBy(p => (new Vector2(p.x, p.z) - near).sqrMagnitude).First();
        DoveFlock flock = new GameObject("Ground Doves").AddComponent<DoveFlock>();
        flock.transform.SetParent(animals.transform, false);
        flock.transform.position = spot;
        flock.places = animals;
        flock.doves = Enumerable.Range(0, count).Select(i =>
        {
            float around = i * 360f / count * Mathf.Deg2Rad;
            Vector3 at = Drop(new Vector2(spot.x + Mathf.Sin(around) * 0.55f, spot.z + Mathf.Cos(around) * 0.55f));
            return MakeDove(flock.transform, at, (float)animalLuck.NextDouble() * 360f);
        }).ToArray();
    }

    // ---- Shocos ----

    protected Shoco MakeShoco(string name, Vector3 at, Quaternion turn, float size, bool ducks)
    {
        GameObject bird = new GameObject(name);
        bird.transform.SetParent(animals.transform, false);
        bird.transform.SetPositionAndRotation(at, turn);
        bird.transform.localScale = Vector3.one * size;
        Shoco shoco = bird.AddComponent<Shoco>();
        shoco.ducks = ducks;
        shoco.foldedWing = new Vector3(-0.1f, -1f, -0.42f);
        shoco.calls = LoadSounds("Shoco");
        shoco.alarms = LoadSounds("Chatter");
        Parts(shoco, "Shoco", 0.13f, new Vector3(0f, 0.15f, 0.012f), new Vector3(0.066f, 0.11f, 0.02f), 0.035f, ShocoBody, ShocoHead, ShocoEyelids, s => WingShape(s, 0.27f, 0.105f, Paint.ShocoBack, Paint.ShocoSpot, 9), ShocoLeg);
        return shoco;
    }

    private GroundDove MakeDove(Transform parent, Vector3 at, float turn)
    {
        GameObject bird = new GameObject("Ground Dove");
        bird.transform.SetParent(parent, false);
        bird.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
        bird.transform.localScale = Vector3.one * (1.65f + 0.2f * (float)animalLuck.NextDouble());
        GroundDove dove = bird.AddComponent<GroundDove>();
        dove.foldedWing = new Vector3(-0.08f, -0.2f, -1f);
        dove.whirrs = LoadSounds("Whirr");
        Parts(dove, "Dove", 0.036f, new Vector3(0f, 0.052f, 0.05f), new Vector3(0.034f, 0.042f, 0.03f), 0.016f, DoveBody, DoveHead, null, s => WingShape(s, 0.115f, 0.058f, Paint.DoveBack, Paint.DoveSpot, 5), DoveLeg);
        return dove;
    }

    private void Parts(ArubaBird bird, string name, float hips, Vector3 neck, Vector3 shoulder, float stance, System.Action<LowPoly> body, System.Action<LowPoly> head, System.Action<LowPoly> eyelids, System.Action<LowPoly> wing, System.Action<LowPoly> leg)
    {
        bird.places = animals;
        AudioSource voice = bird.gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.minDistance = 2.5f;
        voice.maxDistance = 45f;
        voice.dopplerLevel = 0f;
        bird.voice = voice;

        bird.legs = new GameObject("Legs").transform;
        bird.legs.SetParent(bird.transform, false);
        bird.legs.localPosition = Vector3.up * hips;
        foreach (int side in new[] { -1, 1 }) Part(name + " Leg", bird.legs, new Vector3(side * stance, 0f, 0f), leg);
        bird.body = Part(name + " Body", bird.transform, Vector3.up * hips, body);
        bird.head = Part(name + " Head", bird.body, neck, head);
        if (eyelids != null)
        {
            bird.eyelids = Part(name + " Eyelids", bird.head, Vector3.zero, eyelids);
            bird.eyelids.gameObject.SetActive(false);
        }
        bird.rightWing = Part(name + " Wing", bird.body, shoulder, wing);
        bird.leftWing = Part(name + " Left Wing", bird.body, Vector3.Scale(shoulder, new Vector3(-1f, 1f, 1f)), s =>
        {
            LowPoly right = new LowPoly();
            wing(right);
            s.AddMirrored(right);
        });
        foreach (Transform one in new[] { bird.rightWing, bird.leftWing })
        {
            float to = one == bird.rightWing ? 1f : -1f;
            Quaternion folded = bird.Folded;
            one.localRotation = new Quaternion(folded.x, folded.y * to, folded.z * to, folded.w);
            one.localScale = new Vector3(0.72f, 1f, 0.8f);
        }
    }

    // Every animal of a kind has the same models.
    private Transform Part(string name, Transform parent, Vector3 at, System.Action<LowPoly> make)
    {
        if (!parts.TryGetValue(name, out Mesh mesh))
        {
            System.Random usual = animalLuck;
            animalLuck = new System.Random(name.Length * 31 + name[0]);
            LowPoly shape = new LowPoly();
            make(shape);
            parts[name] = mesh = Keep(shape, name);
            animalLuck = usual;
        }
        GameObject part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.transform.localPosition = at;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = world;
        return part.transform;
    }

    private static readonly int[] Both = { -1, 1 };

    // A small spot on an egg-shaped body.
    private static void Spot(LowPoly shape, Vector3 middle, Vector3 size, Vector3 way, float radius, Paint paint, int sides = 6)
    {
        way.Normalize();
        Vector3 at = middle + Vector3.Scale(way, size * 0.5f) * 1.0f, normal = new Vector3(way.x / size.x, way.y / size.y, way.z / size.z).normalized;
        Disc(shape, at, normal, radius, paint, sides);
    }

    private static void Disc(LowPoly shape, Vector3 at, Vector3 normal, float radius, Paint paint, int sides, float high = 1f)
    {
        Vector3 right = Vector3.Cross(Mathf.Abs(normal.y) < 0.95f ? Vector3.up : Vector3.forward, normal).normalized, up = Vector3.Cross(normal, right);
        Vector3 P(int i) => at + (right * Mathf.Cos(i * Mathf.PI * 2f / sides) + up * (Mathf.Sin(i * Mathf.PI * 2f / sides) * high)) * radius;
        for (int i = 1; i < sides - 1; i++) shape.Facing(P(0), P(i), P(i + 1), at - normal, paint);
    }

    private void ShocoBody(LowPoly s)
    {
        Vector3 middle = new Vector3(0f, 0.075f, 0f), size = new Vector3(0.155f, 0.215f, 0.15f);
        s.Blob(middle, size, 1, 0.03f, animalLuck, Paint.ShocoBack, Paint.ShocoBack, Paint.ShocoBack);
        s.Blob(middle + new Vector3(0f, -0.012f, 0.02f), new Vector3(0.128f, 0.17f, 0.125f), 1, 0.02f, animalLuck, Paint.ShocoFace, Paint.ShocoSpot, Paint.ShocoSpot);
        foreach (int side in Both) s.Blob(new Vector3(side * 0.035f, -0.018f, 0f), new Vector3(0.058f, 0.075f, 0.06f), 0, 0.05f, animalLuck, Paint.ShocoSpot, Paint.ShocoLeg, Paint.ShocoLeg);
        for (int i = 0; i < 34; i++)
        {
            float around = i * 137.5f * Mathf.Deg2Rad, up = Mathf.Lerp(0.72f, -0.4f, i / 33f);
            Vector3 way = new Vector3(Mathf.Sin(around) * Mathf.Sqrt(1f - up * up), up, Mathf.Cos(around) * Mathf.Sqrt(1f - up * up));
            // White on the back, and brown bars on the breast.
            if (way.z < 0.35f) Spot(s, middle, size, way, 0.0085f, Paint.ShocoSpot);
            else Spot(s, middle + new Vector3(0f, -0.004f, 0.017f), new Vector3(0.14f, 0.185f, 0.14f), way, 0.0095f, Paint.ShocoBack, 4);
        }
        s.Box(new Vector3(0f, 0.0f, -0.085f), new Vector3(0.062f, 0.012f, 0.085f), Paint.ShocoBack, Quaternion.Euler(-52f, 0f, 0f));
    }

    private void ShocoHead(LowPoly s)
    {
        Vector3 middle = new Vector3(0f, 0.045f, 0f), size = new Vector3(0.15f, 0.125f, 0.138f);
        s.Blob(middle, size, 1, 0.02f, animalLuck, Paint.ShocoBack, Paint.ShocoBack, Paint.ShocoBack);
        // The pale face with the brows that make it look stern.
        foreach (int side in Both)
        {
            s.Blob(new Vector3(side * 0.031f, 0.042f, 0.043f), new Vector3(0.066f, 0.074f, 0.05f), 1, 0.02f, animalLuck, Paint.ShocoSpot, Paint.ShocoSpot, Paint.ShocoSpot);
            Vector3 eye = new Vector3(side * 0.0325f, 0.045f, 0.0675f), ahead = new Vector3(side * 0.22f, 0f, 1f).normalized;
            Disc(s, eye, ahead, 0.0235f, Paint.ShocoPupil, 12);
            Disc(s, eye + ahead * 0.0012f, ahead, 0.0205f, Paint.ShocoEye, 12);
            Disc(s, eye + ahead * 0.0024f, ahead, 0.0105f, Paint.ShocoPupil, 10);
            Disc(s, eye + ahead * 0.0034f + new Vector3(0.004f, 0.005f, 0f), ahead, 0.003f, Paint.ShocoFace, 5);
            s.Box(new Vector3(side * 0.033f, 0.073f, 0.063f), new Vector3(0.056f, 0.0125f, 0.022f), Paint.ShocoFace, Quaternion.Euler(-8f, side * 16f, side * 17f));
        }
        s.Blob(new Vector3(0f, 0.003f, 0.048f), new Vector3(0.05f, 0.02f, 0.034f), 0, 0f, animalLuck, Paint.ShocoFace, Paint.ShocoFace, Paint.ShocoFace);
        Vector3 tip = new Vector3(0f, 0.012f, 0.0835f);
        Vector3[] beak = { new Vector3(-0.0085f, 0.036f, 0.064f), new Vector3(0f, 0.043f, 0.071f), new Vector3(0.0085f, 0.036f, 0.064f), new Vector3(0f, 0.018f, 0.062f) };
        for (int i = 0; i < 4; i++) s.Facing(beak[i], beak[(i + 1) % 4], tip, new Vector3(0f, 0.03f, 0.055f), Paint.Beak);
        for (int i = 0; i < 16; i++)
        {
            float around = i * 137.5f * Mathf.Deg2Rad, up = Mathf.Lerp(0.95f, 0.1f, i / 15f);
            Vector3 way = new Vector3(Mathf.Sin(around) * Mathf.Sqrt(1f - up * up), up, Mathf.Cos(around) * Mathf.Sqrt(1f - up * up));
            if (way.z < 0.5f) Spot(s, middle, size, way, 0.0062f, Paint.ShocoSpot);
        }
    }

    private void ShocoEyelids(LowPoly s)
    {
        foreach (int side in Both)
        {
            Vector3 ahead = new Vector3(side * 0.22f, 0f, 1f).normalized;
            Disc(s, new Vector3(side * 0.0325f, 0.045f, 0.0675f) + ahead * 0.0052f, ahead, 0.024f, Paint.ShocoSpot, 12);
        }
    }

    private void ShocoLeg(LowPoly s)
    {
        s.Tube(new[] { new Vector3(0f, 0.01f, 0f), new Vector3(0f, -0.06f, 0.004f), new Vector3(0f, -0.125f, 0f) }, new[] { 0.013f, 0.0085f, 0.0065f }, 5, _ => Paint.ShocoLeg);
        foreach (float a in new[] { -28f, 0f, 28f, 180f }) s.Box(new Vector3(0f, -0.1255f, 0f) + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.017f, new Vector3(0.0075f, 0.009f, 0.034f), Paint.ShocoLeg, Quaternion.Euler(0f, a, 0f));
    }

    // Along +X, with the front edge to +Z.
    private static void WingShape(LowPoly s, float length, float deep, Paint paint, Paint spots, int count)
    {
        Vector3 P(float x, float z, float y) => new Vector3(x * length, y * length, z * deep);
        Vector3[] front = { P(0f, 0.35f, 0f), P(0.42f, 0.5f, 0.05f), P(0.78f, 0.36f, 0.03f), P(1f, -0.05f, 0f) }, back = { P(0f, -0.55f, 0f), P(0.4f, -0.62f, 0f), P(0.72f, -0.5f, -0.01f), P(1f, -0.05f, 0f) };
        for (int i = 0; i < 3; i++)
        {
            s.BothSides(front[i], front[i + 1], back[i], paint);
            s.BothSides(front[i + 1], back[i + 1], back[i], paint);
        }
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(0.14f, 0.82f, i / (count - 1f)), z = i % 3 == 0 ? 0.12f : i % 3 == 1 ? -0.3f : -0.08f;
            Vector3 at = P(x, z, 0.055f);
            Disc(s, at, Vector3.up, deep * 0.085f, spots, 5);
        }
    }

    private void DoveBody(LowPoly s)
    {
        Vector3 middle = new Vector3(0f, 0.028f, -0.004f);
        s.Blob(middle, new Vector3(0.078f, 0.074f, 0.128f), 1, 0.02f, animalLuck, Paint.DoveBack, Paint.DoveBack, Paint.DoveBreast);
        s.Blob(middle + new Vector3(0f, -0.002f, 0.022f), new Vector3(0.071f, 0.07f, 0.085f), 1, 0.02f, animalLuck, Paint.DoveBreast, Paint.DoveBreast, Paint.DoveBreast);
        // Scales on the breast.
        for (int i = 0; i < 14; i++)
        {
            Vector3 way = new Vector3(Mathf.Lerp(-0.7f, 0.7f, i % 5 / 4f), 0.45f - 0.35f * (i / 5), 1f);
            Spot(s, middle + new Vector3(0f, -0.002f, 0.022f), new Vector3(0.072f, 0.071f, 0.086f), way, 0.0042f, Paint.DoveBack, 4);
        }
        s.Box(new Vector3(0f, 0.022f, -0.078f), new Vector3(0.034f, 0.009f, 0.052f), Paint.DoveBack, Quaternion.Euler(8f, 0f, 0f));
        s.Box(new Vector3(0f, 0.018f, -0.1f), new Vector3(0.036f, 0.008f, 0.014f), Paint.DoveSpot, Quaternion.Euler(8f, 0f, 0f));
    }

    private void DoveHead(LowPoly s)
    {
        s.Tube(new[] { new Vector3(0f, -0.022f, -0.016f), new Vector3(0f, 0.012f, 0f) }, new[] { 0.023f, 0.017f }, 7, _ => Paint.DoveBreast);
        Vector3 middle = new Vector3(0f, 0.022f, 0.005f), size = new Vector3(0.037f, 0.038f, 0.043f);
        s.Blob(middle, size, 1, 0.01f, animalLuck, Paint.DoveHead, Paint.DoveHead, Paint.DoveBreast);
        foreach (int side in Both)
        {
            Spot(s, middle, size * 1.02f, new Vector3(side, 0.15f, 0.45f), 0.0052f, Paint.DoveBeak, 8);
            Spot(s, middle, size * 1.05f, new Vector3(side, 0.15f, 0.45f), 0.0032f, Paint.ShocoPupil, 6);
        }
        s.Tube(new[] { new Vector3(0f, 0.018f, 0.022f), new Vector3(0f, 0.015f, 0.031f) }, new[] { 0.0052f, 0.0038f }, 5, _ => Paint.DoveBeak);
        s.Tube(new[] { new Vector3(0f, 0.015f, 0.031f), new Vector3(0f, 0.012f, 0.039f) }, new[] { 0.0038f, 0.001f }, 5, _ => Paint.ShocoPupil);
    }

    private void DoveLeg(LowPoly s)
    {
        s.Tube(new[] { new Vector3(0f, 0.008f, 0f), new Vector3(0f, -0.033f, 0.002f) }, new[] { 0.0038f, 0.0026f }, 4, _ => Paint.DoveLeg);
        foreach (float a in new[] { -30f, 0f, 30f, 180f }) s.Box(new Vector3(0f, -0.034f, 0f) + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.008f, new Vector3(0.003f, 0.0035f, 0.016f), Paint.DoveLeg, Quaternion.Euler(0f, a, 0f));
    }

    // ---- The burrow ----

    // A bank of sand with a dark hole, that looks to 'to'. An adult stands beside it, and young ones look out.
    protected void MakeBurrow(Vector2 at, Vector2 to, ArubaLayout look)
    {
        const int across = 34, deep = 30;
        const float width = 4.2f, depth = 3.4f;
        Quaternion turn = Quaternion.LookRotation(new Vector3(to.x - at.x, 0f, to.y - at.y));
        Vector3 middle = Drop(at);
        Color C(Paint paint) => look.colors[(int)paint];
        float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
        float High(float x, float z)
        {
            float round = Mathf.Sqrt(x * x / 3.4f + (z + 0.35f) * (z + 0.35f) / 1.7f), high = 0.95f * Ease(1.15f - round) + 0.12f * (Mathf.PerlinNoise(x * 1.7f + 9f, z * 1.7f + 4f) - 0.5f) * Ease(1.4f - round);
            // The shocos dug the front away; the loose sand lies in a fan before the hole.
            float dug = Ease((0.62f - Mathf.Abs(x)) / 0.3f) * Ease((z - 0.02f) / 0.2f);
            high = Mathf.Lerp(high, 0.05f, dug);
            return high + 0.07f * Ease(1f - new Vector2(x / 0.8f, (z - 1.05f) / 0.5f).magnitude);
        }
        LandMesh.Corner[] corners = new LandMesh.Corner[(across + 1) * (deep + 1)];
        for (int i = 0; i <= across; i++)
        {
            for (int k = 0; k <= deep; k++)
            {
                float x = (i / (float)across - 0.5f) * width + 0.05f * (Mathf.PerlinNoise(i * 0.7f, k * 0.7f) - 0.5f), z = (k / (float)deep - 0.5f) * depth;
                Vector3 there = middle + turn * new Vector3(x, 0f, z);
                float high = High(x, z), rim = Mathf.Min(Mathf.Min(i, across - i) / 5f, Mathf.Min(k, deep - k) / 5f);
                there.y = Drop(new Vector2(there.x, there.z)).y + (rim <= 0f ? -0.12f : high * Ease(rim) + 0.004f);
                bool isDug = Mathf.Abs(x) < 0.7f && z > 0f;
                corners[i * (deep + 1) + k] = new LandMesh.Corner { at = there, paint = Paint.Sand, sand = Color.Lerp(C(isDug ? Paint.DirtLight : Paint.PathPale), C(Paint.Dirt), 0.55f * Mathf.PerlinNoise(x * 1.3f + 3f, z * 1.3f)), path = 0.4f + 0.6f * Mathf.Clamp01(rim), loose = 0.25f };
            }
        }
        LandMesh bank = new LandMesh(corners);
        for (int i = 0; i < across; i++)
        {
            for (int k = 0; k < deep; k++)
            {
                int a = i * (deep + 1) + k, b = a + deep + 1;
                bank.Add(a, a + 1, b + 1, 0, 0f, Paint.Sand);
                bank.Add(a, b + 1, b, 0, 0f, Paint.Sand);
            }
        }
        bank.MakeNormals();
        Transform usual = groundParts;
        groundParts = new GameObject("Burrow").transform;
        groundParts.SetParent(root, false);
        ShowLand(bank, 0, "Bank", SurfaceType.Surface.Soil, true);
        Transform burrow = groundParts;
        groundParts = usual;

        // The hole, with clods of earth around it.
        float floor = 0.05f;
        LowPoly hole = new LowPoly();
        Vector3 mouth = new Vector3(0f, floor + 0.15f, 0.235f), facing = new Vector3(0f, 0.12f, 1f).normalized;
        Disc(hole, mouth, facing, 0.31f, Paint.Burrow, 14, 0.8f);
        for (int i = 0; i < 17; i++)
        {
            float around = Mathf.Lerp(-25f, 205f, i / 16f) * Mathf.Deg2Rad, big = 0.12f + 0.05f * (float)animalLuck.NextDouble();
            hole.Blob(mouth + new Vector3(Mathf.Cos(around) * 0.35f, Mathf.Sin(around) * 0.29f, -0.02f), new Vector3(big * 1.2f, big, big * 1.1f), 0, 0.15f, animalLuck, Paint.DirtLight, Paint.Dirt, Paint.DirtDark);
        }
        float ground = middle.y;
        Transform shown = Show(hole, "Hole", burrow).transform;
        shown.SetPositionAndRotation(new Vector3(middle.x, ground, middle.z), turn);

        Vector3 On(float x, float z, float sink)
        {
            Vector3 there = middle + turn * new Vector3(x, 0f, z);
            Physics.SyncTransforms();
            foreach (RaycastHit hit in Physics.RaycastAll(there + Vector3.up * 5f, Vector3.down, 12f).Where(h => h.transform.IsChildOf(burrow)).OrderBy(h => h.distance)) return hit.point + Vector3.down * sink;
            return there;
        }
        Shoco[] all =
        {
            MakeShoco("Shoco", On(-0.68f, 0.62f, 0f), turn * Quaternion.Euler(0f, -14f, 0f), 1.75f, false),
            MakeShoco("Young Shoco 1", On(-0.16f, 0.36f, 0.1f), turn * Quaternion.Euler(0f, -10f, 0f), 1.25f, true),
            MakeShoco("Young Shoco 2", On(0.15f, 0.42f, 0.06f), turn * Quaternion.Euler(0f, 12f, 0f), 1.3f, true),
        };
        foreach (Shoco one in all) one.family = all.Where(o => o != one).ToArray();
    }

    // High up on the cactus that was planted for it.
    protected void MakeTreeShoco(Vector2 near, Vector2 to)
    {
        Placed plant = plants.Where(p => p.kind == Kind.Column).OrderBy(p => (p.at - near).sqrMagnitude).First();
        Matrix4x4 stands = Matrix4x4.TRS(Drop(plant.at), Quaternion.Euler(0f, plant.turn, 0f), Vector3.one * plant.size);
        Vector3[] corners = meshes[plant.mesh].vertices.Select(v => stands.MultiplyPoint3x4(v)).ToArray();
        Vector3 top = corners.OrderByDescending(c => c.y).First();
        Shoco shoco = MakeShoco("Shoco On The Cactus", top + Vector3.down * 0.012f, Quaternion.LookRotation(new Vector3(to.x - top.x, 0f, to.y - top.z)), 1.9f, false);
        shoco.shy = 5.2f;
    }

    // ---- Lizards ----

    // One near each of these places: on a stone when there is one, otherwise on the warm sand. It hides under a bush.
    protected void MakeLizards(IEnumerable<Vector2> near, System.Func<Vector2, bool> allowed)
    {
        bool blue = true;
        foreach (Vector2 wanted in near)
        {
            Placed[] stones = plants.Where(p => (p.kind == Kind.Stone && p.size > 0.75f || p.kind == Kind.Boulder && p.size < 0.62f) && (p.at - wanted).sqrMagnitude < 36f && allowed(p.at)).OrderBy(p => (p.at - wanted).sqrMagnitude).ToArray();
            bool made = false;
            foreach (Placed stone in stones) if (made = TryLizard(stone.at, stone, blue)) break;
            for (int i = 0; i < 80 && !made; i++)
            {
                Vector2 at = wanted + new Vector2((float)animalLuck.NextDouble() - 0.5f, (float)animalLuck.NextDouble() - 0.5f) * (2f + i * 0.08f);
                made = allowed(at) && !plants.Any(p => (p.at - at).magnitude < (p.kind == Kind.Pebbles ? 0.8f : 0.2f + Room(p.kind) * 0.5f) * p.size) && TryLizard(at, null, blue);
            }
            if (made) blue = !blue;
            else Debug.LogWarning($"[Aruba] No good place for a lizard near {wanted}.");
        }
    }

    private bool TryLizard(Vector2 at, Placed? stone, bool blue)
    {
        bool Hard(Kind kind) => Room(kind) >= 1.3f && kind != Kind.Shrub && kind != Kind.DryShrub;
        foreach (Placed bush in plants.Where(p => (p.kind == Kind.Shrub || p.kind == Kind.DryShrub || p.kind == Kind.PricklyPear) && p.size > 0.6f).OrderBy(p => Mathf.Abs((p.at - at).magnitude - 2.6f)).Take(12))
        {
            float far = (bush.at - at).magnitude;
            if (far < 1.2f || far > 6f) continue;
            if (plants.Any(p => p.at != bush.at && p.at != at && Hard(p.kind) && ArubaGround.DistanceTo(new[] { at, bush.at }, p.at) < 0.5f)) continue;
            Vector2 way = (bush.at - at).normalized;
            List<Vector3> route = new List<Vector3>();
            Vector3 start = Drop(at);
            if (stone is Placed on)
            {
                if (!TopOf(on, at, out start)) continue;
                route.Add(start);
                route.Add(Drop(at + way * 0.55f * (on.kind == Kind.Boulder ? 1.6f : 0.55f) * on.size));
            }
            else route.Add(start);
            route.Add(Drop(bush.at));
            Lizard lizard = MakeLizard(start, Quaternion.Euler(0f, (float)animalLuck.NextDouble() * 360f, 0f), blue);
            lizard.route = route.ToArray();
            lizard.onStone = stone != null ? 1 : 0;
            return true;
        }
        return false;
    }

    private bool TopOf(Placed plant, Vector2 at, out Vector3 top)
    {
        GameObject test = new GameObject("Test");
        test.transform.SetPositionAndRotation(Drop(plant.at), Quaternion.Euler(0f, plant.turn, 0f));
        test.transform.localScale = Vector3.one * plant.size;
        MeshCollider skin = test.AddComponent<MeshCollider>();
        skin.sharedMesh = meshes[plant.mesh];
        Physics.SyncTransforms();
        bool found = skin.Raycast(new Ray(test.transform.position + Vector3.up * 5f, Vector3.down), out RaycastHit hit, 9f) && hit.normal.y > 0.8f;
        top = found ? hit.point : Vector3.zero;
        Object.DestroyImmediate(test);
        return found;
    }

    private Lizard MakeLizard(Vector3 at, Quaternion turn, bool blue)
    {
        string name = blue ? "Blue Lizard" : "Brown Lizard";
        GameObject made = new GameObject(name);
        made.transform.SetParent(animals.transform, false);
        made.transform.SetPositionAndRotation(at, turn);
        made.transform.localScale = Vector3.one * (blue ? 2.1f : 1.6f);
        Lizard lizard = made.AddComponent<Lizard>();
        lizard.places = animals;
        Paint light = blue ? Paint.LizardBlue : Paint.LizardBrown, back = blue ? Paint.LizardBack : Paint.LizardBrown, spots = blue ? Paint.LizardSpot : Paint.BarkDark;
        const float high = 0.017f;
        // It turns around the middle of its hips.
        lizard.chest = Part(name + " Body", made.transform, new Vector3(0f, high, -0.045f), s =>
        {
            Vector3[] line = { new Vector3(0f, 0f, -0.016f), new Vector3(0f, 0.001f, 0f), new Vector3(0f, 0.002f, 0.035f), new Vector3(0f, 0.002f, 0.07f), new Vector3(0f, 0.002f, 0.092f) };
            s.Tube(line, new[] { 0.009f, 0.012f, 0.0165f, 0.0145f, 0.0095f }, 8, i => Upper(i, 8) ? back : light, 0f, false, true);
            for (int i = 0; i < 26; i++)
            {
                float z = 0.002f + (i / 2) * 0.0072f, side = i % 2 * 2 - 1, up = 0.25f + 0.5f * (i / 2 % 3) / 2f;
                Vector3 way = new Vector3(side * Mathf.Sqrt(1f - up * up), up, 0f);
                Disc(s, new Vector3(0f, 0.002f, z) + way * Mathf.Lerp(0.0125f, 0.0163f, Mathf.Sin(Mathf.Clamp01(z / 0.085f) * Mathf.PI)), way, 0.0021f, spots, 5);
            }
        });
        lizard.head = Part(name + " Head", lizard.chest, new Vector3(0f, 0.003f, 0.09f), s =>
        {
            s.Tube(new[] { new Vector3(0f, 0f, -0.004f), new Vector3(0f, 0.001f, 0.012f), new Vector3(0f, 0f, 0.026f), new Vector3(0f, -0.002f, 0.037f) }, new[] { 0.0095f, 0.0118f, 0.0088f, 0.0036f }, 7, i => Upper(i, 7) ? back : light, 0f, true);
            foreach (int side in Both) s.Blob(new Vector3(side * 0.0088f, 0.0055f, 0.0165f), Vector3.one * 0.0052f, 0, 0f, animalLuck, Paint.ShocoPupil, Paint.ShocoPupil, Paint.ShocoPupil);
        });
        Transform Tail(string part, Transform parent, Vector3 where, float length, float thick, float thin) => Part(name + part, parent, where, s =>
            s.Tube(new[] { Vector3.forward * 0.004f, new Vector3(0f, -0.001f, -length) }, new[] { thick, thin }, 6, i => Upper(i, 6) ? back : light));
        lizard.tail = Tail(" Tail", made.transform, new Vector3(0f, high, -0.058f), 0.06f, 0.0092f, 0.0062f);
        lizard.tailMiddle = Tail(" Tail Middle", lizard.tail, new Vector3(0f, -0.001f, -0.058f), 0.065f, 0.0062f, 0.0036f);
        lizard.tailEnd = Tail(" Tail End", lizard.tailMiddle, new Vector3(0f, -0.002f, -0.063f), 0.08f, 0.0036f, 0.0008f);
        lizard.legs = new[] { (-1, 0.024f), (1, 0.024f), (-1, -0.045f), (1, -0.045f) }.Select(l => Part(name + (l.Item1 < 0 ? " Left" : " Right") + (l.Item2 > 0f ? " Arm" : " Leg"), made.transform, new Vector3(l.Item1 * 0.009f, high - 0.001f, l.Item2), s =>
        {
            float side = l.Item1, back2 = l.Item2 > 0f ? 0.004f : -0.008f;
            s.Tube(new[] { Vector3.zero, new Vector3(side * 0.018f, 0.002f, back2), new Vector3(side * 0.026f, -high + 0.003f, back2 + 0.008f) }, new[] { 0.0048f, 0.0036f, 0.0024f }, 5, _ => back);
            for (int i = -1; i <= 1; i++) s.Box(new Vector3(side * (0.029f + 0.002f * i), -high + 0.0025f, back2 + 0.012f + 0.003f * i), new Vector3(0.0018f, 0.0018f, 0.013f), back, Quaternion.Euler(0f, side * (35f + i * 28f), 0f));
        })).ToArray();
        return lizard;

        // The sides of a tube along z that look up.
        bool Upper(int i, int sides) => i == 0 || i == sides - 1;
    }
}
