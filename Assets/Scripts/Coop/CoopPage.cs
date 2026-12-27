using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The page for hiking together, in the start menu (HIKE TOGETHER) and in the Escape menu (INVITE A FRIEND). The menus make it
// when they open, from parts that they have already, so it looks like them and isn't in the scenes.
public class CoopPage : MonoBehaviour
{
    private const int CodeSize = 84, Longest = 8;
    private const float Below = 262f, Step = 76f, Dots = 470f;

    private enum View { Choose, Type, Busy, Open, Inside }

    private static CoopPage typing;
    private static int typedAt = -1;

    // The letters are for the code, and not for walking through the menu.
    public static bool IsTyping => typing != null && typing.isActiveAndEnabled || typedAt == Time.frameCount;

    public CanvasGroup Group { get; private set; }

    // Goes back to the lines of the menu.
    public System.Action Back;
    // The start menu begins the hike: true = at the very beginning.
    public System.Action<bool> Begin;
    // Only in the Escape menu, for a hike alone that becomes one for two.
    public System.Action OpenThisHike;

    private bool inMenu, asked, continues, canContinue;
    private Text words, code, note;
    private Button goOn, host, join, enter, copy, start, stop, back;
    private ColorRow colors;
    private string typed = "";
    private float copiedAt = -10f;
    private View view = (View)(-1);
    private Keyboard keys;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        typing = null;
        typedAt = -1;
    }

    // 'settings' = the settings page of the same menu, which has a title, a dark cloud behind the text and a BACK.
    public static CoopPage Make(CanvasGroup settings, Button backLine, string title, bool inStartMenu)
    {
        RectTransform like = (RectTransform)settings.transform;
        GameObject made = new GameObject("CoopPage", typeof(RectTransform));
        made.SetActive(false);
        RectTransform rect = (RectTransform)made.transform;
        rect.SetParent(like.parent, false);
        rect.SetSiblingIndex(like.GetSiblingIndex());
        rect.anchorMin = like.anchorMin;
        rect.anchorMax = like.anchorMax;
        rect.pivot = like.pivot;
        rect.anchoredPosition = like.anchoredPosition;
        rect.sizeDelta = like.sizeDelta;
        CoopPage page = made.AddComponent<CoopPage>();
        page.Group = made.AddComponent<CanvasGroup>();
        page.inMenu = inStartMenu;
        page.Build(like, backLine, title);
        return page;
    }

    private void Build(RectTransform like, Button line, string title)
    {
        Instantiate(like.Find("Dusk"), transform).name = "Dusk";
        Text heading = Instantiate(like.Find("Title"), transform).GetComponent<Text>();
        heading.name = "Title";
        heading.text = title;
        heading.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text plain = like.GetComponentInChildren<SettingsPanel>(true).volumeValue;
        words = MakeWords("Words", plain, 28, 108f, 110f);
        note = MakeWords("Note", plain, 26, 392f, 70f);
        code = Instantiate(heading, transform);
        code.name = "Code";
        code.fontSize = CodeSize;
        Place(code.rectTransform, 0f, 196f, 520f, CodeSize * 1.2f);

        goOn = MakeLine("GoOnLine", line, "CONTINUE TOGETHER", Below, 48, () => { continues = true; CoopGame.Host(); });
        host = MakeLine("HostLine", line, "HOST A HIKE", Below, 48, () => { continues = false; CoopGame.Host(); });
        join = MakeLine("JoinLine", line, "JOIN A FRIEND", Below + Step, 48, () => { typed = ""; asked = true; CoopGame.Notice = null; });
        enter = MakeLine("EnterLine", line, "JOIN", Below + Step * 0.8f, 48, Enter);
        copy = MakeLine("CopyLine", line, "COPY", 222f, 36, () => { GUIUtility.systemCopyBuffer = CoopGame.Code; copiedAt = Time.unscaledTime; });
        start = MakeLine("BeginLine", line, "START HIKING", Below + Step * 0.75f, 48, () => { if (CoopGame.Now == CoopGame.Phase.Open) Begin?.Invoke(!continues); });
        stop = MakeLine("StopLine", line, "STOP HOSTING", 0f, 36, () => { CoopGame.Leave(); if (!inMenu) Back(); });
        back = MakeLine("BackLine", line, "BACK", 556f, 36, null);
        back.onClick.AddListener(StepBack);
        colors = ColorRow.Make(Group, plain, 0f, Dots);
    }

    // ---- Opening and going back ----

    public void Open()
    {
        asked = false;
        typed = "";
        canContinue = inMenu && CoopSave.Exists;
        if (!inMenu && CoopGame.Now == CoopGame.Phase.Off) OpenThisHike();
    }

    public Selectable First => view == View.Choose ? canContinue ? goOn : host : view == View.Type ? enter : view == View.Open && inMenu ? start : view == View.Open ? copy : back;

    // Escape and BACK: one step at a time. In the start menu, leaving the page also ends what was opened there.
    public void StepBack()
    {
        if (inMenu && view != View.Choose)
        {
            MenuSounds.Play(MenuSound.Back);
            asked = false;
            CoopGame.Leave();
            return;
        }
        if (!inMenu && view == View.Busy) CoopGame.Leave();
        CoopGame.Notice = null;
        Back();
    }

    private void Enter()
    {
        if (view != View.Type) return;
        if (typed.Length == 0) CoopGame.Notice = "Type the code first.";
        else CoopGame.Join(typed);
    }

    // ---- Typing the code ----

    private void OnEnable()
    {
        view = (View)(-1);
        keys = Keyboard.current;
        if (keys != null) keys.onTextInput += Type;
    }

    private void OnDisable()
    {
        if (keys != null) keys.onTextInput -= Type;
        if (typing == this) typing = null;
    }

    private void Type(char letter)
    {
        if (view != View.Type || Group.alpha < 0.5f || typed.Length >= Longest) return;
        if (letter < 128 && char.IsLetterOrDigit(letter)) typed += char.ToUpperInvariant(letter);
    }

    private void Paste()
    {
        string clean = "";
        foreach (char one in GUIUtility.systemCopyBuffer ?? "") if (one < 128 && char.IsLetterOrDigit(one)) clean += char.ToUpperInvariant(one);
        if (clean != "") typed = clean.Length <= Longest ? clean : clean.Substring(0, Longest);
    }

    private void TypeKeys()
    {
        if (keys == null || Group.alpha < 0.5f) return;
        typedAt = Time.frameCount;
        if (keys.backspaceKey.wasPressedThisFrame && typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
        if (keys.vKey.wasPressedThisFrame && keys.ctrlKey.isPressed)
        {
            Paste();
            return;
        }
        EventSystem events = EventSystem.current;
        if (events == null) return;
        // The arrows still work, and Enter joins unless BACK is chosen.
        if (keys.downArrowKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame)
        {
            Button next = events.currentSelectedGameObject == enter.gameObject ? back : enter;
            events.SetSelectedGameObject(next.gameObject);
            MenuSounds.Hover(next.gameObject);
        }
        if (!keys.enterKey.wasPressedThisFrame && !keys.numpadEnterKey.wasPressedThisFrame) return;
        if (events.currentSelectedGameObject == back.gameObject) StepBack();
        else
        {
            MenuSounds.Play(MenuSound.Press);
            Enter();
        }
    }

    // ---- What is shown ----

    private void Update()
    {
        View next = CoopGame.Now switch
        {
            CoopGame.Phase.Busy => View.Busy,
            CoopGame.Phase.Open => View.Open,
            CoopGame.Phase.Inside => View.Inside,
            _ => asked && inMenu ? View.Type : View.Choose,
        };
        if (next != view) Change(next);
        if (view == View.Type) TypeKeys();
        ShowWords();

        // The friend's hike begins, or was busy already.
        if (inMenu && view == View.Inside && CoopGame.IsConnected && CoopGame.HostIsHiking) Begin?.Invoke(CoopGame.HostBeginsNow);
    }

    private void Change(View to)
    {
        view = to;
        typing = to == View.Type ? this : null;
        Show(goOn, to == View.Choose && canContinue);
        Show(host, to == View.Choose && inMenu);
        float lower = canContinue ? Step : 0f;
        ((RectTransform)host.transform).anchoredPosition = new Vector2(-Pad, -Below - lower);
        ((RectTransform)join.transform).anchoredPosition = new Vector2(-Pad, -Below - Step - lower);
        SetLine(start, continues ? "CONTINUE HIKING" : "START HIKING");
        Show(join, to == View.Choose && inMenu);
        Show(enter, to == View.Type);
        Show(copy, to == View.Open);
        Show(start, to == View.Open && inMenu);
        Show(stop, to == View.Open && !inMenu);
        Show(colors, to == View.Open || to == View.Inside);
        Show(code, to == View.Open || to == View.Type);
        SetLine(back, to == View.Open && inMenu ? "STOP HOSTING" : to == View.Inside ? "LEAVE" : to == View.Busy ? "CANCEL" : "BACK");
        float top = to == View.Open && inMenu ? 398f : to == View.Choose && inMenu ? 436f + lower : to == View.Type ? 436f : to == View.Inside ? 200f : 330f;
        Place(note.rectTransform, 0f, top, 660f, 70f);
        ((RectTransform)stop.transform).anchoredPosition = new Vector2(-Pad, -386f);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void ShowWords()
    {
        words.text = view switch
        {
            View.Choose => inMenu ? "Walk with a friend, each on your own computer." : "",
            View.Type => "Type the code of your friend.",
            View.Busy => "One moment...",
            View.Open => CoopGame.IsShared && !inMenu ? "Your own hike stays saved as it is now.\nThe hike together gets a save of its own." : "Give this code to your friend.\nThe hike is saved on this computer.",
            View.Inside => "You're in.",
            _ => "",
        };
        bool blink = Time.unscaledTime % 1f < 0.55f;
        code.text = view == View.Type ? typed + (blink && typed.Length < Longest ? "_" : "") : CoopGame.Code;
        note.text = view switch
        {
            View.Open => CoopGame.IsConnected ? "Your friend is here." : CoopGame.Notice ?? "Waiting for your friend...",
            View.Inside => "Waiting for your friend to start the hike.",
            _ => CoopGame.Notice ?? "",
        };
        if (view != View.Open) return;
        ((RectTransform)copy.transform).anchoredPosition = new Vector2(code.preferredWidth + 34f - Pad, -222f);
        SetLine(copy, Time.unscaledTime - copiedAt < 1.6f ? "COPIED" : "COPY");
    }

    // ---- Parts ----

    private const float Pad = 24f; // around a line, like in TextMenu

    private Button MakeLine(string name, Button like, string content, float top, int size, System.Action does)
    {
        Button line = CloneLine(like, transform, name, content, size);
        ((RectTransform)line.transform).anchoredPosition = new Vector2(-Pad, -top);
        if (does != null) line.onClick.AddListener(() => { MenuSounds.Play(MenuSound.Press); does(); });
        return line;
    }

    public static Button CloneLine(Button like, Transform parent, string name, string content, int size)
    {
        Button line = Instantiate(like, parent);
        line.name = name;
        line.onClick = new Button.ButtonClickedEvent();
        line.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        line.GetComponent<MenuLine>().label.fontSize = size;
        SetLine(line, content);
        line.gameObject.SetActive(true);
        return line;
    }

    public static void SetLine(Button line, string content)
    {
        Text label = line.GetComponent<MenuLine>().label;
        if (label.text == content && label.preferredWidth + Pad * 2f == ((RectTransform)line.transform).sizeDelta.x) return;
        label.text = content;
        ((RectTransform)line.transform).sizeDelta = new Vector2(label.preferredWidth + Pad * 2f, label.fontSize * 1.36f);
    }

    private Text MakeWords(string name, Text like, int size, float top, float high)
    {
        Text text = Instantiate(like, transform);
        text.name = name;
        text.fontSize = size;
        text.text = "";
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.lineSpacing = 1.15f;
        Place(text.rectTransform, 0f, top, 660f, high);
        return text;
    }

    private static void Place(RectTransform rect, float left, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(left, -top);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Show(Component part, bool on)
    {
        if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
    }
}
