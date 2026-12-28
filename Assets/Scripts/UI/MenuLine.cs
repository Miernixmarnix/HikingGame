using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A line of text in the start menu or the Escape menu that can be chosen with the mouse or the keyboard: it turns a little
// green and moves a bit to the right.
public class MenuLine : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public Text label;
    public Color restColor = Color.white;
    public Color chosenColor = new Color32(168, 214, 178, 255);
    public float shift = 12f;

    private const float Seconds = 0.14f;

    private Vector2 home;
    private float amount;
    private bool chosen;

    // The keys are for something else: choosing a key, or typing a code or a message.
    public static bool KeysAreTaken => KeyRow.IsListening || CoopPage.IsTyping || CoopChat.IsTyping;

    // For a menu, every frame: the first press of an arrow key (or W or S) chooses the first line. After that
    // Unity moves the choice.
    public static void ChooseWithKeys(Selectable first)
    {
        EventSystem events = EventSystem.current;
        Keyboard keys = Keyboard.current;
        if (events == null || keys == null) return;
        events.sendNavigationEvents = !KeysAreTaken; // or the new key would also choose another line
        if (KeysAreTaken) return;
        GameObject chosen = events.currentSelectedGameObject;
        if (chosen != null && chosen.activeInHierarchy) return;
        if (keys.downArrowKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame)
        {
            events.SetSelectedGameObject(first.gameObject);
            MenuSounds.Hover(first.gameObject);
        }
    }

    private void Awake() => home = label.rectTransform.anchoredPosition;

    private void OnDisable()
    {
        chosen = false;
        amount = 0f;
        Show();
    }

    // The mouse and the keyboard share one choice, so two lines are never green at once.
    public void OnPointerEnter(PointerEventData eventData)
    {
        EventSystem.current.SetSelectedGameObject(gameObject);
        MenuSounds.PointerEnter(gameObject, eventData);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        EventSystem events = EventSystem.current; // already gone when the game stops
        if (events != null && events.currentSelectedGameObject == gameObject) events.SetSelectedGameObject(null);
    }

    public void OnSelect(BaseEventData eventData)
    {
        chosen = true;
        if (eventData is AxisEventData) MenuSounds.Hover(gameObject); // the arrow keys
    }

    public void OnDeselect(BaseEventData eventData) => chosen = false;

    private void Update()
    {
        amount = Mathf.MoveTowards(amount, chosen ? 1f : 0f, Time.unscaledDeltaTime / Seconds);
        Show();
    }

    private void Show()
    {
        float t = Mathf.SmoothStep(0f, 1f, amount);
        label.color = Color.Lerp(restColor, chosenColor, t);
        label.rectTransform.anchoredPosition = home + Vector2.right * (shift * t);
    }
}
