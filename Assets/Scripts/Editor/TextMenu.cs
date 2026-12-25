using UnityEngine;
using UnityEngine.UI;

// Menus of plain letters on the screen, without boards: the lines and pages that the start menu and the
// Escape menu share. A change here reaches both once Setup Start Menu and Setup Pause Menu have run again.
internal static class TextMenu
{
    internal const float Left = 96f, FirstLine = 352f, SmallStep = 66f;
    internal const int LineSize = 72, SmallSize = 42;

    // Dark on the left, where the text is, and nothing on the right. Give it a width.
    internal static Image MakeShade(Transform root)
    {
        System.Random random = new System.Random(1);
        // The left side is darker.
        Image shade = UIBuilder.MakeImage("Shade", root, new Color(0.02f, 0.035f, 0.03f, 0.9f));
        shade.sprite = HudSetup.DrawSprite("SideShade", 128, 0f, p =>
        {
            float across = Mathf.Clamp01(p.x / 126f + 0.5f), left = 1f - across * across * (3f - 2f * across);
            // A little noise, or the dark would show stripes in the evening sky.
            return new Vector2(1f, (left - 0.5f + (float)(random.NextDouble() - 0.5) / 128f * left) / HudSetup.Sharpness);
        }, 0f);
        return shade;
    }

    // ---- Pages: a heading, what is on it, and usually BACK ----

    internal const float PageTop = 118f, PageWidth = 660f, PageHeight = 640f, FirstRow = 122f, BackTop = 556f;
    private const float RowStep = 82f;

    internal static RectTransform MakePage(string name, Transform root, string title, out Button back)
    {
        RectTransform page = MakePage(name, root, title);
        back = MakePageLine("BackButton", page, "BACK", BackTop, 36);
        return page;
    }

    internal static RectTransform MakePage(string name, Transform root, string title)
    {
        RectTransform page = UIBuilder.MakeRect(name, root);
        Place(page, Left, PageTop, PageWidth, PageHeight);
        page.gameObject.AddComponent<CanvasGroup>();

        System.Random random = new System.Random(2);
        // The view is a little darker behind the text, without an edge that can be seen.
        Image dusk = UIBuilder.MakeImage("Dusk", page, new Color(0.13f, 0.05f, 0.09f, 0.42f));
        dusk.sprite = HudSetup.DrawSprite("SoftShade", 128, 0f, p =>
        {
            float inside = Mathf.Clamp01(1f - p.magnitude / 62f);
            return new Vector2(1f, (inside * inside * (3f - 2f * inside) - 0.5f + (float)(random.NextDouble() - 0.5) / 128f * inside) / HudSetup.Sharpness);
        }, 0f);
        UIBuilder.Stretch(dusk.rectTransform);
        dusk.rectTransform.offsetMin = new Vector2(-480f, -330f);
        dusk.rectTransform.offsetMax = new Vector2(480f, 330f);

        Text heading = MakeText("Title", page, title, 66, Color.white, 0f);
        UIBuilder.AddShadow(heading, 0.3f, 2f);
        Place(heading.rectTransform, 0f, 0f, PageWidth, 80f);

        page.gameObject.SetActive(false);
        return page;
    }

    // As far to the left as the rest of the page.
    internal static Button MakePageLine(string name, Transform page, string content, float top, int size)
    {
        Button line = MakeLine(name, page, content, top, size, 0f);
        ((RectTransform)line.transform).anchoredPosition = new Vector2(-Pad, -top);
        return line;
    }

    internal static RectTransform MakeSettings(Transform root, out Button back, out Selectable first)
    {
        RectTransform page = MakePage("SettingsPage", root, "SETTINGS", out back);
        SettingsPanel settings = page.gameObject.AddComponent<SettingsPanel>();
        settings.volumeSlider = MakeSlider(page, "Volume", 0, out settings.volumeValue);
        settings.sensitivitySlider = MakeSlider(page, "Mouse sensitivity", 1, out settings.sensitivityValue);
        settings.fieldOfViewSlider = MakeSlider(page, "Field of view", 2, out settings.fieldOfViewValue);

        RectTransform row = MakeRow(page, "Zoom (hold)", 3, out _);
        KeyRow keys = row.gameObject.AddComponent<KeyRow>();
        keys.action = GameKeys.Action.Zoom;
        keys.button = MakeSkyButton("Key", row, "", 28, true, TextAnchor.MiddleRight);
        keys.resetButton = MakeSkyButton("Reset", row, "Reset", 22, false, TextAnchor.MiddleRight);
        keys.label = keys.button.GetComponentInChildren<Text>();
        keys.note = MakeSkyText("Note", row, "", 20, false, TextAnchor.MiddleLeft);
        Place(keys.note.rectTransform, 0f, 44f, PageWidth, 28f);

        row = MakeRow(page, "Fullscreen", 4, out Text label);
        Toggle toggle = settings.fullscreenToggle = row.gameObject.AddComponent<Toggle>();
        MakeTouchable(row.gameObject);
        toggle.transition = Selectable.Transition.None;
        ToggleSwitch look = row.gameObject.AddComponent<ToggleSwitch>();
        look.track = UIBuilder.MakeImage("Line", row, Color.white);
        look.track.rectTransform.anchorMin = look.track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        look.track.rectTransform.anchoredPosition = new Vector2(-37f, 0f);
        look.track.rectTransform.sizeDelta = new Vector2(54f, LineHeight);
        look.offColor = LineColor;
        look.onColor = HixzStyle.TrailGreen;
        look.knob = MakeDot(look.track.transform);
        AddChoice(row.gameObject, label);

        // From top to bottom with the arrow keys; left and right change a slider.
        Selectable[] order = { settings.volumeSlider, settings.sensitivitySlider, settings.fieldOfViewSlider, keys.button, toggle, back };
        for (int i = 0; i < order.Length; i++)
        {
            order[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = i > 0 ? order[i - 1] : null, selectOnDown = i + 1 < order.Length ? order[i + 1] : null,
                selectOnLeft = order[i] == keys.button ? keys.resetButton : null,
            };
        }
        keys.resetButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = order[2], selectOnDown = toggle, selectOnRight = keys.button };
        first = settings.volumeSlider;
        return page;
    }

    private const float LineHeight = 3f, DotSize = 22f;
    private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.6f);

    private static RectTransform MakeRow(Transform page, string content, int number, out Text label)
    {
        RectTransform row = UIBuilder.MakeRect(content, page);
        Place(row, 0f, FirstRow + number * RowStep, PageWidth, 44f);
        label = MakeSkyText("Label", row, content, 28, true, TextAnchor.MiddleLeft);
        UIBuilder.Stretch(label.rectTransform);
        return row;
    }

    // The name and the value, and under them a thin line that is green up to a round handle.
    private static Slider MakeSlider(Transform page, string content, int number, out Text value)
    {
        RectTransform row = MakeRow(page, content, number, out Text label);
        value = MakeSkyText("Value", row, "", 28, false, TextAnchor.MiddleRight);
        UIBuilder.Stretch(value.rectTransform);

        RectTransform area = UIBuilder.MakeRect("Slider", row);
        Place(area, 0f, 38f, PageWidth, 34f);
        MakeTouchable(area.gameObject);
        Slider slider = area.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;

        MakeStrip("Line", area, 0f, LineHeight).gameObject.AddComponent<Image>().color = LineColor;
        Image fill = UIBuilder.MakeImage("Fill", MakeStrip("FillArea", area, DotSize * 0.5f, LineHeight + 2f), HixzStyle.TrailGreen);
        UIBuilder.Stretch(fill.rectTransform);
        fill.rectTransform.offsetMin = new Vector2(-DotSize * 0.5f, 0f);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = MakeDot(MakeStrip("HandleArea", area, DotSize * 0.5f, DotSize)); // so it stays within the line
        slider.handleRect.sizeDelta = new Vector2(DotSize, 0f);
        AddChoice(area.gameObject, label);
        return slider;
    }

    // As wide as its parent, except for 'inset' on both sides, and in the middle of its height.
    private static RectTransform MakeStrip(string name, Transform parent, float inset, float height)
    {
        RectTransform strip = UIBuilder.MakeRect(name, parent);
        strip.anchorMin = new Vector2(0f, 0.5f);
        strip.anchorMax = new Vector2(1f, 0.5f);
        strip.sizeDelta = new Vector2(-inset * 2f, height);
        return strip;
    }

    private static RectTransform MakeDot(Transform parent)
    {
        Image dot = UIBuilder.MakeImage("Handle", parent, Color.white);
        dot.sprite = HudSetup.DrawSprite("SkyDot", (int)DotSize + 2, 0f, p => new Vector2(1f, DotSize * 0.5f - p.magnitude), 0f);
        dot.rectTransform.sizeDelta = new Vector2(DotSize, DotSize);
        return dot.rectTransform;
    }

    // Text that is a button. KeyRow sets how wide it is.
    internal static Button MakeSkyButton(string name, Transform row, string content, int size, bool bold, TextAnchor side)
    {
        Image area = UIBuilder.MakeImage(name, row, Color.clear);
        area.raycastTarget = true;
        area.rectTransform.anchorMin = area.rectTransform.anchorMax = area.rectTransform.pivot = new Vector2(1f, 0.5f);
        area.rectTransform.sizeDelta = new Vector2(80f, 44f);
        Text text = MakeSkyText("Label", area.transform, content, size, bold, side);
        UIBuilder.Stretch(text.rectTransform);
        Button button = area.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        AddChoice(area.gameObject, text);
        return button;
    }

    internal static Text MakeSkyText(string name, Transform parent, string content, int size, bool bold, TextAnchor anchor)
    {
        Text text = UIBuilder.MakeText(name, parent, content, size, bold ? FontStyle.Bold : FontStyle.Normal, anchor);
        text.color = Color.white;
        UIBuilder.AddShadow(text, 0.3f, 1.5f);
        return text;
    }

    private static void MakeTouchable(GameObject area)
    {
        Image image = area.AddComponent<Image>();
        image.color = Color.clear;
    }

    private static void AddChoice(GameObject control, Text label)
    {
        MenuLine line = control.AddComponent<MenuLine>();
        line.label = label;
        line.shift = 0f;
    }

    // ---- Text ----

    internal const float Pad = 24f; // around a line, so it's easy to hit

    // Big plain letters, with a thin black line around them if 'line' is more than 0.
    internal static Text MakeText(string name, Transform parent, string content, int size, Color color, float line)
    {
        Text text = UIBuilder.MakeText(name, parent, content, size, FontStyle.Normal, TextAnchor.MiddleLeft);
        text.font = UIBuilder.TitleFont;
        text.color = color;
        if (line <= 0f) return text;
        Outline outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        outline.effectDistance = new Vector2(line, line) * 0.7f;
        outline.useGraphicAlpha = true;
        return text;
    }

    internal static Button MakeLine(string name, Transform parent, string content, float top, int size, float line = -1f)
    {
        Image area = UIBuilder.MakeImage(name, parent, Color.clear);
        area.raycastTarget = true;
        Text label = MakeText("Label", area.transform, content, size, Color.white, line < 0f ? Mathf.Clamp(size * 0.045f, 1.5f, 3.2f) : line);
        Place(area.rectTransform, Left - Pad, top, label.preferredWidth + Pad * 2f, size * 1.36f);
        UIBuilder.Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(Pad, 0f);

        Button button = area.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        area.gameObject.AddComponent<MenuLine>().label = label;
        return button;
    }

    // From the top left corner.
    internal static void Place(RectTransform rect, float left, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(left, -top);
        rect.sizeDelta = new Vector2(width, height);
    }
}
