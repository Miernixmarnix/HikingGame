using UnityEngine;
// The new Input System lives in this namespace. You need the com.unity.inputsystem
// package installed (Package Manager → Input System) for this line to compile.
using UnityEngine.InputSystem;

// Attach this to the Main Camera (the same GameObject CameraController is on) — the raycast
// needs to fire from wherever the player is actually looking, which is the camera, not the
// player body.
//
// Handles "look at and press E" interaction: a ray goes forward from the camera, and E collects the
// Pickup it hits, or puts the ThrowableItem it hits in the inventory. E also drops what is in hand.
public class PlayerInteraction : MonoBehaviour
{
    [Header("Interaction")]
    // How far, in meters, the player can reach to pick something up.
    public float interactionRange = 3f;

    [Tooltip("How far beside an item, in meters, the player may aim and still pick it up.")]
    public float aimForgiveness = 0.35f;

    [Tooltip("Holds and throws things like the walking stick. Optional: without it they can't be picked up.")]
    public ItemHolder itemHolder;

    [Header("Feedback")]
    // Drag the Player's PickupSound component here so a successful pickup plays a sound.
    // Optional — leave empty if you don't want a pickup sound yet.
    public PickupSound pickupSound;

    [Header("Inventory")]
    // Where collected items are counted. If left empty, the Inventory on the player (this
    // camera's parent) is used.
    public Inventory inventory;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponentInParent<Inventory>();

        if (inventory == null)
        {
            Debug.LogWarning("PlayerInteraction: no Inventory found on the player, so pickups won't be counted. Run Trailhead > Setup Pickup Counter.", this);
        }
    }

    // What pressing E would do right now, e.g. "Pick up walking stick". Null when nothing is in
    // reach. InteractionUI shows it.
    public string Prompt { get; private set; }

    // Why the item the player looks at can't be picked up. Null when there is no such problem.
    public string Hint { get; private set; }

    private void Update()
    {
        Prompt = Hint = null;
        if (PauseMenu.IsPaused || CoopChat.IsTyping || InventoryUI.IsOpen || (itemHolder != null && !itemHolder.CanHold)) return;

        FindTarget(out Pickup pickup, out ThrowableItem throwable);
        if (pickup != null) Prompt = pickup.Prompt;
        else if (throwable != null && CoopItems.CanTake(throwable))
        {
            Hint = inventory.WhyNotTake(throwable);
            if (Hint == null) Prompt = $"Pick up {throwable.itemName}";
        }

        Keyboard kb = Keyboard.current;
        if (kb == null || !kb.eKey.wasPressedThisFrame) return;

        if (pickup != null)
        {
            // Play the sound BEFORE collecting, because collecting destroys the object.
            if (pickupSound != null) pickupSound.PlayRandomPickupSound();
            pickup.CollectItem(inventory);
        }
        else if (Prompt != null)
        {
            if (!CoopItems.Asks(throwable)) PickUp(throwable);
        }
        else if (Hint == null && itemHolder != null)
        {
            itemHolder.Drop();
        }
    }

    public void PickUp(ThrowableItem item)
    {
        if (pickupSound != null) pickupSound.PlayRandomPickupSound();
        itemHolder.PickUp(item);
    }

    // Looks for something to pick up: exactly where the player aims, or else right next to it, so
    // thin things like a stick don't need perfect aim.
    private void FindTarget(out Pickup pickup, out ThrowableItem throwable)
    {
        throwable = null;
        pickup = null;
        if (!Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, interactionRange)) return;
        if (Check(hit.collider, out pickup, out throwable)) return;

        float nearest = float.PositiveInfinity;
        foreach (Collider other in Physics.OverlapSphere(hit.point, aimForgiveness))
        {
            if (!Check(other, out Pickup otherPickup, out ThrowableItem otherThrowable)) continue;
            float distance = (other.ClosestPoint(hit.point) - hit.point).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            pickup = otherPickup;
            throwable = otherThrowable;
        }
    }

    private bool Check(Collider other, out Pickup pickup, out ThrowableItem throwable)
    {
        pickup = other.GetComponentInParent<Pickup>();
        throwable = itemHolder != null ? other.GetComponentInParent<ThrowableItem>() : null;
        return pickup != null || throwable != null;
    }
}
