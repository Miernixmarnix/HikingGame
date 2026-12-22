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

    // Called by PlayerInteraction when the player collects this object. Counts the item in
    // the player's inventory, then removes the object from the scene.
    public void CollectItem(Inventory inventory)
    {
        if (inventory != null) inventory.AddItem(itemName);

        Destroy(gameObject);
    }
}
