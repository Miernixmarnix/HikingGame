using System;
using System.Collections.Generic;
using UnityEngine;

// Attach this to the Player GameObject. Counts every item the player collects, by name.
// PickupCounterUI reads it for the on-screen counter, and later systems (quests, crafting,
// saving) can use GetCount() and the Changed event the same way.
public class Inventory : MonoBehaviour
{
    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();

    // How many items have been collected in total, across all kinds.
    public int TotalCount { get; private set; }

    // True once the player has put on the backpack, which is what unlocks the inventory screen.
    public bool HasBackpack { get; private set; }

    // True once the player has opened the inventory, so the on-screen message can stop.
    public bool HasOpenedInventory { get; private set; }

    // Raised after an item is added, so UI only has to refresh when something changed.
    public event Action Changed;

    public void AddItem(string itemName)
    {
        counts.TryGetValue(itemName, out int current);
        counts[itemName] = current + 1;
        TotalCount++;
        Changed?.Invoke();
    }

    public void EquipBackpack()
    {
        HasBackpack = true;
        Changed?.Invoke();
    }

    public void MarkInventoryOpened()
    {
        HasOpenedInventory = true;
    }

    public void LoadBackpack(bool hasBackpack, bool hasOpenedInventory)
    {
        HasBackpack = hasBackpack;
        HasOpenedInventory = hasOpenedInventory;
        Changed?.Invoke();
    }

    // Returns 0 for items that haven't been collected yet.
    public int GetCount(string itemName)
    {
        counts.TryGetValue(itemName, out int count);
        return count;
    }

    // The counts in a form the save file can hold.
    public List<SaveData.ItemCount> GetSaveItems()
    {
        List<SaveData.ItemCount> items = new List<SaveData.ItemCount>();
        foreach (KeyValuePair<string, int> pair in counts)
        {
            items.Add(new SaveData.ItemCount { name = pair.Key, count = pair.Value });
        }

        return items;
    }

    // Replaces everything in the inventory with what was saved.
    public void LoadSaveItems(List<SaveData.ItemCount> items)
    {
        counts.Clear();
        TotalCount = 0;
        foreach (SaveData.ItemCount item in items)
        {
            counts[item.name] = item.count;
            TotalCount += item.count;
        }

        Changed?.Invoke();
    }
}
