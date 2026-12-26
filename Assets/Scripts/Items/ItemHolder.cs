using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Lives on the Main Camera. Shows the selected item from the Inventory in the player's hand and
// throws it: hold the left mouse button to charge, let go to throw. Items with an ItemAction, like the
// lighter, do something else with that button. E drops it (see PlayerInteraction), and 1 to 5 or the
// mouse wheel choose another item from the hotbar.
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

    // An item from the backpack comes up from here, below the view.
    private static readonly Vector3 PocketPosition = new Vector3(0.45f, -1.1f, 0.7f);

    public ThrowableItem Held { get; private set; }

    // 0 to 1, or 0 when no throw is being charged.
    public float Charge { get; private set; }

    // Story moments take control away from the player, and then nothing can be held either.
    public bool CanHold => player.ControlFactor >= 1f;

    private const float ScrollPause = 0.06f;

    private bool charging;
    private bool mouseWasUp;        // since the last menu
    private ItemAction action;      // of the item in hand, or null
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
    }

    public void PickUp(ThrowableItem item)
    {
        if (!inventory.Take(item)) return;
        ShowSelected();
        // From where it lay into the hand, instead of up from the pocket.
        if (Held == item) lastLocal = Vector3.Scale(transform.InverseTransformPoint(item.transform.position), new Vector3(1f, 1f, 1f / view.Zoom));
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
        if (wanted == null) return;
        handTurn = wanted.transform.rotation;

        // Its own position doesn't change until LateUpdate, so PickUp can still use it.
        lastLocal = PocketPosition;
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

    // After the camera has moved, so the item doesn't lag behind the view.
    private void LateUpdate()
    {
        MoveStowed();
        if (Held == null) return;

        // Both hands are at the bag while it is open.
        Vector3 local = InventoryUI.IsOpen ? BagPosition + Vector3.down : Held.holdPosition + Vector3.back * (pullBack * Charge);
        if (Charge >= 1f) local += (Vector3)(Random.insideUnitCircle * 0.006f); // trembling with effort
        Quaternion angles = Quaternion.Euler(Held.holdAngles) * Quaternion.Euler(-25f * Charge, 0f, 0f);

        Transform item = Held.transform;
        float t = 1f - Mathf.Exp(-FollowSpeed * Time.deltaTime);
        // Walking and turning move it along rigidly; only the hand itself eases.
        lastLocal = Vector3.Lerp(lastLocal, local, t);
        handTurn = Quaternion.Slerp(handTurn, transform.rotation * angles, t);
        Vector3 shift = action != null ? action.HandShift : Vector3.zero;
        Quaternion turn = action != null ? transform.rotation * action.HandTurn * Quaternion.Inverse(transform.rotation) : Quaternion.identity;
        // Farther away while zoomed in, so it looks just as large and stays in the same corner.
        Vector3 place = lastLocal + shift;
        place.z *= view.Zoom;
        item.SetPositionAndRotation(transform.TransformPoint(place), turn * handTurn);
    }

    private Vector3 lastLocal;

    private void Throw()
    {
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

        // Never let go on the other side of a wall or under the ground.
        Vector3 position = item.transform.position;
        Vector3 reach = position - transform.position;
        if (Physics.SphereCast(transform.position, 0.2f, reach.normalized, out RaycastHit hit, reach.magnitude + WallGap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position = transform.position + reach.normalized * Mathf.Max(0f, hit.distance - WallGap);
        }

        // Long things reach below the player's feet, so they are lifted clear of the ground first.
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit ground, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            float lowest = item.GetComponentInChildren<Renderer>().bounds.min.y + position.y - item.transform.position.y;
            position.y += Mathf.Max(0f, ground.point.y + GroundGap - lowest);
        }
        item.Release(position, velocity, spin, playerCollider);
    }

    private void StopCharging()
    {
        charging = false;
        Charge = 0f;
    }
}
