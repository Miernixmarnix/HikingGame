// The backpack lying at the start. Works like any other Pickup, but the player puts it on instead
// of it being counted as an item, which unlocks the inventory (see InventoryUI).
public class BackpackPickup : Pickup
{
    public override string Prompt => "Put on backpack";

    protected override void GiveTo(Inventory inventory)
    {
        inventory.EquipBackpack();
    }
}
