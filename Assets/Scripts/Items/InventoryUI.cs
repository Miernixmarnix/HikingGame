using UnityEngine;
using UnityEngine.InputSystem;

// The inventory screen. Tab opens and closes it once the player wears the backpack, and until they
// have done that once, a big message at the bottom left tells them so. The slots are still empty.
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

    private const float SlideTime = 0.45f;

    private Vector2 messagePosition;
    private float messageTime;

    private void Awake()
    {
        Current = this;
        messagePosition = message.anchoredPosition;
        panel.SetActive(false);
        message.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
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
    }

    private void Open()
    {
        inventory.MarkInventoryOpened();
        panel.SetActive(true);
        cameraController.SetCursorLocked(false);
    }

    public void Close()
    {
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
