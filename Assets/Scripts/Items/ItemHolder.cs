using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Lives on the Main Camera. Shows the selected item from the Inventory in the player's hand and
// throws it: hold the left mouse button to charge, let go to throw. Items with an ItemAction, like the
// lighter, do something else with that button. E drops it (see PlayerInteraction), and 1 to 5 or the
// mouse wheel choose another item from the hotbar.
//
// The item is really in the hand of PlayerBody: every frame the body asks where the item is (see ItemHand) and closes the
// hand around it. How an item is held is on its ItemGrip, and HeldShape keeps it out of the ground, rocks and trees.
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

    private const float WallGap = 0.35f; // the item is let go this far in front of a wall

    private const float GroundGap = 0.15f;

    // Where the item is, and what it is doing there.
    public ItemHand Hand { get; private set; }

    public ThrowableItem Held => Hand.Item;

    // 0 to 1, or 0 when no throw is being charged.
    public float Charge { get; private set; }

    // Story moments take control away from the player, and then nothing can be held either.
    public bool CanHold => player.ControlFactor >= 1f;

    private const float ScrollPause = 0.06f;

    private bool charging;
    private bool mouseWasUp;        // since the last menu
    private ItemAction action => Hand.Action;   // of the item in hand, or null
    private LocalHiker hiker;
    private float nextScroll;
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
    private readonly List<Stowed> stowing = new List<Stowed>();

    private void Awake()
    {
        hiker = LocalHiker.Of(player);
        Hand = new ItemHand(hiker) { PullBack = pullBack };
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
        CoopItems.Took(item);
        ShowSelected();
        // From where it lay into the hand, instead of up from the pocket.
        if (Held == item)
        {
            Hand.FlyFrom(item.transform.position, item.transform.rotation);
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
                s.Item.transform.position = transform.TransformPoint(Vector3.Lerp(s.From, ItemHand.BagPosition, s.Time * s.Time));
                continue;
            }
            if (!elsewhere) s.Item.PutAway();
            stowing.RemoveAt(i);
        }
    }

    public void Drop()
    {
        if (Held != null) LetGo(transform.forward * 1.2f, Vector3.zero, false);
    }

    // From the open bag or the hotbar onto the ground in front of the player, wherever there is room for it.
    public void DropFromBag(ThrowableItem item)
    {
        if (item == Held)
        {
            if (action != null) action.PutAway();
            Hand.LetGo(false);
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
        CoopItems.LetGo(item);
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
        Hand.Take(wanted);
        if (wanted != null) wanted.gameObject.SetActive(true);
    }

    private void ReadHotbarKeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || PauseMenu.IsPaused || CoopChat.IsTyping || !CanHold) return;
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            if (kb[Key.Digit1 + i].wasPressedThisFrame) inventory.Select(i);
        }
    }

    // One notch is one slot, however fast the wheel turns. Up goes left, and past the end it starts over.
    private void ReadMouseWheel()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || PauseMenu.IsPaused || CoopChat.IsTyping || InventoryUI.IsOpen || !CanHold) return;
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
        if (mouse == null || PauseMenu.IsPaused || CoopChat.IsTyping || InventoryUI.IsOpen || StartMenu.IsOpen || !CanHold)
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
        if (Held == null || Hand.IsPlaced) return;
        hiker.Read();
        Hand.Place(null, Vector3.zero, 0f, default, 0f, Time.deltaTime, out _);
    }

    // Counts the throws, for who sees this player from outside.
    public byte Throws { get; private set; }

    private void Throw()
    {
        Throws++;
        float speed = Mathf.Lerp(Held.throwSpeed.x, Held.throwSpeed.y, Charge);
        Vector3 direction = Quaternion.AngleAxis(-throwLift, transform.right) * transform.forward;
        Vector3 walking = Vector3.ProjectOnPlane(playerBody.linearVelocity, Vector3.up);
        Vector3 spin = transform.right * (Held.spin * Mathf.Deg2Rad * Mathf.Lerp(0.4f, 1f, Charge));
        LetGo(direction * speed + walking, spin, true);
    }

    private void LetGo(Vector3 velocity, Vector3 spin, bool thrown)
    {
        ThrowableItem item = Held;
        if (action != null) action.PutAway();
        Hand.LetGo(thrown);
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
        CoopItems.LetGo(item);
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
