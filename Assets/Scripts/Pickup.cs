using System;
using UnityEngine;

// Attach this to any object you want the player to be able to pick up.
// It doesn't do anything on its own — PlayerInteraction.cs finds this component with a
// raycast and calls CollectItem() on it, passing the player's Inventory, when the player looks at it and presses E.
//
// Requires a Collider on the same GameObject (any shape) so the raycast can hit it.
public class Pickup : MonoBehaviour
{
    // A human-readable name for this item. The Inventory counts items by this name, so two
    // pickups with the same name add up as the same kind of item.
    public string itemName = "Item";

    // Tells this pickup apart from all others in the save file. Filled in automatically whenever
    // the scene is saved in the Editor (see PickupSaveIds), so there is no need to edit it.
    public string saveId;

    // Shown on screen, after the E key, while the player looks at it.
    public virtual string Prompt => "Pick up";

    // Raised when any pickup is collected, just before it disappears. SaveSystem listens to it.
    public static event Action<Pickup> Collected;

    // Called by PlayerInteraction when the player collects this object. Counts the item in
    // the player's inventory, then removes the object from the scene.
    public void CollectItem(Inventory inventory)
    {
        if (inventory != null) GiveTo(inventory);

        Collected?.Invoke(this);
        Destroy(gameObject);
    }

    // What collecting does. BackpackPickup replaces this.
    protected virtual void GiveTo(Inventory inventory)
    {
        inventory.AddItem(itemName);
    }
}
