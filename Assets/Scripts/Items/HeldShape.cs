using UnityEngine;

// Keeps what is in the hand out of the ground, rocks, trees and everything else that is solid. The item is a rod with round
// ends. Every frame it is moved from the chest of the player, where there is always room, to where the hand wants it. What it
// meets on the way pushes the hand back or tilts the item, as little as possible. Nothing in the world feels any of it.
public static class HeldShape
{
    // The rod in the world, and what it may not touch of the player himself.
    public struct Rod
    {
        public Vector3 grip, from, to;      // from and to as seen from the grip, not turned yet
        public Quaternion turn;
        public float radius, hand;          // hand = half as thick as the hand around it

        public Vector3 From => grip + turn * from;
        public Vector3 To => grip + turn * to;
    }

    public struct Player
    {
        public Transform root;
        public Vector3 chest, eyes, shoulder;
        public float reach;                 // 0 = the arm doesn't matter
        public Vector3 bodyTop, bodyBottom; // the middle of the body
        public float bodyWide;
        public Leg[] legs;                  // null = they don't matter
    }

    // A thigh, a shin or a foot.
    public struct Leg
    {
        public Vector3 from, to;
        public float wide;
    }

    private const float BesideLegs = 0.03f;

    private const int Rounds = 7;
    private const float FreeEyes = 0.2f;    // as far as the near side of the view reaches in its corners
    private static readonly RaycastHit[] hits = new RaycastHit[24];

    // Moves and turns the rod until it is free, with this much air around it. Returns false when nothing was in the way.
    public static bool Free(ref Rod rod, in Player who, float air)
    {
        bool any = false;
        for (int round = 0; round < Rounds; round++)
        {
            bool moved = false;
            float hand = Mathf.Max(rod.hand, rod.radius) + air + 0.008f;
            if (Hits(who.chest, rod.grip, hand, who.root, out RaycastHit hit))
            {
                float deep = hand - Vector3.Dot(rod.grip - hit.point, hit.normal);
                if (deep > 0.0005f)
                {
                    rod.grip += hit.normal * deep;
                    moved = true;
                }
                // Still on the other side of something: back to where it is free.
                if (round >= Rounds - 3 && Hits(who.chest, rod.grip, hand, who.root, out hit)) rod.grip = who.chest + (rod.grip - who.chest).normalized * Mathf.Max(hit.distance - 0.002f, 0f);
            }
            moved |= FreeEnd(ref rod, rod.from, who.root, air) | FreeEnd(ref rod, rod.to, who.root, air);
            moved |= FreeOfPlayer(ref rod, who);
            if (!moved) break;
            any = true;
        }
        return any;
    }

    private static bool FreeEnd(ref Rod rod, Vector3 end, Transform root, float air)
    {
        Vector3 arm = rod.turn * end;
        if (arm.sqrMagnitude < 1e-6f) return false;
        if (!Hits(rod.grip, rod.grip + arm, rod.radius + air, root, out RaycastHit hit)) return false;
        float deep = rod.radius + air - Vector3.Dot(rod.grip + arm - hit.point, hit.normal);
        if (deep < 0.0005f) return false;
        Push(ref rod, arm, hit.normal * deep, 0.75f);
        return true;
    }

    // Pushes one place of the rod away: partly by turning it around the hand, as far as that helps, and the rest by moving the hand.
    private static void Push(ref Rod rod, Vector3 arm, Vector3 away, float turning)
    {
        Vector3 axis = Vector3.Cross(arm, away);
        float length = arm.magnitude, deep = away.magnitude, helps = axis.magnitude / Mathf.Max(length * deep, 1e-6f), part = turning * helps * helps;
        if (length > 0.02f && part > 0.01f)
        {
            float angle = Mathf.Min(deep * part / (length * helps), 0.5f);
            rod.turn = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axis.normalized) * rod.turn;
        }
        else part = 0f;
        rod.grip += away * (1f - part);
    }

    private static bool FreeOfPlayer(ref Rod rod, in Player who)
    {
        bool moved = false;
        // Not in his face, or it would be cut off by the view.
        Vector3 a = rod.From, b = rod.To, near = Closest(a, b, who.eyes), way = near - who.eyes;
        float missing = FreeEyes + rod.radius - way.magnitude;
        if (missing > 0.001f && way.sqrMagnitude > 1e-6f)
        {
            Push(ref rod, near - rod.grip, way.normalized * missing, 0.5f);
            moved = true;
        }
        // Not through his body.
        if (who.bodyWide > 0f)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = i == 0 ? rod.grip : i == 1 ? rod.From : rod.To, side = at - Closest(who.bodyBottom, who.bodyTop, at);
                float inside = who.bodyWide + (i == 0 ? rod.hand : rod.radius) - side.magnitude;
                if (inside < 0.001f || side.sqrMagnitude < 1e-6f) continue;
                Push(ref rod, at - rod.grip, side.normalized * inside, 0.6f);
                moved = true;
            }
        }
        // Not through his legs. It makes way to the right, because that is the hand that holds it.
        if (who.legs != null)
        {
            Vector3 right = who.root.right;
            foreach (Leg leg in who.legs)
            {
                Between(rod.From, rod.To, leg.from, leg.to, out Vector3 mine, out Vector3 his);
                Vector3 side = mine - his;
                float beside = Vector3.Dot(side, right), wide = leg.wide + rod.radius + BesideLegs, other = (side - right * beside).magnitude;
                if (other >= wide) continue;
                float inside = Mathf.Sqrt(wide * wide - other * other) - beside;
                if (inside < 0.001f) continue;
                Push(ref rod, mine - rod.grip, right * inside, 0.8f);
                moved = true;
            }
        }
        if (who.reach > 0f)
        {
            Vector3 arm = rod.grip - who.shoulder;
            if (arm.magnitude > who.reach + 0.0005f)
            {
                rod.grip = who.shoulder + arm.normalized * who.reach;
                moved = true;
            }
        }
        return moved;
    }

    public static Vector3 Closest(Vector3 a, Vector3 b, Vector3 to)
    {
        Vector3 way = b - a;
        float length = way.sqrMagnitude;
        return length < 1e-8f ? a : a + way * Mathf.Clamp01(Vector3.Dot(to - a, way) / length);
    }

    // The two places where two lines with an end come closest.
    public static void Between(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 onA, out Vector3 onB)
    {
        Vector3 u = a1 - a0, v = b1 - b0, w = a0 - b0;
        float a = Mathf.Max(Vector3.Dot(u, u), 1e-7f), b = Vector3.Dot(u, v), c = Mathf.Max(Vector3.Dot(v, v), 1e-7f), d = Vector3.Dot(u, w), e = Vector3.Dot(v, w), wide = a * c - b * b;
        float s = wide > 1e-7f ? Mathf.Clamp01((b * e - c * d) / wide) : 0f, t = Mathf.Clamp01((b * s + e) / c);
        s = Mathf.Clamp01((b * t - d) / a);
        onA = a0 + u * s;
        onB = b0 + v * t;
    }

    private static bool Hits(Vector3 from, Vector3 to, float radius, Transform root, out RaycastHit first)
    {
        first = default;
        Vector3 way = to - from;
        float length = way.magnitude;
        if (length < 1e-4f) return false;
        int count = Physics.SphereCastNonAlloc(from, radius, way / length, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        bool any = false;
        for (int i = 0; i < count; i++)
        {
            // Zero = it was in there already, and then the place that was hit isn't known.
            if (hits[i].distance <= 0f || any && hits[i].distance >= first.distance || !IsSolid(hits[i].collider, root)) continue;
            first = hits[i];
            any = true;
        }
        return any;
    }

    // Loose things that can be picked up don't count, and neither does the player.
    public static bool IsSolid(Collider other, Transform root) =>
        !other.transform.IsChildOf(root) && (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out ThrowableItem _));

    private static readonly Collider[] touching = new Collider[24];
    private static SphereCollider probe;

    // How deep the rod is in something solid, in meters. Only for testing.
    public static float Depth(in Rod rod, Transform root, out Collider inside)
    {
        inside = null;
        if (probe == null)
        {
            probe = new GameObject("Held Shape Probe") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<SphereCollider>();
            probe.isTrigger = true;
        }
        float most = 0f;
        for (int k = 0; k <= 12; k++)
        {
            Vector3 at = Vector3.Lerp(rod.From, rod.To, k / 12f);
            probe.radius = rod.radius;
            int count = Physics.OverlapSphereNonAlloc(at, rod.radius, touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsSolid(touching[i], root)) continue;
                if (!Physics.ComputePenetration(probe, at, Quaternion.identity, touching[i], touching[i].transform.position, touching[i].transform.rotation, out _, out float deep) || deep <= most) continue;
                most = deep;
                inside = touching[i];
            }
        }
        return most;
    }
}
