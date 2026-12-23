using System;
using System.Collections.Generic;
using UnityEngine;

// Attach this to the Player GameObject. Everything the player carries: the items in the hotbar and
// the backpack, and a count of every simple Pickup by name.
//
// An item in a slot is the real object from the scene, switched off until it is taken in hand (see
// ItemHolder). It can therefore never be in two places at once. Things like pine cones share a slot.
public class Inventory : MonoBehaviour
{
    public const int HotbarSize = 5;
    public const int SlotCount = HotbarSize + 24; // the hotbar comes first, then the backpack

    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly List<ThrowableItem>[] slots = Array.ConvertAll(new int[SlotCount], _ => new List<ThrowableItem>()); // the last one is taken first

    // Items from the save that the game no longer knows. They are written back when saving, so that
    // nothing is ever lost.
    private readonly string[] absent = new string[SlotCount];

    private int collected;

    // How many items the player has in total: carried ones and collected pickups.
    public int TotalCount
    {
        get
        {
            int total = collected;
            foreach (List<ThrowableItem> stack in slots) total += stack.Count;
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
    public ThrowableItem InHand => GetItem(Selected);

    public bool HasRoomFor(ThrowableItem item) => FindSlotFor(item) >= 0;

    // Raised after anything here changed, so UI only has to refresh then.
    public event Action Changed;

    // ------------------------------------------------------------------
    // Items in slots
    // ------------------------------------------------------------------
    public ThrowableItem GetItem(int slot) => slots[slot].Count > 0 ? slots[slot][slots[slot].Count - 1] : null;

    public int GetStackSize(int slot) => slots[slot].Count;

    // True while the player carries the item with this save id.
    public bool Carries(string saveId) => Array.Exists(slots, stack => stack.Exists(item => item.saveId == saveId));

    // Onto a stack of the same thing, or else into the first free slot, hotbar first. It comes to
    // hand if the hand is empty.
    public bool Take(ThrowableItem item)
    {
        int slot = FindSlotFor(item);
        if (slot < 0) return false;

        if (InHand == null && slot < HotbarSize) Selected = slot;
        slots[slot].Insert(0, item); // at the back, so what is in hand stays in hand
        item.PutAway();
        Changed?.Invoke();
        return true;
    }

    // For an item that is thrown or dropped.
    public void Remove(ThrowableItem item)
    {
        foreach (List<ThrowableItem> stack in slots)
        {
            if (stack.Remove(item)) Changed?.Invoke();
        }
    }

    public void Select(int hotbarSlot)
    {
        if (hotbarSlot == Selected || !HasBackpack) return;
        Selected = hotbarSlot;
        Changed?.Invoke();
    }

    // Puts the same things together, and swaps different ones.
    public void Move(int from, int to)
    {
        if (from == to) return;
        if (GetItem(from) != null && Stacks(GetItem(from), to))
        {
            slots[to].InsertRange(0, slots[from]);
            slots[from].Clear();
        }
        else
        {
            (slots[from], slots[to]) = (slots[to], slots[from]);
            (absent[from], absent[to]) = (absent[to], absent[from]);
        }
        Changed?.Invoke();
    }

    private bool Stacks(ThrowableItem item, int slot)
    {
        ThrowableItem other = GetItem(slot);
        return item.stackable && other != null && other.stackable && other.itemName == item.itemName;
    }

    private int FindSlotFor(ThrowableItem item)
    {
        if (!HasBackpack) return InHand == null ? Selected : -1;

        for (int i = 0; i < SlotCount; i++)
        {
            if (Stacks(item, i)) return i;
        }
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i].Count == 0 && string.IsNullOrEmpty(absent[i])) return i;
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

    // The save ids of the items in every slot, with commas between them. Empty for an empty slot.
    public List<string> GetSaveSlots()
    {
        List<string> saved = new List<string>();
        for (int i = 0; i < SlotCount; i++)
        {
            List<string> ids = slots[i].ConvertAll(item => item.saveId);
            if (!string.IsNullOrEmpty(absent[i])) ids.Add(absent[i]);
            saved.Add(string.Join(",", ids));
        }
        return saved;
    }

    // 'find' gives the item with a save id, or null when there is no such thing.
    public void LoadSaveSlots(List<string> saved, int selected, Func<string, ThrowableItem> find)
    {
        for (int i = 0; i < SlotCount && i < saved.Count; i++)
        {
            foreach (string id in saved[i].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                ThrowableItem item = find(id);
                if (item == null) absent[i] = string.IsNullOrEmpty(absent[i]) ? id : absent[i] + "," + id;
                else if (!Carries(id))
                {
                    slots[i].Add(item);
                    item.PutAway();
                }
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
