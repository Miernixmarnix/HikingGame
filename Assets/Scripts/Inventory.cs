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

    // Raised after an item is added, so UI only has to refresh when something changed.
    public event Action Changed;

    public void AddItem(string itemName)
    {
        counts.TryGetValue(itemName, out int current);
        counts[itemName] = current + 1;
        TotalCount++;
        Changed?.Invoke();
    }

    // Returns 0 for items that haven't been collected yet.
    public int GetCount(string itemName)
    {
        counts.TryGetValue(itemName, out int count);
        return count;
    }
}
