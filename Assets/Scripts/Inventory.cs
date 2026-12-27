using System;
using System.Collections.Generic;
using UnityEngine;

// Attach this to the Player GameObject. Everything the player carries: the items in the hotbar and on
// the backpack, and a count of every simple Pickup by name.
//
// An item is the real object from the scene, switched off until it is taken in hand (see ItemHolder). It is in one
// place at a time: in the world, in a slot of the hotbar, or on the bag. Things like pine cones share a slot.
// How many the player can carry of each kind is set on the bag (see BagLayout).
public class Inventory : MonoBehaviour
{
    public const int HotbarSize = 5;

    [Tooltip("The prefab BackpackOpen: the places on the bag, and how many of everything fit.")]
    public BagLayout bag;

    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly List<ThrowableItem>[] slots = Array.ConvertAll(new int[HotbarSize], _ => new List<ThrowableItem>()); // the last one is taken first
    private readonly List<ThrowableItem> packed = new List<ThrowableItem>(); // on the bag

    // Items from the save that the game no longer knows. They are written back when saving, so that
    // nothing is ever lost.
    private readonly List<string> absent = new List<string>();

    private int collected;

    // How many items the player has in total: carried ones and collected pickups.
    public int TotalCount
    {
        get
        {
            int total = collected + packed.Count;
            foreach (List<ThrowableItem> stack in slots) total += stack.Count;
            return total;
        }
    }

    // True once the player has put on the backpack. It unlocks the bag and the hotbar;
    // without it the player can only carry one item, in their hand.
    public bool HasBackpack { get; private set; }

    // True once the player has opened the bag, so the on-screen message can stop.
    public bool HasOpenedInventory { get; private set; }

    // The hotbar slot that is in hand, from 0.
    public int Selected { get; private set; }

    // Null when the selected slot is empty.
    public ThrowableItem InHand => GetItem(Selected);

    // What is on the bag.
    public IReadOnlyList<ThrowableItem> Packed => packed;

    // Raised after anything here changed, so UI only has to refresh then.
    public event Action Changed;

    // ------------------------------------------------------------------
    // Looking
    // ------------------------------------------------------------------
    public ThrowableItem GetItem(int slot) => slots[slot].Count > 0 ? slots[slot][slots[slot].Count - 1] : null;

    public int GetStackSize(int slot) => slots[slot].Count;

    // Everything in this slot, what is in hand first.
    public List<ThrowableItem> GetStack(int slot)
    {
        List<ThrowableItem> stack = new List<ThrowableItem>(slots[slot]);
        stack.Reverse();
        return stack;
    }

    // Everything like this on the bag, itself first.
    public List<ThrowableItem> GetPacked(ThrowableItem item)
    {
        List<ThrowableItem> same = packed.FindAll(i => i != item && IsSame(i, item));
        same.Insert(0, item);
        return same;
    }

    // True while the player carries the item with this save id.
    public bool Carries(string saveId) => packed.Exists(i => i.saveId == saveId) || Array.Exists(slots, stack => stack.Exists(i => i.saveId == saveId));

    // The same, but in a hike together also the one of the friend: "id#1".
    public bool CarriesKind(string saveId)
    {
        bool Is(ThrowableItem item) => item.saveId == saveId || CoopGame.IsShared && item.saveId.Split('#')[0] == saveId;
        return packed.Exists(Is) || Array.Exists(slots, stack => stack.Exists(Is));
    }

    // How many of this kind the player carries, wherever they are.
    public int CountOf(ThrowableItem item)
    {
        int count = packed.FindAll(i => IsSame(i, item)).Count;
        foreach (List<ThrowableItem> stack in slots) count += stack.FindAll(i => IsSame(i, item)).Count;
        return count;
    }

    // The first slot this can go to: onto the same kind, or else an empty one. -1 when there is none.
    public int FindHotbarSlot(ThrowableItem item)
    {
        int same = Array.FindIndex(slots, stack => Stacks(item, stack));
        return same >= 0 ? same : Array.FindIndex(slots, stack => stack.Count == 0);
    }

    public bool HasRoomFor(ThrowableItem item) => WhyNotTake(item) == null;

    // Null when it can be picked up.
    public string WhyNotTake(ThrowableItem item)
    {
        if (!HasBackpack) return InHand == null ? null : "You need a backpack to carry more";
        BagLayout.Place place = PlaceOf(item);
        if (place != null) return CountOf(item) < place.maximum ? null : place.fullText;
        return FindHotbarSlot(item) >= 0 ? null : "Your hotbar is full";
    }

    private BagLayout.Place PlaceOf(ThrowableItem item) => bag != null ? bag.For(item) : null;

    private static bool IsSame(ThrowableItem a, ThrowableItem b) => a.itemName == b.itemName;

    private static bool Stacks(ThrowableItem item, List<ThrowableItem> stack) => item.stackable && stack.Count > 0 && stack[0].stackable && IsSame(item, stack[0]);

    // ------------------------------------------------------------------
    // Moving
    // ------------------------------------------------------------------

    // Picks it up: onto a stack of the same thing in the hotbar, or else to its place on the bag. Without a
    // backpack it comes to hand.
    public bool Take(ThrowableItem item)
    {
        if (!HasRoomFor(item)) return false;

        int slot = !HasBackpack ? Selected : Array.FindIndex(slots, stack => Stacks(item, stack));
        if (slot < 0 && PlaceOf(item) == null) slot = FindHotbarSlot(item);
        if (slot >= 0) slots[slot].Insert(0, item); // at the back, so what is in hand stays in hand
        else packed.Add(item);
        item.PutAway();
        Changed?.Invoke();
        return true;
    }

    // For an item that is thrown or dropped.
    public void Remove(ThrowableItem item)
    {
        if (TakeOut(item)) Changed?.Invoke();
    }

    private bool TakeOut(ThrowableItem item) => packed.Remove(item) | Array.Exists(slots, stack => stack.Remove(item));

    public void Select(int hotbarSlot)
    {
        if (hotbarSlot == Selected || !HasBackpack) return;
        Selected = hotbarSlot;
        Changed?.Invoke();
    }

    // Things of one kind, from the bag or from another slot. What was in the slot makes way: it goes to the slot
    // they came from, or to its own place on the bag. False when that can't be done; then nothing changes.
    public bool PutInHotbar(List<ThrowableItem> items, int slot)
    {
        List<ThrowableItem> stack = slots[slot];
        if (stack.Contains(items[0])) return true;
        if (stack.Count > 0 && !Stacks(items[0], stack))
        {
            int from = Array.FindIndex(slots, s => s.Contains(items[0]));
            bool swap = from >= 0 && slots[from].Count == items.Count;
            if (!swap && PlaceOf(stack[0]) == null) return false;
            List<ThrowableItem> old = new List<ThrowableItem>(stack);
            stack.Clear();
            foreach (ThrowableItem item in items) TakeOut(item);
            if (swap) slots[from].AddRange(old);
            else packed.AddRange(old);
        }
        foreach (ThrowableItem item in items) TakeOut(item);
        stack.InsertRange(0, items);
        Changed?.Invoke();
        return true;
    }

    // To their own places on the bag. False when they have none.
    public bool PutOnBag(List<ThrowableItem> items)
    {
        if (PlaceOf(items[0]) == null) return false;
        foreach (ThrowableItem item in items) TakeOut(item);
        packed.AddRange(items);
        Changed?.Invoke();
        return true;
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

    // What is in hand stays there: it is in the hotbar already.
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

    // The save ids of the items in every slot of the hotbar, and after that of everything on the bag, with commas
    // between them. Empty for an empty slot.
    public List<string> GetSaveSlots()
    {
        List<string> saved = new List<string>();
        foreach (List<ThrowableItem> stack in slots) saved.Add(string.Join(",", stack.ConvertAll(item => item.saveId)));
        List<string> onBag = packed.ConvertAll(item => item.saveId);
        onBag.AddRange(absent);
        saved.Add(string.Join(",", onBag));
        return saved;
    }

    // 'find' gives the item with a save id, or null when there is no such thing. Saves from before the bag had places
    // have 24 slots after the hotbar; everything in those goes to its place. More than fits is never thrown away.
    public void LoadSaveSlots(List<string> saved, int selected, Func<string, ThrowableItem> find)
    {
        for (int i = 0; i < saved.Count; i++)
        {
            foreach (string id in saved[i].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (Carries(id)) continue;
                ThrowableItem item = find(id);
                if (item == null)
                {
                    if (!absent.Contains(id)) absent.Add(id);
                    continue;
                }
                if (i < HotbarSize) slots[i].Add(item);
                else packed.Add(item);
                item.PutAway();
            }
        }

        // Something without a place on the bag can only be reached in the hotbar.
        foreach (ThrowableItem item in packed.FindAll(i => PlaceOf(i) == null))
        {
            int free = FindHotbarSlot(item);
            if (free < 0) continue;
            packed.Remove(item);
            slots[free].Add(item);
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
