using UnityEngine;

// Where the item in the hand of a hiker is, every frame: in view, swinging along, leaning on the ground when it is a stick, and
// never in the ground, a rock or a tree. ItemHolder has one for the player, and OtherHiker one for somebody else.
// PlayerBody asks for the place and closes the hand around it.
public class ItemHand
{
    private const float FollowSpeed = 18f;

    // An item from the backpack comes up from here, below the view, when there is no hand to begin at.
    private static readonly Vector3 PocketPosition = new Vector3(0.3f, -0.6f, 0.2f);
    public static readonly Vector3 BagPosition = new Vector3(0f, -1.3f, 0.35f);

    // Room around the item. The path you see lies 3 cm above the path you walk on, so it can't be much less.
    private const float Air = 0.05f, LeastAir = 0.035f;
    private const float PoleEnd = 0.14f;                    // this much of a stick may be close to the ground when it stands on it
    private const float ComesBack = 7f, GoesAside = 28f;    // how quickly it returns when there is room, and makes way
    private const float FlySeconds = 0.16f;                 // from the ground into the hand

    // Where the hand closes around the item, in the world.
    public struct Grasp
    {
        public Vector3 at, along, palm;     // palm = from the item to the hand
        public float thickness;
    }

    private readonly Hiker who;
    private Quaternion handTurn;    // the eased rotation, without what the action adds
    private int thrownAt = -9;

    public ItemHand(Hiker who) => this.who = who;

    public ThrowableItem Item { get; private set; }
    public ItemAction Action { get; private set; }      // of the item, or null
    public HikingPole Pole { get; private set; }        // the same

    // How far the arm is pulled back for the hardest throw, in meters.
    public float PullBack { get; set; } = 0.3f;

    // The item was placed in this frame already.
    public bool IsPlaced => placedAt == Time.frameCount;

    // In this frame, by a throw and not by dropping it.
    public bool JustThrown => Time.frameCount - thrownAt <= 1;

    // It comes up out of the hand. Null = empties the hand.
    public void Take(ThrowableItem item)
    {
        Item = item;
        Action = item != null ? item.GetComponent<ItemAction>() : null;
        Pole = item != null ? item.GetComponent<HikingPole>() : null;
        if (Pole != null) Pole.Begin();
        if (item == null) return;
        // Its own position doesn't change until PlayerBody moves, so FlyFrom can still use it.
        begins = true;
        flying = 0f;
    }

    // From where it lies into the hand, instead of up from the pocket.
    public void FlyFrom(Vector3 place, Quaternion turn)
    {
        flying = 1f;
        flyFrom = who.Eyes.InverseTransformPoint(place);
        flyTurn = Quaternion.Inverse(who.Eyes.rotation) * turn;
    }

    public void LetGo(bool thrown)
    {
        if (thrown) thrownAt = Time.frameCount;
        Item = null;
        Action = null;
    }

    private Vector3 lastLocal, flyFrom, aside;          // aside = what HeldShape added, as seen from the player
    private Quaternion flyTurn, tilt = Quaternion.identity;
    private float flying;       // 1 to 0, from the ground into the hand
    private bool begins;
    private int placedAt = -1;
    private HeldShape.Rod shape;

    // For the pull of the arm: true while it swings or is about to throw, so it goes along with the view completely.
    private float busy;

    // Puts the item where the hand can hold it, after the camera and the body have moved. 'handNow' is where the hand is
    // hanging; a new item begins there. PlayerBody calls this; without a body it goes to the same place by itself.
    // Returns false when it is out of sight, while the bag is open.
    public bool Place(Transform shoulder, Vector3 handNow, float reach, HeldShape.Player body, float handThick, float dt, out Grasp grasp)
    {
        grasp = default;
        placedAt = Time.frameCount;
        Transform item = Item.transform, eyes = who.Eyes;
        ItemGrip how = Item.Grip;
        Item.Show(!who.now.bagOpen);
        if (who.now.bagOpen)
        {
            // Both hands are at the bag while it is open.
            item.SetPositionAndRotation(eyes.TransformPoint(BagPosition + Vector3.down), eyes.rotation * Quaternion.Euler(Item.holdAngles));
            begins = true;
            return false;
        }

        float charge = who.now.charge;
        // The hand doesn't always go along completely when he looks up or down, and a stick stays upright.
        bool acts = charge > 0f || Action != null && Action.IsBusy;
        busy = Mathf.MoveTowards(busy, acts ? 1f : 0f, dt * (acts ? 9f : 4f));
        float pitch = who.now.pitch;
        Vector2 hand = Vector2.Lerp(how.handFollows, Vector2.one, busy), turns = Vector2.Lerp(how.turnFollows, Vector2.one, busy);
        Quaternion looks = eyes.rotation;
        Quaternion reaches = looks * Quaternion.Euler(-pitch * (1f - (pitch < 0f ? hand.x : hand.y)), 0f, 0f);
        Quaternion holds = looks * Quaternion.Euler(-pitch * (1f - (pitch < 0f ? turns.x : turns.y)), 0f, 0f);

        Quaternion rests = Quaternion.Euler(Item.holdAngles), angles = rests * Quaternion.Euler(-25f * charge, 0f, 0f);
        Vector3 inHand = how.grip * how.size, local = Item.holdPosition + rests * inHand - angles * inHand;
        float ahead = (Item.holdPosition + rests * inHand).z;
        local += new Vector3(0f, 0.15f * how.size, -Mathf.Min(PullBack * how.size, ahead * 0.3f)) * charge;
        if (charge >= 1f) local += (Vector3)(Random.insideUnitCircle * (0.006f * how.size)); // trembling with effort
        // To throw it, the hand goes back and up a little, and the item tilts in the hand. It stays in view.
        Vector3 shift = Action != null ? Action.HandShift * how.size : Vector3.zero;

        if (begins)
        {
            // It comes up out of the hand that was hanging there.
            begins = false;
            handTurn = holds * angles;
            lastLocal = shoulder == null || flying > 0f ? PocketPosition : Quaternion.Inverse(reaches) * (handNow - handTurn * (how.grip * how.size) - eyes.position);
            aside = Vector3.zero;
            tilt = Quaternion.identity;
        }
        float t = 1f - Mathf.Exp(-FollowSpeed * dt);
        // Walking and turning move it along rigidly; only the hand itself eases.
        lastLocal = Vector3.Lerp(lastLocal, local, t);
        handTurn = Quaternion.Slerp(handTurn, holds * angles, t);
        Quaternion turn = Action != null ? holds * Action.HandTurn * Quaternion.Inverse(holds) * handTurn : handTurn;

        // An arm is only so long. Nearer to the eyes and just as much smaller, it looks exactly the same.
        Vector3 out90 = reaches * (lastLocal + shift);
        float nearer = 1f;
        if (shoulder != null && (Pole == null || Pole.Carried >= 1f))
        {
            for (int i = 0; i < 12 && nearer > 0.6f; i++)
            {
                if ((eyes.position + (out90 + turn * (how.grip * how.size)) * nearer - shoulder.position).sqrMagnitude <= reach * reach) break;
                nearer -= 0.035f;
            }
        }
        float size = how.size * nearer;

        // The hand can hold a stick higher or lower.
        Vector3 hold = how.grip, at = eyes.position + out90 * nearer + turn * (how.grip * size), bottom = how.from;
        bool leans = Pole != null && shoulder != null;
        if (leans)
        {
            Pole.Move(Walk, !acts && flying <= 0f, size, shoulder.position, reach, who.transform, dt, ref at, ref turn);
            hold += Vector3.up * (Pole.Slide / size);
            bottom += Vector3.up * (PoleEnd / size * (1f - Pole.Carried)); // that end is on the ground
        }

        shape = new HeldShape.Rod
        {
            grip = at, turn = turn,
            from = (bottom - hold) * size, to = (how.to - hold) * size, radius = how.radius * size, hand = Mathf.Max(handThick, how.thickness * size),
        };
        body.root = who.transform;
        body.eyes = eyes.position;
        Quaternion faces = who.transform.rotation, back = Quaternion.Inverse(faces);
        body.chest = eyes.position + faces * new Vector3(0.12f, -0.16f, -0.05f);
        body.shoulder = shoulder != null ? shoulder.position : body.chest;
        body.reach = shoulder != null ? reach : 0f;

        // First where there is plenty of room, gently, and then a little less room but always.
        Vector3 wanted = shape.grip;
        aside *= Mathf.Exp(-ComesBack * dt);
        tilt = Quaternion.Slerp(tilt, Quaternion.identity, 1f - Mathf.Exp(-ComesBack * dt));
        HeldShape.Rod free = shape;
        free.grip += faces * aside;
        free.turn = faces * tilt * back * turn;
        HeldShape.Rod now = free;
        HeldShape.Free(ref free, body, Air);
        float gently = 1f - Mathf.Exp(-GoesAside * dt);
        now.grip = Vector3.Lerp(now.grip, free.grip, gently);
        now.turn = Quaternion.Slerp(now.turn, free.turn, gently);
        HeldShape.Free(ref now, body, LeastAir);
        shape = now;
        aside = back * (shape.grip - wanted);
        if (leans && Pole.Carried < 1f && ((shape.grip - wanted).magnitude > 0.03f || Quaternion.Angle(shape.turn, turn) > 3f)) Pole.Bumped();
        tilt = back * (shape.turn * Quaternion.Inverse(turn)) * faces;

        Vector3 place = shape.grip - shape.turn * (hold * size);
        Quaternion lies = shape.turn;
        grasp = new Grasp { at = shape.grip, along = lies * how.along.normalized, palm = lies * how.palm, thickness = how.thickness * size };
        if (flying > 0f)
        {
            flying = Mathf.Max(0f, flying - dt / FlySeconds);
            float left = Mathf.SmoothStep(0f, 1f, flying);
            place = Vector3.Lerp(place, eyes.TransformPoint(flyFrom), left);
            lies = Quaternion.Slerp(lies, eyes.rotation * flyTurn, left);
            size = Mathf.Lerp(size, 1f, left);
        }
        item.SetPositionAndRotation(place, lies);
        item.localScale = Vector3.one * size;
        return true;
    }

    // How the player walks now, for a stick to lean on. PlayerBody fills it in before Place.
    public HikingPole.Walk Walk { get; set; }

    // The last bit that the arm couldn't reach.
    public void Nudge(Vector3 by)
    {
        shape.grip += by;
        Item.transform.position += by;
    }

    // How deep the item is in something solid, in meters. Only for testing.
    public float Depth(out Collider inside) => HeldShape.Depth(shape, who.transform, out inside);
}
