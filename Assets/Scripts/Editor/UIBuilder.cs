using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The building blocks of everything on screen, in the style of a hand-made trail sign: boards of wooden
// planks, titles carved in a light plank that hangs on ropes, and buttons that are planks too, which get a
// coat of HIXZ green under the mouse. Archivo Black for titles, Inter for the rest.
// The colors are in HixzStyle and the wood is drawn by WoodArt. All setup tools use this, so a change here
// reaches every menu once the tools have run again.
internal static class UIBuilder
{
    private const string FontFolder = "Assets/Fonts";

    internal static Font TitleFont => LoadFont("ArchivoBlack-Regular");
    private static Font LoadFont(string name) => AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{name}.ttf");

    // ---- Text ----

    // Bold is a font of its own, so Unity doesn't have to thicken the normal one.
    internal static Text MakeText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor alignment)
    {
        Text text = MakeRect(name, parent).gameObject.AddComponent<Text>();
        SetBodyFont(text, style == FontStyle.Bold);
        text.fontSize = size;
        text.alignment = alignment;
        text.color = HixzStyle.Cream;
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

    // In capitals, cut into a light plank: the lower edges of the letters catch the light.
    internal static Text MakeTitle(string name, Transform parent, string content, int size)
    {
        Text text = MakeText(name, parent, content.ToUpperInvariant(), size, FontStyle.Normal, TextAnchor.MiddleCenter);
        text.font = LoadFont("ArchivoBlack-Regular");
        text.color = HixzStyle.Carved;
        text.gameObject.AddComponent<LetterSpacing>().spacing = size * 0.09f;
        float depth = Mathf.Max(1.5f, size * 0.035f);
        AddShadow(text, new Color(1f, 0.87f, 0.7f, 0.55f), depth);
        return text;
    }

    internal static void AddShadow(Graphic graphic, float alpha, float distance) => AddShadow(graphic, new Color(0f, 0f, 0f, alpha), distance);

    private static void AddShadow(Graphic graphic, Color color, float distance)
    {
        Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(color.r > 0.5f ? 0f : distance * 0.5f, -distance);
    }

    // ---- Boards ----

    // One plank that keeps its size.
    internal static Image MakePlank(string name, Transform parent, Color color, int width, int height, int number, bool arrow = false)
    {
        Image plank = MakeImage(name, parent, color);
        plank.sprite = WoodArt.Plank(width, height, number, arrow);
        plank.rectTransform.sizeDelta = new Vector2(width, height);
        return plank;
    }

    // One plank that can be made as wide as its text.
    internal static Image MakeWidePlank(string name, Transform parent, Color color, int height)
    {
        Image plank = MakeImage(name, parent, color);
        plank.sprite = WoodArt.WidePlank(height);
        plank.type = Image.Type.Sliced;
        plank.rectTransform.sizeDelta = new Vector2(200f, height);
        return plank;
    }

    // Planks above each other, nailed to two beams at the back.
    internal static RectTransform MakeBoard(string name, Transform parent, int width, int height)
    {
        const int gap = 2, beamWidth = 46, beamOut = 16, inset = 38;
        RectTransform board = MakeRect(name, parent);
        board.sizeDelta = new Vector2(width, height);
        foreach (int side in new[] { -1, 1 })
        {
            // A plank that stands upright.
            Image beam = MakePlank("Beam", board, HixzStyle.DarkWood, height + beamOut * 2, beamWidth, side + 6);
            beam.rectTransform.anchoredPosition = new Vector2(side * (width * 0.5f - inset), 0f);
            beam.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        int count = Mathf.Max(1, Mathf.RoundToInt(height / 104f));
        int plankHeight = Mathf.FloorToInt((height - gap * (count - 1)) / (float)count);
        for (int i = 0; i < count; i++)
        {
            // Three different ones, each a little lighter or darker, and not all put on exactly the same.
            float light = new[] { 1f, 0.93f, 1.04f, 0.96f }[i % 4];
            Color color = HixzStyle.Fade(HixzStyle.BoardWood * light, 1f);
            Image plank = MakePlank("Plank", board, color, width, plankHeight, i % 3);
            float aside = new[] { 0f, 4f, -3f, 2f, -4f }[i % 5];
            PlaceFromTop(plank.rectTransform, i * (plankHeight + gap), width, plankHeight);
            plank.rectTransform.anchoredPosition += Vector2.right * aside;
            if (i % 2 == 1) plank.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            foreach (int side in new[] { -1, 1 }) MakeNail(board, new Vector2(side * (width * 0.5f - inset), height * 0.5f - (i + 0.5f) * (plankHeight + gap)), new Vector2(0f, plankHeight * 0.27f));
        }
        return board;
    }

    // Two nails, on both sides of this place.
    private static void MakeNail(Transform parent, Vector2 place, Vector2 apart)
    {
        foreach (int side in new[] { -1, 1 })
        {
            Image nail = MakeImage("Nail", parent, new Color32(70, 62, 58, 255));
            nail.sprite = WoodArt.Nail();
            nail.rectTransform.sizeDelta = Vector2.one * 12f;
            nail.rectTransform.anchoredPosition = place + apart * side;
        }
    }

    // A light plank with a carved title and a painted leaf at both ends.
    internal static RectTransform MakeSign(string name, Transform parent, string title, int width, int height, int size)
    {
        Image sign = MakePlank(name, parent, HixzStyle.LightWood, width, height, 1);
        AddShadow(sign, 0.3f, 6f);
        Stretch(MakeTitle("Title", sign.transform, title, size).rectTransform);
        foreach (int side in new[] { -1, 1 })
        {
            Image leaf = MakeImage("Leaf", sign.transform, HixzStyle.Paint);
            leaf.sprite = WoodArt.Leaf();
            leaf.rectTransform.sizeDelta = Vector2.one * (height * 0.42f);
            leaf.rectTransform.anchoredPosition = new Vector2(side * (width * 0.5f - height * 0.48f), 0f);
            leaf.rectTransform.localScale = new Vector3(side, 1f, 1f);
        }
        return sign.rectTransform;
    }

    // From 'top' down, measured from the top of the parent. Goes behind what is made after it.
    internal static RectTransform MakeRope(Transform parent, float x, float top, float length)
    {
        Image rope = MakeImage("Rope", parent, new Color32(205, 172, 124, 255));
        rope.sprite = WoodArt.Rope();
        rope.type = Image.Type.Tiled;
        PlaceFromTop(rope.rectTransform, top, 10f, length);
        rope.rectTransform.anchoredPosition += Vector2.right * x;
        return rope.rectTransform;
    }

    // A key of the keyboard: a small light block of wood.
    internal static RectTransform MakeKey(string name, Transform parent, string label, int width, int height, int size)
    {
        Image key = MakePlank(name, parent, HixzStyle.LightWood, width, height, 2);
        Text text = MakeText("Label", key.transform, label, size, FontStyle.Bold, TextAnchor.MiddleCenter);
        text.color = HixzStyle.Forest;
        Stretch(text.rectTransform);
        return key.rectTransform;
    }

    // ---- Controls ----

    // 'fits' is for buttons that change their width while playing.
    internal static Button MakeButton(string name, Transform parent, string label, int width, int height, int size, int number = 0, bool arrow = false, bool fits = false)
    {
        // The button itself stays in its place, so it doesn't move away from under the mouse.
        Image hitArea = MakeImage(name, parent, Color.clear);
        hitArea.raycastTarget = true;
        hitArea.rectTransform.sizeDelta = new Vector2(width, height);
        RectTransform body = MakeRect("Body", hitArea.transform);
        Stretch(body);

        Image plank = fits ? MakeWidePlank("Plank", body, HixzStyle.LightWood, height) : MakePlank("Plank", body, HixzStyle.LightWood, width, height, number, arrow);
        AddShadow(plank, 0.3f, Mathf.Min(5f, height * 0.08f));
        Image paint = MakeImage("Paint", body, HixzStyle.Fade(HixzStyle.Paint, 0f));
        paint.sprite = fits ? WoodArt.WidePaint(height) : WoodArt.PaintFor(width, height, number, arrow);
        if (fits) paint.type = Image.Type.Sliced;
        Text text = MakeText("Label", body, label, size, FontStyle.Bold, TextAnchor.MiddleCenter);
        text.color = HixzStyle.Forest;
        foreach (RectTransform part in new[] { plank.rectTransform, paint.rectTransform, text.rectTransform }) Stretch(part);

        Button button = hitArea.gameObject.AddComponent<Button>();
        button.targetGraphic = plank;
        SetUp(button);
        HoverPaint hover = hitArea.gameObject.AddComponent<HoverPaint>();
        hover.paint = paint;
        hover.label = text;
        hover.body = body;
        if (height < 60) hover.shift = Vector2.zero;
        return button;
    }

    // Everything in the strip can be clicked, not only the thin groove.
    internal static Slider MakeSlider(string name, Transform parent, float width, float height)
    {
        const int trackHeight = 16, knob = 34;
        Image hitArea = MakeImage(name, parent, Color.clear);
        hitArea.raycastTarget = true;
        hitArea.rectTransform.sizeDelta = new Vector2(width, height);

        Image track = MakeGroove("Track", hitArea.transform, HixzStyle.Groove, trackHeight);
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, trackHeight);

        // Both are inset by half the peg, so the peg stays in the groove at both ends and the green
        // always reaches it.
        RectTransform fillArea = MakeRect("FillArea", track.transform);
        Stretch(fillArea);
        fillArea.offsetMax = new Vector2(-knob * 0.5f, 0f);
        Image fill = MakeGroove("Fill", fillArea, HixzStyle.TrailGreen, trackHeight);
        Stretch(fill.rectTransform);
        fill.rectTransform.offsetMax = new Vector2(knob * 0.5f, 0f);

        RectTransform handleArea = MakeRect("HandleArea", hitArea.transform);
        handleArea.anchorMin = new Vector2(0f, 0.5f);
        handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.sizeDelta = new Vector2(-knob, knob);
        Image peg = MakePeg("Handle", handleArea, knob);
        peg.rectTransform.sizeDelta = new Vector2(knob, 0f);

        Slider slider = hitArea.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = peg.rectTransform;
        slider.targetGraphic = peg;
        SetUp(slider);
        return slider;
    }

    // Goes on a row that is already there, so the text in it can be clicked too.
    internal static Toggle MakeSwitch(RectTransform row)
    {
        const int width = 80, height = 40;
        Image hitArea = row.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;

        Image track = MakeGroove("Switch", row, HixzStyle.Groove, height);
        track.rectTransform.anchorMin = track.rectTransform.anchorMax = track.rectTransform.pivot = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(width, height);
        Image peg = MakePeg("Knob", track.transform, 34);

        Toggle toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = peg;
        SetUp(toggle);
        ToggleSwitch look = row.gameObject.AddComponent<ToggleSwitch>();
        look.track = track;
        look.knob = peg.rectTransform;
        return toggle;
    }

    internal static Image MakeGroove(string name, Transform parent, Color color, int height)
    {
        Image groove = MakeImage(name, parent, color);
        groove.sprite = WoodArt.Groove(height);
        groove.type = Image.Type.Sliced;
        return groove;
    }

    private static Image MakePeg(string name, Transform parent, int size)
    {
        Image peg = MakeImage(name, parent, HixzStyle.LightWood);
        peg.sprite = WoodArt.Peg(size);
        peg.rectTransform.sizeDelta = Vector2.one * size;
        AddShadow(peg, 0.35f, 3f);
        return peg;
    }

    // A little darker when pressed; buttons get their paint from HoverPaint. Navigation is off because a
    // selected button would stay painted after the mouse leaves it.
    private static void SetUp(Selectable control)
    {
        ColorBlock colors = control.colors;
        colors.normalColor = colors.selectedColor = colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        colors.fadeDuration = 0.08f;
        control.colors = colors;
        control.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    // ---- Basics ----

    internal static Canvas MakeCanvas(string name, int order)
    {
        GameObject canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create " + name);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        return canvas;
    }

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
