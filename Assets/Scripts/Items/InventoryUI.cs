using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The backpack and the hotbar. Tab slides the bag to the middle of the screen once the player wears it (see
// BackpackView), and until they have done that once, a line of text at the bottom left tells them so.
// With the bag open the mouse is a hand: drag an item to the hotbar, back to the bag, or far away to drop it on the
// ground. A click sends it to the hotbar or back. Beside an item, the hand turns the bag around.
// Trailhead > Setup Backpack And Items creates and wires it.
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Current { get; private set; }

    // From the moment that Tab is pressed until it is pressed again. The bag may still be sliding away after that.
    public static bool IsOpen { get; private set; }

    public Inventory inventory;
    public PlayerMovement player;
    public CameraController cameraController;
    public ItemHolder holder;
    public BackpackView view;

    [Tooltip("The line of text at the bottom left.")]
    public CanvasGroup message;
    [Tooltip("Seconds in which it fades in and out.")]
    public float messageFade = 0.6f;

    [Header("Bag")]
    [Tooltip("Darkens the world behind the bag.")]
    public Image dim;
    [Range(0f, 1f)] public float dimStrength = 0.42f;
    [Tooltip("How to close it, at the bottom left.")]
    public CanvasGroup closeText;
    [Tooltip("The name of the item under the hand.")]
    public Text itemLabel;
    [Tooltip("How far beside the bag letting go still puts an item back, in units of a 1080 high screen. Farther away it falls on the ground.")]
    public float dropDistance = 80f;

    [Header("Hand")]
    public Image hand;
    public Sprite openHand, closedHand;

    [Header("Hotbar")]
    public GameObject hotbar;
    public ItemSlotUI[] hotbarSlots;

    private const float ClickTime = 0.22f, ClickMove = 9f, LabelGap = 22f, NoticeTime = 1.6f;

    private Canvas canvas;
    private CanvasGroup labelGroup;
    private bool slotsChanged = true;
    private readonly List<ThrowableItem> dragged = new List<ThrowableItem>();
    private int draggedFrom = -1;       // a slot of the hotbar, or -1 for the bag
    private int hoveredSlot = -1;
    private bool turning;
    private Vector2 pressedAt, lastPointer;
    private float pressedTime, noticeUntil;
    private string notice;

    private void Awake()
    {
        Current = this;
        IsOpen = false;
        canvas = GetComponent<Canvas>();
        labelGroup = itemLabel.GetComponent<CanvasGroup>();
        message.alpha = closeText.alpha = labelGroup.alpha = 0f;
        hand.enabled = dim.enabled = false;
        hotbar.SetActive(false);
        inventory.Changed += OnInventoryChanged;
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.Changed -= OnInventoryChanged;
        if (Current != this) return;
        Current = null;
        IsOpen = false;
    }

    private void Update()
    {
        // During story moments there is no time to look in a bag.
        bool available = inventory.HasBackpack && player.ControlFactor >= 1f;
        if (IsOpen && !available) Close();

        Keyboard kb = Keyboard.current;
        if (available && !PauseMenu.IsPaused && !CoopChat.IsTyping && kb != null && kb.tabKey.wasPressedThisFrame)
        {
            if (IsOpen) Close();
            else Open();
        }

        bool explain = available && !inventory.HasOpenedInventory && !PauseMenu.IsPaused;
        message.alpha = Mathf.MoveTowards(message.alpha, explain ? 1f : 0f, Time.unscaledDeltaTime / (IsOpen ? 0.1f : messageFade));
        hotbar.SetActive(available);
        if (IsOpen) UseHand(Mouse.current);
        if (slotsChanged) ShowSlots();
    }

    // After everything has moved.
    private void LateUpdate()
    {
        closeText.alpha = Mathf.MoveTowards(closeText.alpha, IsOpen ? 1f : 0f, Time.unscaledDeltaTime / 0.2f);
        if (view.IsVisible)
        {
            view.Move(lastPointer);
            dim.enabled = true;
            dim.color = new Color(0f, 0f, 0f, dimStrength * view.Slide);
            ShowLabel();
        }
        else
        {
            dim.enabled = false;
            labelGroup.alpha = 0f;
        }
        view.Draw();
    }

    private void OnInventoryChanged() => slotsChanged = true;

    // What the hand holds is not in its slot.
    private void ShowSlots()
    {
        slotsChanged = false;
        for (int i = 0; i < hotbarSlots.Length; i++)
        {
            List<ThrowableItem> stack = inventory.GetStack(i);
            stack.RemoveAll(dragged.Contains);
            hotbarSlots[i].Show(stack.Count > 0 ? stack[0] : null, stack.Count, i == inventory.Selected);
        }
        List<ThrowableItem> onBag = new List<ThrowableItem>(inventory.Packed);
        onBag.RemoveAll(item => dragged.IndexOf(item) > 0); // the first one is in the hand, and stands for the others
        view.Show(onBag);
    }

    // ------------------------------------------------------------------
    // The hand
    // ------------------------------------------------------------------
    private void UseHand(Mouse mouse)
    {
        if (mouse == null) return;
        Cursor.visible = false; // the hand is the cursor
        Vector2 pointer = mouse.position.ReadValue(), moved = pointer - lastPointer;
        lastPointer = pointer;
        int slot = System.Array.FindIndex(hotbarSlots, s => RectTransformUtility.RectangleContainsScreenPoint(s.Rect, pointer));

        bool down = mouse.leftButton.isPressed || mouse.rightButton.isPressed;
        if (dragged.Count > 0)
        {
            if (!mouse.leftButton.isPressed) LetGo(pointer, slot);
        }
        else if (turning)
        {
            if (down) view.Turn(moved / Screen.height, Time.unscaledDeltaTime);
            else turning = false;
        }
        else
        {
            ThrowableItem under = slot >= 0 ? null : view.Feel(pointer);
            if (slot >= 0) view.Feel(new Vector2(-9999f, -9999f)); // nothing on the bag
            if (mouse.leftButton.wasPressedThisFrame && slot >= 0 && inventory.GetItem(slot) != null) Grab(inventory.GetStack(slot), slot, pointer);
            else if (mouse.leftButton.wasPressedThisFrame && under != null) Grab(inventory.GetPacked(under), -1, pointer);
            else if (slot < 0 && (mouse.rightButton.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame)) turning = true;
        }

        ShowHover(slot);
        hand.enabled = true;
        hand.sprite = dragged.Count > 0 || turning ? closedHand : openHand;
        hand.transform.position = pointer;
        bool canGrab = view.Hovered != null || (slot >= 0 && inventory.GetItem(slot) != null) || dragged.Count > 0;
        hand.transform.localScale = Vector3.one * Mathf.MoveTowards(hand.transform.localScale.x, canGrab ? 1.12f : 1f, Time.unscaledDeltaTime * 1.5f);
    }

    // One of them, or all with Shift.
    private void Grab(List<ThrowableItem> stack, int from, Vector2 pointer)
    {
        bool everything = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
        dragged.AddRange(everything ? stack : stack.GetRange(0, 1));
        draggedFrom = from;
        pressedAt = pointer;
        pressedTime = Time.unscaledTime;
        view.Carry(dragged[0], pointer);
        slotsChanged = true;
    }

    private void LetGo(Vector2 pointer, int slot)
    {
        List<ThrowableItem> items = new List<ThrowableItem>(dragged);
        ThrowableItem first = items[0];
        bool click = Time.unscaledTime - pressedTime < ClickTime && (pointer - pressedAt).magnitude < ClickMove * canvas.scaleFactor;
        if (click) slot = draggedFrom < 0 ? inventory.FindHotbarSlot(first) : -1;

        StopDragging();
        if (click && draggedFrom < 0 && slot < 0) Say("Your hotbar is full");
        else if (slot >= 0)
        {
            if (!inventory.PutInHotbar(items, slot) || draggedFrom == slot) return;
            view.FlyAway(first, hotbarSlots[slot].Rect.TransformPoint(hotbarSlots[slot].Rect.rect.center));
        }
        else if (click || view.IsNear(pointer, dropDistance))
        {
            if (draggedFrom >= 0 && !inventory.PutOnBag(items)) return;
            view.Show(inventory.Packed);
            foreach (ThrowableItem item in items) view.ComeFrom(item, pointer);
        }
        else
        {
            foreach (ThrowableItem item in items)
            {
                view.Forget(item);
                holder.DropFromBag(item);
            }
        }
    }

    private void StopDragging()
    {
        dragged.Clear();
        view.LetGo();
        slotsChanged = true;
    }

    private void ShowHover(int slot)
    {
        if (slot == hoveredSlot) return;
        if (hoveredSlot >= 0) hotbarSlots[hoveredSlot].ShowHover(false);
        if (slot >= 0) hotbarSlots[slot].ShowHover(true);
        hoveredSlot = slot;
    }

    // ------------------------------------------------------------------
    // Text
    // ------------------------------------------------------------------
    private void Say(string text)
    {
        notice = text;
        noticeUntil = Time.unscaledTime + NoticeTime;
    }

    // Beside the item, never across it.
    private void ShowLabel()
    {
        ThrowableItem item = dragged.Count > 0 ? dragged[0] : view.Hovered;
        string text = null;
        Rect beside = new Rect(lastPointer, Vector2.zero);
        float unit = canvas.scaleFactor;
        if (IsOpen && item != null)
        {
            text = char.ToUpper(item.itemName[0]) + item.itemName.Substring(1);
            if (dragged.Count > 1) text += $"  ×{dragged.Count}";
            if (dragged.Count > 0 && hoveredSlot < 0 && !view.IsNear(lastPointer, dropDistance)) text = "Let go to drop";
            view.TryGetRect(item, out beside);
        }
        else if (IsOpen && hoveredSlot >= 0 && inventory.GetItem(hoveredSlot) != null)
        {
            text = inventory.GetItem(hoveredSlot).itemName;
            text = char.ToUpper(text[0]) + text.Substring(1);
        }
        if (IsOpen && Time.unscaledTime < noticeUntil) text = notice;

        labelGroup.alpha = Mathf.MoveTowards(labelGroup.alpha, text != null ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
        if (text == null) return;
        itemLabel.text = text;

        float width = itemLabel.preferredWidth * unit, gap = LabelGap * unit;
        // The hand is about this wide.
        float right = Mathf.Max(beside.xMax, lastPointer.x + 20f * unit) + gap, left = Mathf.Min(beside.xMin, lastPointer.x - 20f * unit) - gap - width;
        // To the side that is away from the bag while something is carried off.
        bool toLeft = dragged.Count > 0 && lastPointer.x < Screen.width * 0.5f && left > gap;
        float x = !toLeft && right + width < Screen.width - gap ? right : left;
        // Above the hotbar, never across its slots.
        float y = hoveredSlot >= 0 ? hotbarSlots[hoveredSlot].Rect.TransformPoint(hotbarSlots[hoveredSlot].Rect.rect.max).y + gap * 1.2f : Mathf.Clamp(lastPointer.y, gap * 2f, Screen.height - gap * 2f);
        itemLabel.transform.position = new Vector3(Mathf.Round(x), Mathf.Round(y));
    }

    // ------------------------------------------------------------------
    // Opening and closing
    // ------------------------------------------------------------------
    private void Open()
    {
        inventory.MarkInventoryOpened();
        IsOpen = true;
        noticeUntil = 0f;
        lastPointer = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(Screen.width, Screen.height) * 0.5f;
        view.Open();
        cameraController.SetCursorLocked(false);
        Cursor.visible = false;
    }

    // What the hand holds goes back to where it was.
    public void Close()
    {
        StopDragging();
        turning = false;
        ShowHover(-1);
        IsOpen = false;
        view.Close();
        hand.enabled = false;
        cameraController.SetCursorLocked(true);
    }
}
