using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The building blocks of what is on screen: plain texts, pictures and canvases. Archivo Black for the title of the
// start menu, Inter for the rest. The start menu and the Escape menu are in TextMenu, and the colors in HixzStyle.
// All setup tools use this, so a change here reaches everything once the tools have run again.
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

    // What is on screen while playing: plain and white, with a thin dark edge so it can be read on snow too.
    internal static Text MakePlainText(string name, Transform parent, string content, int size, bool bold, TextAnchor alignment)
    {
        Text text = MakeText(name, parent, content, size, bold ? FontStyle.Bold : FontStyle.Normal, alignment);
        MakePlain(text);
        return text;
    }

    internal static void MakePlain(Text text)
    {
        text.color = Color.white;
        foreach (Shadow old in text.GetComponents<Shadow>()) Undo.DestroyObjectImmediate(old);
        Outline edge = text.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0f, 0f, 0f, 0.5f);
        edge.effectDistance = Vector2.one;
    }

    internal static void SetBodyFont(Text text, bool bold)
    {
        text.font = LoadFont(bold ? "Inter-Bold" : "Inter-Regular");
        text.fontStyle = FontStyle.Normal;
    }

    internal static void AddShadow(Graphic graphic, float alpha, float distance)
    {
        Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = new Vector2(distance * 0.5f, -distance);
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

    internal static void PlaceFromLeft(RectTransform rect, float left, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(left, 0f);
        rect.sizeDelta = new Vector2(width, height);
    }
}
