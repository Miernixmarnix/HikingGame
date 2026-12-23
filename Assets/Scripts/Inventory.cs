using System;
using System.Collections.Generic;
using UnityEngine;

// Attach this to the Player GameObject. Everything the player carries: the items in the hotbar and
// the backpack, and a count of every simple Pickup by name.
//
// An item in a slot is the real object from the scene, switched off until it is taken in hand (see
// ItemHolder). It can therefore never be in two places at once.
public class Inventory : MonoBehaviour
{
    public const int HotbarSize = 5;
    public const int SlotCount = HotbarSize + 24; // the hotbar comes first, then the backpack

    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly ThrowableItem[] slots = new ThrowableItem[SlotCount];

    // Items from the save that don't exist in this scene. They are written back when saving, so
    // that nothing is lost in a scene without them.
    private readonly string[] absent = new string[SlotCount];

    private int collected;

    // How many items the player has in total: carried ones and collected pickups.
    public int TotalCount
    {
        get
        {
            int total = collected;
            foreach (ThrowableItem item in slots) if (item != null) total++;
            return total;
        }
    }

    // True once the player has put on the backpack. It unlocks the inventory screen and the hotbar;
    // without it the player can only carry one item, in their hand.
    public bool HasBackpack { get; private set; }

    // True once the player has opened the inventory, so the on-screen message can stop.
    public bool HasOpenedInventory { get; private set; }

    // The hotbar slot that is in hand, from 0.
    public int Selected { get; private set; }

    // Null when the selected slot is empty.
    public ThrowableItem InHand => slots[Selected];

    public bool HasRoom => FindFreeSlot() >= 0;

    // Raised after anything here changed, so UI only has to refresh then.
    public event Action Changed;

    // ------------------------------------------------------------------
    // Items in slots
    // ------------------------------------------------------------------
    public ThrowableItem GetItem(int slot) => slots[slot];

    // Puts the item in the first free slot, hotbar first. It comes to hand if the hand is empty.
    public bool Take(ThrowableItem item)
    {
        int slot = FindFreeSlot();
        if (slot < 0) return false;

        if (InHand == null && slot < HotbarSize) Selected = slot;
        slots[slot] = item;
        absent[slot] = null;
        item.PutAway();
        Changed?.Invoke();
        return true;
    }

    // For an item that is thrown or dropped.
    public void Remove(ThrowableItem item)
    {
        int slot = Array.IndexOf(slots, item);
        if (slot < 0) return;
        slots[slot] = null;
        Changed?.Invoke();
    }

    public void Select(int hotbarSlot)
    {
        if (hotbarSlot == Selected || !HasBackpack) return;
        Selected = hotbarSlot;
        Changed?.Invoke();
    }

    // Swaps the two when both are filled.
    public void Move(int from, int to)
    {
        if (from == to) return;
        (slots[from], slots[to]) = (slots[to], slots[from]);
        (absent[from], absent[to]) = (absent[to], absent[from]);
        Changed?.Invoke();
    }

    private int FindFreeSlot()
    {
        if (!HasBackpack) return InHand == null ? Selected : -1;

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == null && string.IsNullOrEmpty(absent[i])) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------------
    // Pickups and backpack
    // ------------------------------------------------------------------
    public void AddItem(string itemName)
    {
        counts.TryGetValue(itemName, out int current);
        counts[itemName] = current + 1;
        collected++;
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

    // Returns 0 for items that haven't been collected yet.
    public int GetCount(string itemName)
    {
        counts.TryGetValue(itemName, out int count);
        return count;
    }

    // ------------------------------------------------------------------
    // Saving
    // ------------------------------------------------------------------
    public void LoadBackpack(bool hasBackpack, bool hasOpenedInventory)
    {
        HasBackpack = hasBackpack;
        HasOpenedInventory = hasOpenedInventory;
        Changed?.Invoke();
    }

    // The save id of the item in every slot, empty for an empty slot.
    public List<string> GetSaveSlots()
    {
        List<string> ids = new List<string>();
        for (int i = 0; i < SlotCount; i++) ids.Add(slots[i] != null ? slots[i].saveId : absent[i] ?? "");
        return ids;
    }

    public void LoadSaveSlots(List<string> ids, int selected, ThrowableItem[] items)
    {
        for (int i = 0; i < SlotCount && i < ids.Count; i++)
        {
            if (string.IsNullOrEmpty(ids[i])) continue;
            ThrowableItem item = Array.Find(items, x => x.saveId == ids[i]);
            if (item == null)
            {
                absent[i] = ids[i];
            }
            else if (Array.IndexOf(slots, item) < 0)
            {
                slots[i] = item;
                item.PutAway();
            }
        }

        Selected = Mathf.Clamp(selected, 0, HotbarSize - 1);
        Changed?.Invoke();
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

    // Replaces the counts with what was saved.
    public void LoadSaveItems(List<SaveData.ItemCount> items)
    {
        counts.Clear();
        collected = 0;
        foreach (SaveData.ItemCount item in items)
        {
            counts[item.name] = item.count;
            collected += item.count;
        }

        Changed?.Invoke();
    }
}
