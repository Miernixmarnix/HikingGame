using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Lives on the Main Camera. Shows the selected item from the Inventory in the player's hand and
// throws it: hold the left mouse button to charge, let go to throw. Items with an ItemAction, like the
// lighter, do something else with that button. E drops it (see PlayerInteraction), and 1 to 5 or the
// mouse wheel choose another item from the hotbar.
//
// The item is really in the hand of PlayerBody: every frame the body asks where the item is (Place) and closes the hand
// around it. How an item is held is on its ItemGrip, and HeldShape keeps it out of the ground, rocks and trees.
[DefaultExecutionOrder(70)] // after PlayerBody, for when there is no body
public class ItemHolder : MonoBehaviour
{
    public PlayerMovement player;

    [Tooltip("What the player carries. If left empty, the Inventory on the player is used.")]
    public Inventory inventory;

    [Tooltip("Seconds of holding the mouse button for the hardest throw.")]
    public float chargeTime = 0.8f;

    [Tooltip("How far the arm is pulled back at full charge, in meters.")]
    public float pullBack = 0.3f;

    [Tooltip("Degrees above where the player looks, so throws arc nicely.")]
    public float throwLift = 6f;

    private const float FollowSpeed = 18f;
    private const float WallGap = 0.35f; // the item is let go this far in front of a wall

    private const float GroundGap = 0.15f;

    // An item from the backpack comes up from here, below the view, when there is no hand to begin at.
    private static readonly Vector3 PocketPosition = new Vector3(0.3f, -0.6f, 0.2f);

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

    public ThrowableItem Held { get; private set; }

    // 0 to 1, or 0 when no throw is being charged.
    public float Charge { get; private set; }

    // Story moments take control away from the player, and then nothing can be held either.
    public bool CanHold => player.ControlFactor >= 1f;

    private const float ScrollPause = 0.06f;

    private bool charging;
    private bool mouseWasUp;        // since the last menu
    private ItemAction action;      // of the item in hand, or null
    private HikingPole pole;        // the same
    private Quaternion handTurn;    // the eased rotation, without what the action adds
    private float nextScroll;
    private CameraController view;
    private Rigidbody playerBody;
    private Collider playerCollider;

    // An item on its way from the ground into the bag.
    private class Stowed
    {
        public ThrowableItem Item;
        public Vector3 From;    // seen from the camera
        public float Time;
    }

    private const float StowTime = 0.3f;
    private static readonly Vector3 BagPosition = new Vector3(0f, -1.3f, 0.35f);
    private readonly List<Stowed> stowing = new List<Stowed>();

    private void Awake()
    {
        view = GetComponent<CameraController>();
        playerBody = player.GetComponent<Rigidbody>();
        playerCollider = player.GetComponent<Collider>();
        if (inventory == null) inventory = player.GetComponent<Inventory>();
        View = GetComponent<Camera>();
        gameObject.AddComponent<LostItems>();
    }

    public Camera View { get; private set; }

    public void PickUp(ThrowableItem item)
    {
        if (!inventory.Take(item)) return;
        ShowSelected();
        // From where it lay into the hand, instead of up from the pocket.
        if (Held == item)
        {
            flying = 1f;
            flyFrom = transform.InverseTransformPoint(item.transform.position);
            flyTurn = Quaternion.Inverse(transform.rotation) * item.transform.rotation;
        }
        else
        {
            // Over the shoulder into the bag, or to the others in the hotbar.
            item.gameObject.SetActive(true);
            stowing.Add(new Stowed { Item = item, From = transform.InverseTransformPoint(item.transform.position) });
        }
    }

    private void MoveStowed()
    {
        for (int i = stowing.Count - 1; i >= 0; i--)
        {
            Stowed s = stowing[i];
            bool elsewhere = s.Item == null || !s.Item.IsHeld || s.Item == Held;
            s.Time += Time.deltaTime / StowTime;
            if (!elsewhere && s.Time < 1f)
            {
                s.Item.transform.position = transform.TransformPoint(Vector3.Lerp(s.From, BagPosition, s.Time * s.Time));
                continue;
            }
            if (!elsewhere) s.Item.PutAway();
            stowing.RemoveAt(i);
        }
    }

    public void Drop()
    {
        if (Held != null) LetGo(transform.forward * 1.2f, Vector3.zero);
    }

    // From the open bag or the hotbar onto the ground in front of the player, wherever there is room for it.
    public void DropFromBag(ThrowableItem item)
    {
        if (item == Held)
        {
            if (action != null) action.PutAway();
            action = null;
            Held = null;
            StopCharging();
        }
        item.LeaveHand(false);
        inventory.Remove(item);
        Transform thing = item.transform;
        thing.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f) * Quaternion.Euler(item.holdAngles);
        item.gameObject.SetActive(true);
        Bounds size = item.GetComponentInChildren<Renderer>().bounds;
        Vector3 middle = size.center - thing.position;

        Vector3 eyes = transform.position, ahead = player.transform.forward, aside = player.transform.right;
        Vector3 best = eyes - middle; // where the player stands is always free: they pass through it
        for (int i = 0; i < DropSpots.Length * 2; i++)
        {
            // A little higher too, for steep ground.
            Vector2 spot = DropSpots[i / 2];
            float gap = i % 2 == 0 ? GroundGap : GroundGap + 0.35f;
            Vector3 place = eyes + ahead * spot.y + aside * spot.x + Vector3.down * 0.3f;
            if (Physics.Raycast(new Vector3(place.x, eyes.y, place.z), Vector3.down, out RaycastHit ground, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                place.y = Mathf.Max(place.y, ground.point.y + gap + size.extents.y);
            }
            Vector3 way = place - eyes;
            if (IsBlocked(eyes, way, item) || IsTaken(place, size.extents, item)) continue;
            best = place - middle;
            break;
        }
        item.Release(best, ahead * 0.8f, Vector3.zero, playerCollider);
        Physics.SyncTransforms(); // the next one looks for another place
    }

    // Meters to the side and ahead, the best one first.
    private static readonly Vector2[] DropSpots =
    {
        new Vector2(0f, 1.2f), new Vector2(-0.65f, 1.15f), new Vector2(0.65f, 1.15f), new Vector2(0f, 1.9f), new Vector2(-0.7f, 1.85f), new Vector2(0.7f, 1.85f),
        new Vector2(-1.3f, 1.2f), new Vector2(1.3f, 1.2f), new Vector2(-1.35f, 1.9f), new Vector2(1.35f, 1.9f), new Vector2(0f, 0.75f), new Vector2(-0.7f, 0.5f), new Vector2(0.7f, 0.5f),
    };

    private static readonly RaycastHit[] hits = new RaycastHit[16];
    private static readonly Collider[] touching = new Collider[16];

    // Something solid between the eyes and that place, so it would come out on the other side of it.
    private bool IsBlocked(Vector3 eyes, Vector3 way, ThrowableItem item)
    {
        int count = Physics.RaycastNonAlloc(eyes, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (IsInTheWay(hits[i].collider, item)) return true;
        return false;
    }

    private bool IsTaken(Vector3 place, Vector3 half, ThrowableItem item)
    {
        int count = Physics.OverlapBoxNonAlloc(place, half, touching, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (IsInTheWay(touching[i], item)) return true;
        return false;
    }

    private bool IsInTheWay(Collider other, ThrowableItem item) => other != playerCollider && !other.transform.IsChildOf(player.transform) && !other.transform.IsChildOf(item.transform);

    // Takes the selected item in hand and puts the previous one away.
    private void ShowSelected()
    {
        ThrowableItem wanted = CanHold ? inventory.InHand : null;
        if (wanted == Held) return;

        StopCharging();
        if (action != null) action.PutAway();
        if (Held != null) Held.PutAway();
        Held = wanted;
        action = wanted != null ? wanted.GetComponent<ItemAction>() : null;
        pole = wanted != null ? wanted.GetComponent<HikingPole>() : null;
        if (pole != null) pole.Begin();
        if (wanted == null) return;
        // Its own position doesn't change until LateUpdate, so PickUp can still use it.
        begins = true;
        flying = 0f;
        wanted.gameObject.SetActive(true);
    }

    private void ReadHotbarKeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || PauseMenu.IsPaused || !CanHold) return;
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            if (kb[Key.Digit1 + i].wasPressedThisFrame) inventory.Select(i);
        }
    }

    // One notch is one slot, however fast the wheel turns. Up goes left, and past the end it starts over.
    private void ReadMouseWheel()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || PauseMenu.IsPaused || InventoryUI.IsOpen || !CanHold) return;
        float scroll = mouse.scroll.ReadValue().y;
        if (scroll == 0f || Time.unscaledTime < nextScroll) return;
        nextScroll = Time.unscaledTime + ScrollPause;
        inventory.Select((inventory.Selected + (scroll > 0f ? Inventory.HotbarSize - 1 : 1)) % Inventory.HotbarSize);
    }

    private void Update()
    {
        ReadHotbarKeys();
        ReadMouseWheel();
        ShowSelected();
        Mouse mouse = Mouse.current;
        bool free = MouseIsForItems(mouse); // also without an item, so it never misses a menu
        if (Held == null) return;

        if (action != null) action.Use(this, free && mouse.leftButton.wasPressedThisFrame, free && mouse.leftButton.isPressed);
        if (!free || action != null || !Held.canBeThrown)
        {
            StopCharging();
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame) charging = true;
        if (!charging) return;

        if (mouse.leftButton.isPressed) Charge = Mathf.Min(1f, Charge + Time.deltaTime / chargeTime);
        else Throw();
    }

    // A click in a menu is never for the item in hand: after a menu closes, the button has to be up for a
    // moment first. Even a click that begins and ends within one slow frame doesn't come through.
    private bool MouseIsForItems(Mouse mouse)
    {
        if (mouse == null || PauseMenu.IsPaused || InventoryUI.IsOpen || StartMenu.IsOpen || !CanHold)
        {
            mouseWasUp = false;
            return false;
        }
        if (mouseWasUp) return true;
        mouseWasUp = !mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame;
        return false;
    }

    private void LateUpdate()
    {
        MoveStowed();
        if (Held != null && placedAt != Time.frameCount) Place(null, Vector3.zero, 0f, default, 0f, Time.deltaTime, out _);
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
        Transform item = Held.transform;
        ItemGrip how = Held.Grip;
        Held.Show(!InventoryUI.IsOpen);
        if (InventoryUI.IsOpen)
        {
            // Both hands are at the bag while it is open.
            item.SetPositionAndRotation(transform.TransformPoint(BagPosition + Vector3.down), transform.rotation * Quaternion.Euler(Held.holdAngles));
            begins = true;
            return false;
        }

        // The hand doesn't always go along completely when he looks up or down, and a stick stays upright.
        bool acts = Charge > 0f || action != null && action.IsBusy;
        busy = Mathf.MoveTowards(busy, acts ? 1f : 0f, dt * (acts ? 9f : 4f));
        float pitch = view.Pitch;
        Vector2 hand = Vector2.Lerp(how.handFollows, Vector2.one, busy), turns = Vector2.Lerp(how.turnFollows, Vector2.one, busy);
        Quaternion looks = transform.rotation;
        Quaternion reaches = looks * Quaternion.Euler(-pitch * (1f - (pitch < 0f ? hand.x : hand.y)), 0f, 0f);
        Quaternion holds = looks * Quaternion.Euler(-pitch * (1f - (pitch < 0f ? turns.x : turns.y)), 0f, 0f);

        Quaternion rests = Quaternion.Euler(Held.holdAngles), angles = rests * Quaternion.Euler(-25f * Charge, 0f, 0f);
        Vector3 inHand = how.grip * how.size, local = Held.holdPosition + rests * inHand - angles * inHand;
        float ahead = (Held.holdPosition + rests * inHand).z;
        local += new Vector3(0f, 0.15f * how.size, -Mathf.Min(pullBack * how.size, ahead * 0.3f)) * Charge;
        if (Charge >= 1f) local += (Vector3)(Random.insideUnitCircle * (0.006f * how.size)); // trembling with effort
        // To throw it, the hand goes back and up a little, and the item tilts in the hand. It stays in view.
        Vector3 shift = action != null ? action.HandShift * how.size : Vector3.zero;

        if (begins)
        {
            // It comes up out of the hand that was hanging there.
            begins = false;
            handTurn = holds * angles;
            lastLocal = shoulder == null || flying > 0f ? PocketPosition : Quaternion.Inverse(reaches) * (handNow - handTurn * (how.grip * how.size) - transform.position);
            aside = Vector3.zero;
            tilt = Quaternion.identity;
        }
        float t = 1f - Mathf.Exp(-FollowSpeed * dt);
        // Walking and turning move it along rigidly; only the hand itself eases.
        lastLocal = Vector3.Lerp(lastLocal, local, t);
        handTurn = Quaternion.Slerp(handTurn, holds * angles, t);
        Quaternion turn = action != null ? holds * action.HandTurn * Quaternion.Inverse(holds) * handTurn : handTurn;

        // An arm is only so long. Nearer to the eyes and just as much smaller, it looks exactly the same.
        Vector3 out90 = reaches * (lastLocal + shift);
        float nearer = 1f;
        if (shoulder != null && (pole == null || pole.Carried >= 1f))
        {
            for (int i = 0; i < 12 && nearer > 0.6f; i++)
            {
                if ((transform.position + (out90 + turn * (how.grip * how.size)) * nearer - shoulder.position).sqrMagnitude <= reach * reach) break;
                nearer -= 0.035f;
            }
        }
        float size = how.size * nearer;

        // The hand can hold a stick higher or lower.
        Vector3 hold = how.grip, at = transform.position + out90 * nearer + turn * (how.grip * size), bottom = how.from;
        bool leans = pole != null && shoulder != null;
        if (leans)
        {
            pole.Move(Walk, !acts && flying <= 0f, size, shoulder.position, reach, player.transform, dt, ref at, ref turn);
            hold += Vector3.up * (pole.Slide / size);
            bottom += Vector3.up * (PoleEnd / size * (1f - pole.Carried)); // that end is on the ground
        }

        shape = new HeldShape.Rod
        {
            grip = at, turn = turn,
            from = (bottom - hold) * size, to = (how.to - hold) * size, radius = how.radius * size, hand = Mathf.Max(handThick, how.thickness * size),
        };
        body.root = player.transform;
        body.eyes = transform.position;
        Quaternion faces = player.transform.rotation, back = Quaternion.Inverse(faces);
        body.chest = transform.position + faces * new Vector3(0.12f, -0.16f, -0.05f);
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
        if (leans && pole.Carried < 1f && ((shape.grip - wanted).magnitude > 0.03f || Quaternion.Angle(shape.turn, turn) > 3f)) pole.Bumped();
        tilt = back * (shape.turn * Quaternion.Inverse(turn)) * faces;

        Vector3 place = shape.grip - shape.turn * (hold * size);
        Quaternion lies = shape.turn;
        grasp = new Grasp { at = shape.grip, along = lies * how.along.normalized, palm = lies * how.palm, thickness = how.thickness * size };
        if (flying > 0f)
        {
            flying = Mathf.Max(0f, flying - dt / FlySeconds);
            float left = Mathf.SmoothStep(0f, 1f, flying);
            place = Vector3.Lerp(place, transform.TransformPoint(flyFrom), left);
            lies = Quaternion.Slerp(lies, transform.rotation * flyTurn, left);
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
        Held.transform.position += by;
    }

    // In this frame, by a throw and not by dropping it.
    public bool JustThrown => Time.frameCount - thrownAt <= 1;
    private int thrownAt = -9;

    // How deep the item in hand is in something solid, in meters. Only for testing.
    public float Depth(out Collider inside) => HeldShape.Depth(shape, player.transform, out inside);

    private void Throw()
    {
        thrownAt = Time.frameCount;
        float speed = Mathf.Lerp(Held.throwSpeed.x, Held.throwSpeed.y, Charge);
        Vector3 direction = Quaternion.AngleAxis(-throwLift, transform.right) * transform.forward;
        Vector3 walking = Vector3.ProjectOnPlane(playerBody.linearVelocity, Vector3.up);
        Vector3 spin = transform.right * (Held.spin * Mathf.Deg2Rad * Mathf.Lerp(0.4f, 1f, Charge));
        LetGo(direction * speed + walking, spin);
    }

    private void LetGo(Vector3 velocity, Vector3 spin)
    {
        ThrowableItem item = Held;
        if (action != null) action.PutAway();
        action = null;
        Held = null;
        inventory.Remove(item);
        StopCharging();

        // It grows to its own size while it flies, and needs the room for that from the start.
        Vector3 position = item.transform.position;
        float smaller = item.LeaveHand(true);
        position = MakeRoom(item, position);

        // Never let go on the other side of a wall or under the ground.
        Vector3 reach = position - transform.position;
        if (Physics.SphereCast(transform.position, 0.2f, reach.normalized, out RaycastHit hit, reach.magnitude + WallGap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position = transform.position + reach.normalized * Mathf.Max(0f, hit.distance - WallGap);
        }

        // Long things reach below the player's feet, so they are lifted clear of the ground first.
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit ground, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Bounds seen = item.GetComponentInChildren<Renderer>().bounds;
            float lowest = position.y + (seen.min.y - item.transform.position.y) / smaller;
            position.y += Mathf.Max(0f, ground.point.y + GroundGap - lowest);
        }
        item.Release(position, velocity, spin, playerCollider);
    }

    // Away from what the whole item would be in.
    private Vector3 MakeRoom(ThrowableItem item, Vector3 position)
    {
        ItemGrip how = item.Grip;
        HeldShape.Rod whole = new HeldShape.Rod { grip = position, turn = item.transform.rotation, from = how.from, to = how.to, radius = how.radius, hand = how.radius };
        Vector3 chest = transform.position + player.transform.rotation * new Vector3(0.12f, -0.16f, -0.05f);
        if (HeldShape.Free(ref whole, new HeldShape.Player { root = player.transform, chest = chest, eyes = transform.position + Vector3.up * 50f }, 0.02f)) item.transform.rotation = whole.turn;
        return whole.grip;
    }

    private void StopCharging()
    {
        charging = false;
        Charge = 0f;
    }
}
