using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The building blocks of everything on screen, in the HIXZ style: Archivo Black for titles, Inter for the
// rest, near-black cards with a thin faint border, and pill-shaped green buttons with a soft glow.
// The colors are in HixzStyle. All setup tools use this, so a change here reaches every menu once the
// tools have run again.
internal static class UIBuilder
{
    private const string FontFolder = "Assets/Fonts";
    private const float BorderWidth = 1.6f, GlowSize = 26f;

    private static Font LoadFont(string name) => AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{name}.ttf");

    // ---- Text ----

    // Bold is a font of its own, so Unity doesn't have to thicken the normal one.
    internal static Text MakeText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor alignment)
    {
        Text text = MakeRect(name, parent).gameObject.AddComponent<Text>();
        SetBodyFont(text, style == FontStyle.Bold);
        text.fontSize = size;
        text.alignment = alignment;
        text.color = HixzStyle.White;
        text.text = content;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    internal static void SetBodyFont(Text text, bool bold)
    {
        text.font = LoadFont(bold ? "Inter-Bold" : "Inter-Regular");
        text.fontStyle = FontStyle.Normal;
    }

    // In capitals with a lot of space between them.
    internal static Text MakeTitle(string name, Transform parent, string content, int size)
    {
        Text text = MakeText(name, parent, content.ToUpperInvariant(), size, FontStyle.Normal, TextAnchor.MiddleCenter);
        text.font = LoadFont("ArchivoBlack-Regular");
        text.gameObject.AddComponent<LetterSpacing>().spacing = size * 0.26f;
        return text;
    }

    internal static void AddShadow(Graphic graphic, float alpha, float distance)
    {
        Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = new Vector2(distance, -distance);
    }

    // ---- Shapes ----

    internal static Image MakeRounded(string name, Transform parent, Color color, int radius)
    {
        Image image = MakeImage(name, parent, color);
        image.sprite = Rounded(radius);
        image.type = Image.Type.Sliced;
        return image;
    }

    // Lies exactly on the edge of 'on'.
    internal static Image AddBorder(Image on, Color color, int radius)
    {
        Image border = MakeImage("Border", on.transform, color);
        border.sprite = Outline(radius);
        border.type = Image.Type.Sliced;
        Stretch(border.rectTransform);
        return border;
    }

    internal static Image MakeCard(string name, Transform parent, float alpha, int radius)
    {
        Image card = MakeRounded(name, parent, HixzStyle.Fade(HixzStyle.Panel, alpha), radius);
        AddBorder(card, HixzStyle.Border, radius);
        return card;
    }

    // Fills 'around' and sticks out on all sides.
    internal static Image AddGlow(RectTransform around, float alpha, int radius)
    {
        Image glow = MakeImage("Glow", around, HixzStyle.Fade(HixzStyle.TrailGreen, alpha));
        glow.sprite = Glow(radius);
        glow.type = Image.Type.Sliced;
        Stretch(glow.rectTransform);
        glow.rectTransform.offsetMin = Vector2.one * -GlowSize;
        glow.rectTransform.offsetMax = Vector2.one * GlowSize;
        return glow;
    }

    // A key of the keyboard: a small green pill.
    internal static RectTransform MakeKey(string name, Transform parent, string label, float width, int height, int size)
    {
        Image key = MakeRounded(name, parent, HixzStyle.TrailGreen, height / 2);
        key.rectTransform.sizeDelta = new Vector2(width, height);
        Text text = MakeText("Label", key.transform, label, size, FontStyle.Bold, TextAnchor.MiddleCenter);
        text.color = HixzStyle.Panel;
        Stretch(text.rectTransform);
        return key.rectTransform;
    }

    // ---- Controls ----

    // 'primary' is the one the player most likely wants; it is filled with trail green.
    internal static Button MakeButton(string name, Transform parent, string label, bool primary, float width, int height, int size)
    {
        RectTransform root = MakeRect(name, parent);
        root.sizeDelta = new Vector2(width, height);
        int radius = height / 2;
        Image glow = AddGlow(root, 0f, radius);
        Image fill = MakeRounded("Fill", root, Color.white, radius);
        fill.raycastTarget = true;
        Stretch(fill.rectTransform);
        AddBorder(fill, primary ? HixzStyle.Border : HixzStyle.Fade(HixzStyle.TrailGreen, 0.55f), radius);

        Text text = MakeText("Label", root, label, size, FontStyle.Bold, TextAnchor.MiddleCenter);
        text.color = primary ? HixzStyle.Panel : HixzStyle.White;
        Stretch(text.rectTransform);

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        SetColors(button, primary ? HixzStyle.TrailGreen : HixzStyle.DeepGreen, primary ? HixzStyle.LightGreen : HixzStyle.HoverGreen, primary ? HixzStyle.HoverGreen : HixzStyle.PressedGreen);
        AddHoverGlow(button, glow, primary ? 0.16f : 0f, primary ? 0.5f : 0.4f);
        return button;
    }

    // Everything in the strip can be clicked, not only the thin track.
    internal static Slider MakeSlider(string name, Transform parent, float width, float height)
    {
        const int trackHeight = 10, knob = 28;
        Image hitArea = MakeImage(name, parent, Color.clear);
        hitArea.raycastTarget = true;
        hitArea.rectTransform.sizeDelta = new Vector2(width, height);

        Image track = MakeRounded("Track", hitArea.transform, HixzStyle.DeepGreen, trackHeight / 2);
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, trackHeight);
        AddBorder(track, HixzStyle.Border, trackHeight / 2);

        // Both are inset by half the knob, so the knob stays on the track at both ends and the green
        // always reaches it.
        RectTransform fillArea = MakeRect("FillArea", track.transform);
        Stretch(fillArea);
        fillArea.offsetMax = new Vector2(-knob * 0.5f, 0f);
        Image fill = MakeRounded("Fill", fillArea, HixzStyle.TrailGreen, trackHeight / 2);
        Stretch(fill.rectTransform);
        fill.rectTransform.offsetMax = new Vector2(knob * 0.5f, 0f);

        RectTransform handleArea = MakeRect("HandleArea", hitArea.transform);
        handleArea.anchorMin = new Vector2(0f, 0.5f);
        handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.sizeDelta = new Vector2(-knob, knob);
        RectTransform handle = MakeRect("Handle", handleArea);
        handle.sizeDelta = new Vector2(knob, 0f);
        Image glow = AddGlow(handle, 0f, knob / 2);
        Image circle = MakeRounded("Circle", handle, Color.white, knob / 2);
        Stretch(circle.rectTransform);

        Slider slider = hitArea.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle;
        slider.targetGraphic = circle;
        SetColors(slider, HixzStyle.White, HixzStyle.White, HixzStyle.LightGreen);
        AddHoverGlow(slider, glow, 0f, 0.6f);
        return slider;
    }

    // Goes on a row that is already there, so the text in it can be clicked too.
    internal static Toggle MakeSwitch(RectTransform row)
    {
        const int width = 76, height = 40, gap = 5;
        Image hitArea = row.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;

        RectTransform box = MakeRect("Switch", row);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0.5f);
        box.sizeDelta = new Vector2(width, height);
        Image glow = AddGlow(box, 0f, height / 2);
        Image track = MakeRounded("Track", box, HixzStyle.DeepGreen, height / 2);
        Stretch(track.rectTransform);
        AddBorder(track, HixzStyle.Border, height / 2);
        Image knob = MakeRounded("Knob", track.transform, HixzStyle.White, height / 2 - gap);
        knob.rectTransform.sizeDelta = Vector2.one * (height - gap * 2);

        Toggle toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = knob;
        SetColors(toggle, HixzStyle.White, HixzStyle.White, HixzStyle.LightGreen);
        ToggleSwitch look = row.gameObject.AddComponent<ToggleSwitch>();
        look.track = track;
        look.knob = knob.rectTransform;
        AddHoverGlow(toggle, glow, 0f, 0.45f);
        return toggle;
    }

    // Navigation is off because a selected button would stay lit after the mouse leaves it.
    private static void SetColors(Selectable control, Color normal, Color hover, Color pressed)
    {
        ColorBlock colors = control.colors;
        colors.normalColor = colors.selectedColor = normal;
        colors.highlightedColor = hover;
        colors.pressedColor = pressed;
        colors.disabledColor = HixzStyle.Disabled;
        colors.fadeDuration = 0.12f;
        control.colors = colors;
        control.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private static void AddHoverGlow(Selectable control, Graphic glow, float rest, float hover)
    {
        HoverGlow effect = control.gameObject.AddComponent<HoverGlow>();
        effect.glow = glow;
        effect.rest = rest;
        effect.hover = hover;
        glow.color = HixzStyle.Fade(glow.color, rest);
    }

    // ---- Sprites, drawn once and then kept as pictures ----

    private static float Inside(Vector2 p, float half, float radius)
    {
        Vector2 corner = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - Vector2.one * (half - radius);
        return radius - Vector2.Max(corner, Vector2.zero).magnitude - Mathf.Min(Mathf.Max(corner.x, corner.y), 0f);
    }

    private static Sprite Rounded(int radius) => HudSetup.DrawSprite($"HixzRounded{radius}", radius * 2 + 2, radius, p => new Vector2(1f, Inside(p, radius + 1f, radius)), radius);

    private static Sprite Outline(int radius) => HudSetup.DrawSprite($"HixzBorder{radius}", radius * 2 + 2, radius, p =>
    {
        float inside = Inside(p, radius + 1f, radius);
        return new Vector2(1f, Mathf.Min(inside, BorderWidth - inside));
    }, radius);

    private static Sprite Glow(int radius) => HudSetup.DrawSprite($"HixzGlow{radius}", Mathf.RoundToInt((radius + 1 + GlowSize) * 2f), radius, p =>
    {
        float alpha = Mathf.Clamp01(1f + Mathf.Min(Inside(p, radius + 1f, radius), 0f) / GlowSize);
        return new Vector2(1f, (alpha * alpha * alpha - 0.5f) / HudSetup.Sharpness);
    }, radius + GlowSize);

    // ---- Basics ----

    internal static Image MakeImage(string name, Transform parent, Color color)
    {
        Image image = MakeRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static void PlaceFromTop(RectTransform rect, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(width, height);
    }

    internal static void PlaceFromLeft(RectTransform rect, float left, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(left, 0f);
        rect.sizeDelta = new Vector2(width, height);
    }
}
