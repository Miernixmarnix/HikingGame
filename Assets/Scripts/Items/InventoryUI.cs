using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The inventory screen and the hotbar. Tab opens and closes the screen once the player wears the
// backpack, and until they have done that once, a big message at the bottom left tells them so.
// While the screen is open, items can be dragged from slot to slot with the mouse.
// Trailhead > Setup Backpack And Items creates and wires it.
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Current { get; private set; }
    public static bool IsOpen => Current != null && Current.panel.activeSelf;

    public Inventory inventory;
    public PlayerMovement player;
    public CameraController cameraController;

    [Tooltip("The inventory screen itself.")]
    public GameObject panel;

    [Tooltip("The big message at the bottom left.")]
    public RectTransform message;

    [Header("Slots")]
    [Tooltip("The hotbar slots first, then those of the backpack.")]
    public ItemSlotUI[] slots;

    [Tooltip("The small bar on screen while playing.")]
    public GameObject hotbar;
    public ItemSlotUI[] hotbarSlots;

    [Tooltip("Name of the item under the mouse.")]
    public Text itemLabel;

    [Tooltip("Follows the mouse while an item is dragged.")]
    public Image dragIcon;

    private const float SlideTime = 0.45f;

    private Vector2 messagePosition;
    private float messageTime;
    private bool slotsChanged = true;
    private int dragged = -1, hovered = -1;

    private void Awake()
    {
        Current = this;
        messagePosition = message.anchoredPosition;
        panel.SetActive(false);
        message.gameObject.SetActive(false);
        hotbar.SetActive(false);
        dragIcon.gameObject.SetActive(false);
        inventory.Changed += OnInventoryChanged;
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.Changed -= OnInventoryChanged;
        if (Current == this) Current = null;
    }

    private void Update()
    {
        // During story moments there is no time to look in a bag.
        bool available = inventory.HasBackpack && player.ControlFactor >= 1f;
        if (IsOpen && !available) Close();

        Keyboard kb = Keyboard.current;
        if (available && !PauseMenu.IsPaused && kb != null && kb.tabKey.wasPressedThisFrame)
        {
            if (IsOpen) Close();
            else Open();
        }

        ShowMessage(available && !inventory.HasOpenedInventory);
        hotbar.SetActive(available && !IsOpen);
        if (IsOpen && !PauseMenu.IsPaused) DragItems();
        if (slotsChanged) ShowSlots();
    }

    private void OnInventoryChanged() => slotsChanged = true;

    private void ShowSlots()
    {
        slotsChanged = false;
        for (int i = 0; i < slots.Length; i++) slots[i].Show(i == dragged ? null : inventory.GetItem(i), inventory.GetStackSize(i), i == inventory.Selected);
        for (int i = 0; i < hotbarSlots.Length; i++) hotbarSlots[i].Show(inventory.GetItem(i), inventory.GetStackSize(i), i == inventory.Selected);
    }

    private void DragItems()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 pointer = mouse.position.ReadValue();
        int under = System.Array.FindIndex(slots, s => RectTransformUtility.RectangleContainsScreenPoint(s.Rect, pointer));

        if (dragged < 0 && under >= 0 && mouse.leftButton.wasPressedThisFrame && inventory.GetItem(under) != null)
        {
            dragged = under;
            dragIcon.sprite = inventory.GetItem(under).icon;
            slotsChanged = true;
        }
        else if (dragged >= 0 && !mouse.leftButton.isPressed)
        {
            if (under >= 0) inventory.Move(dragged, under);
            StopDragging();
        }

        dragIcon.gameObject.SetActive(dragged >= 0);
        dragIcon.transform.position = pointer;

        ShowHover(under);
        int named = dragged >= 0 ? dragged : under;
        ThrowableItem item = named >= 0 ? inventory.GetItem(named) : null;
        itemLabel.text = item != null ? char.ToUpper(item.itemName[0]) + item.itemName.Substring(1) : "";
    }

    private void ShowHover(int slot)
    {
        if (slot == hovered) return;
        if (hovered >= 0) slots[hovered].ShowHover(false);
        if (slot >= 0) slots[slot].ShowHover(true);
        hovered = slot;
    }

    private void StopDragging()
    {
        dragged = -1;
        slotsChanged = true;
        dragIcon.gameObject.SetActive(false);
    }

    private void Open()
    {
        inventory.MarkInventoryOpened();
        panel.SetActive(true);
        cameraController.SetCursorLocked(false);
    }

    public void Close()
    {
        StopDragging();
        ShowHover(-1);
        panel.SetActive(false);
        cameraController.SetCursorLocked(true);
    }

    // Slides in from the left, then gently pulses so it isn't missed.
    private void ShowMessage(bool show)
    {
        if (message.gameObject.activeSelf != show)
        {
            message.gameObject.SetActive(show);
            messageTime = 0f;
        }
        if (!show) return;

        messageTime += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, messageTime / SlideTime);
        message.anchoredPosition = messagePosition + Vector2.left * ((1f - t) * (message.rect.width + messagePosition.x));
        message.localScale = Vector3.one * (1f + 0.02f * Mathf.Sin(messageTime * 4f));
    }
}
