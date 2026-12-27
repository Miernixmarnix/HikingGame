using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A row on the Settings page to choose a key: click it, then press a key or a mouse button. Escape keeps
// the old one. TextMenu makes it for both menus.
public class KeyRow : MonoBehaviour
{
    public GameKeys.Action action;
    public Button button, resetButton;
    public Text label;
    [Tooltip("The small text below the row.")]
    public Text note;

    private const float Padding = 26f, Narrowest = 92f, Gap = 12f;

    private static KeyRow listening;
    private static int stoppedAt = -1;

    private int startedAt;

    // Also true in the frame of the key press itself, so that key does nothing else.
    public static bool IsListening => listening != null || stoppedAt == Time.frameCount;

    private void Awake()
    {
        button.onClick.AddListener(Listen);
        resetButton.onClick.AddListener(() => { GameKeys.Reset(action); KeepPlace(); Stop(""); MenuSounds.Play(MenuSound.Press); });
    }

    // The Reset button disappears, so the arrow keys go on from the key itself.
    private void KeepPlace()
    {
        EventSystem events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject == resetButton.gameObject) button.Select();
    }

    private void OnEnable() => Show("");

    private void OnDisable()
    {
        if (listening == this) listening = null;
    }

    private void Listen()
    {
        if (IsListening) return;
        listening = this;
        startedAt = Time.frameCount;
        MenuSounds.Play(MenuSound.Press);
        Show("Press a key or mouse button. Esc to cancel.");
    }

    private void Stop(string message)
    {
        if (listening == this)
        {
            listening = null;
            stoppedAt = Time.frameCount;
        }
        Show(message);
    }

    private void Update()
    {
        if (listening != this || Time.frameCount == startedAt) return;
        string key = GameKeys.PressedNow();
        if (key == null) return;
        if (key == "Keyboard/escape")
        {
            Stop("");
            MenuSounds.Play(MenuSound.Back);
            return;
        }
        string use = GameKeys.UsedFor(key, action);
        if (use != null)
        {
            note.text = $"{GameKeys.NameOf(key)} is already used for {use}.";
            return;
        }
        GameKeys.Set(action, key);
        Stop("");
        MenuSounds.Play(MenuSound.Press);
    }

    private void Show(string message)
    {
        label.text = listening == this ? "..." : GameKeys.NameOf(GameKeys.Get(action));
        note.text = message;
        RectTransform pill = (RectTransform)button.transform, reset = (RectTransform)resetButton.transform;
        pill.sizeDelta = new Vector2(Mathf.Max(Narrowest, label.preferredWidth + Padding * 2f), pill.sizeDelta.y);
        reset.anchoredPosition = pill.anchoredPosition + Vector2.left * (pill.sizeDelta.x + Gap);
        resetButton.gameObject.SetActive(listening != this && !GameKeys.IsDefault(action));
    }
}
