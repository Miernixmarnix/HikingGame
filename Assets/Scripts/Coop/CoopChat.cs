using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// Writing to each other in a hike together: plain white text at the top left. Enter or T opens it, Enter sends, and Escape
// closes it. CoopGame makes it when the friend is there. Nothing of it is kept anywhere.
[DefaultExecutionOrder(-50)] // before everything that listens to keys
public class CoopChat : MonoBehaviour
{
    public const int Longest = 120;
    private const int ShownClosed = 5, ShownOpen = 12, Kept = 40, Size = 24, DotSize = 13;
    private const float Stays = 8f, FadeOut = 1f, FadeIn = 0.15f, HintStays = 9f;      // seconds
    private const float Left = 40f, Top = 36f, Wide = 540f, Highest = 400f, Beside = 24f, Between = 8f; // units of the canvas
    private const float Pause = 0.4f, Window = 8f, RepeatAfter = 0.4f, RepeatEvery = 0.045f;
    private const int MostInWindow = 6, MostHeard = 14;

    private class Row
    {
        public RectTransform rect;
        public CanvasGroup group;
        public Text text;
        public Image dot, edge;
        public float at, place = float.NaN;
    }

    private static CoopChat current;
    private static int shutAt = -1;
    private static bool hinted;

    private readonly List<Row> rows = new List<Row>();
    private readonly List<float> sent = new List<float>(), heard = new List<float>();
    private Canvas canvas;
    private CanvasGroup all;
    private Row line, hint;
    private AudioSource source;
    private PlayerMovement player;
    private Keyboard listened;
    private string draft = "";
    private bool open;
    private int openedAt;
    private float erases, lastSound = -10f, hintLeft, blink;

    // The keys are for the message, and not for walking. Also in the frame in which it closes.
    public static bool IsTyping => current != null && current.open || shutAt == Time.frameCount;

    // For tests.
    public static string Report => current == null ? "no chat" : $"open {current.open} draft '{current.draft}' rows {string.Join(" | ", current.rows.ConvertAll(one => $"{one.group.alpha:0.0} {one.text.text}"))} hint {current.hint.group.alpha:0.0}";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        shutAt = -1;
        hinted = false;
    }

    // The friend is there. A chat of before is gone.
    public static void Begin()
    {
        End();
        current = new GameObject("Chat").AddComponent<CoopChat>();
        DontDestroyOnLoad(current.gameObject);
    }

    public static void End()
    {
        if (current == null) return;
        if (current.open) shutAt = Time.frameCount;
        Destroy(current.gameObject);
        current = null;
    }

    public static void Hear(string message)
    {
        if (current != null) current.Take(message);
    }

    // ---- Making ----

    private void Awake()
    {
        all = PlayerThoughts.MakeCanvas(transform);
        canvas = all.GetComponent<Canvas>();
        canvas.name = "Chat Canvas";
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.SetKind(SoundKind.Objects);
        line = MakeRow("Draft", "");
        hint = MakeRow("Hint", "Enter to chat");
        line.group.alpha = hint.group.alpha = 0f;
        hint.dot.enabled = hint.edge.enabled = false;
        hint.text.rectTransform.anchoredPosition = Vector2.zero;
        hintLeft = hinted ? 0f : HintStays;
    }

    private Row MakeRow(string name, string words)
    {
        Row row = new Row { rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(), at = Time.unscaledTime };
        row.rect.SetParent(canvas.transform, false);
        ToTopLeft(row.rect);
        row.group = row.rect.gameObject.AddComponent<CanvasGroup>();
        // A light edge, or a black dot would be gone at night.
        row.edge = ColorRow.MakeDot(row.rect, DotSize + 4f, new Color(1f, 1f, 1f, 0.75f));
        row.dot = ColorRow.MakeDot(row.rect, DotSize, Color.white);
        foreach (Image dot in new[] { row.edge, row.dot })
        {
            ToTopLeft(dot.rectTransform);
            dot.rectTransform.pivot = Vector2.one * 0.5f;
            dot.rectTransform.anchoredPosition = new Vector2(DotSize * 0.5f + 2f, -Size * 0.62f);
        }
        row.text = PlayerThoughts.MakeText(row.rect, null, 1f);
        row.text.font = CoopSettings.Current.chatFont;
        row.text.fontSize = Size;
        row.text.supportRichText = false; // what somebody writes is only text
        row.text.alignment = TextAnchor.UpperLeft;
        row.text.horizontalOverflow = HorizontalWrapMode.Wrap;
        row.text.text = words;
        ToTopLeft(row.text.rectTransform);
        row.text.rectTransform.anchoredPosition = new Vector2(Beside, 0f);
        row.text.rectTransform.sizeDelta = new Vector2(Wide - Beside, 40f);
        return row;
    }

    private static void ToTopLeft(RectTransform rect) => rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);

    private void OnDestroy() => Listen(null);

    // ---- Messages ----

    // Letters, digits and signs that the font really has, on one line. Everything else would be an empty box.
    public static string Clean(string text)
    {
        System.Text.StringBuilder clean = new System.Text.StringBuilder();
        foreach (char one in text ?? "")
        {
            char put = one == '\t' || one == '\n' || one == '\u00A0' ? ' ' : one;
            if (IsKnown(put)) clean.Append(put);
        }
        return clean.ToString();
    }

    private static bool IsKnown(char one) => one >= ' ' && one <= '~' || one >= '\u00A1' && one <= '\u017F' && one != '\u00AD' || one >= '\u0391' && one <= '\u03C9' && one != '\u03A2'
        || one >= '\u0410' && one <= '\u044F' || one >= '\u2013' && one <= '\u2014' || one >= '\u2018' && one <= '\u201E' && one != '\u201B' || one == '\u2026' || one == '\u20AC';

    private void Take(string message)
    {
        // The other game already takes care of both. This is for one that doesn't.
        if (!IsFree(heard, MostHeard)) return;
        message = Clean(message).Trim();
        if (message.Length > Longest) message = message.Substring(0, Longest);
        if (message == "") return;
        heard.Add(Time.unscaledTime);
        Add("Friend: " + message, CoopGame.FriendColor);
        if (Time.unscaledTime < lastSound + 0.5f) return;
        lastSound = Time.unscaledTime;
        source.PlayOneShot(CoopSettings.Current.chatSound, CoopSettings.Current.chatVolume);
    }

    private static bool IsFree(List<float> times, int most)
    {
        times.RemoveAll(one => one < Time.unscaledTime - Window);
        return times.Count < most;
    }

    private void Add(string words, Color color)
    {
        Row row = MakeRow("Message", words);
        row.dot.color = color;
        row.group.alpha = 0f;
        rows.Add(row);
        if (rows.Count <= Kept) return;
        Destroy(rows[0].rect.gameObject);
        rows.RemoveAt(0);
    }

    private void Send()
    {
        string message = draft.Trim();
        // Too quick: it stays there to send a moment later.
        if (message != "" && (!IsFree(sent, MostInWindow) || sent.Count > 0 && Time.unscaledTime < sent[sent.Count - 1] + Pause)) return;
        if (message != "")
        {
            sent.Add(Time.unscaledTime);
            CoopGame.SendChat(message);
            Add("You: " + message, PlayerSettings.Chosen.color);
        }
        draft = "";
        Shut();
    }

    // ---- Keys ----

    private bool CanWrite()
    {
        if (!CoopGame.IsConnected || StartMenu.IsOpen || PauseMenu.IsPaused || InventoryUI.IsOpen) return false;
        if (WinScene.IsOn) return WinScene.IsShown;
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        return player != null && player.ControlFactor >= 1f;
    }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        Listen(keys);
        if (keys == null) return;
        bool enter = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
        if (!CanWrite())
        {
            if (open) Shut(); // what was written stays for the next time
            return;
        }
        if (!open)
        {
            if (!enter && !(keys.tKey.wasPressedThisFrame && !keys.ctrlKey.isPressed && !keys.altKey.isPressed && GameKeys.Get(GameKeys.Action.Zoom) != "Keyboard/t") || WinScene.IsChoosing && enter) return;
            open = true;
            openedAt = Time.frameCount;
            hintLeft = Mathf.Min(hintLeft, FadeOut);
            return;
        }
        if (keys.escapeKey.wasPressedThisFrame) { Shut(); return; }
        if (enter) { Send(); return; }
        if (keys.ctrlKey.isPressed && keys.vKey.wasPressedThisFrame) Put(GUIUtility.systemCopyBuffer);
        Erase(keys);
    }

    private void Shut()
    {
        open = false;
        shutAt = Time.frameCount;
    }

    private void Erase(Keyboard keys)
    {
        ButtonControl key = keys.backspaceKey;
        if (!key.isPressed) return;
        if (key.wasPressedThisFrame) erases = Time.unscaledTime + RepeatAfter;
        else if (Time.unscaledTime < erases) return;
        else erases = Time.unscaledTime + RepeatEvery;
        if (draft.Length == 0) return;
        int from = draft.Length - 1;
        if (keys.ctrlKey.isPressed) from = Mathf.Max(draft.TrimEnd().LastIndexOf(' ') + 1, 0); // a whole word
        draft = draft.Substring(0, from);
        blink = 0f;
    }

    private void Listen(Keyboard keys)
    {
        if (listened == keys) return;
        if (listened != null) listened.onTextInput -= Type;
        listened = keys;
        if (keys != null) keys.onTextInput += Type;
    }

    private void Type(char letter)
    {
        if (open && Time.frameCount > openedAt && letter >= ' ') Put(letter.ToString());
    }

    private void Put(string more)
    {
        draft += Clean(more);
        if (draft.Length > Longest) draft = draft.Substring(0, Longest);
        blink = 0f;
    }

    // ---- Showing ----

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), now = Time.unscaledTime;
        canvas.sortingOrder = WinScene.IsOn ? 30 : -5;
        bool covered = PauseMenu.IsPaused || StartMenu.IsOpen;
        all.alpha = Mathf.MoveTowards(all.alpha, covered ? 0f : 1f, dt / 0.15f);

        line.group.alpha = Mathf.MoveTowards(line.group.alpha, open ? 1f : 0f, dt / FadeIn);
        blink += dt;
        if (open)
        {
            line.dot.color = PlayerSettings.Chosen.color;
            string cursor = blink % 1f < 0.55f ? "|" : "";
            line.text.text = draft + cursor;
        }

        // How many fit, from the newest one back.
        int most = open ? ShownOpen : ShownClosed, first = rows.Count;
        float space = Highest - (open ? HeightOf(line) + Between : 0f);
        while (first > 0 && rows.Count - first < most && (space -= HeightOf(rows[first - 1]) + Between) > 0f && (open || now < rows[first - 1].at + Stays + FadeOut)) first--;

        float down = 0f;
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            float aim = i < first ? 0f : open ? 1f : Mathf.Clamp01((row.at + Stays + FadeOut - now) / FadeOut);
            row.group.alpha = Mathf.MoveTowards(row.group.alpha, aim, dt / FadeIn);
            if (row.rect.gameObject.activeSelf != row.group.alpha > 0f || aim > 0f) row.rect.gameObject.SetActive(row.group.alpha > 0f || aim > 0f);
            if (i < first) { row.group.alpha = 0f; row.place = float.NaN; continue; }
            Put(row, down, dt);
            down += HeightOf(row) + Between;
        }
        line.place = float.NaN;
        Put(line, down, dt);

        if (hintLeft > 0f && !covered && CanWrite())
        {
            hinted = true;
            hintLeft -= dt;
        }
        hint.group.alpha = Mathf.MoveTowards(hint.group.alpha, hintLeft > FadeOut && !open && CanWrite() && rows.Count == 0 ? 0.75f : 0f, dt / 0.5f);
        Put(hint, 0f, dt);
    }

    private static float HeightOf(Row row) => Mathf.Max(row.text.preferredHeight, Size * 1.2f);

    // The others move up softly when the oldest one is gone.
    private static void Put(Row row, float down, float dt)
    {
        row.place = float.IsNaN(row.place) ? down : Mathf.Lerp(row.place, down, 1f - Mathf.Exp(-14f * dt));
        row.rect.anchoredPosition = new Vector2(Left, -Top - row.place);
    }
}
