using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// "Color" with a row of round dots, near the HIXZ figure in the start menu and the Escape menu. A click gives him that color,
// here and in the game. The dots come from the list in Assets/Resources/Player Body. The menus make it when they open, so it
// isn't in the scenes. With the keyboard: right arrow to come here, left and right to choose, and Enter.
public class ColorRow : MonoBehaviour
{
    private const float Dot = 26f, Step = 50f, Touch = 46f, LabelWide = 190f;
    private const int LabelSize = 26;

    // From the left side of the name to the right side of the last dot.
    public float Width { get; private set; }
    public const float Height = Touch;

    // Off = it can be seen, but the keyboard doesn't come here.
    public bool TakesKeys { get; set; } = true;

    private readonly List<Dots> dots = new List<Dots>();
    private Text label;
    private GameObject before;
    private static Sprite round, ring;

    private class Dots
    {
        public PlayerSettings.FigureColor color;
        public Button button;
        public Image fill, line, around;
        public float big;
    }

    // Its zero is the middle of the row. 'like' is a text of the menu, for the letters.
    public static ColorRow Make(Transform parent, Text like)
    {
        GameObject made = new GameObject("Color", typeof(RectTransform));
        made.transform.SetParent(parent, false);
        ColorRow row = made.AddComponent<ColorRow>();
        row.Build(like);
        return row;
    }

    private void Build(Text like)
    {
        if (round == null) round = Circle(false);
        if (ring == null) ring = Circle(true);
        PlayerSettings.FigureColor[] colors = PlayerSettings.Current.colors;

        label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
        label.font = like.font;
        label.fontSize = LabelSize;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleRight;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        Shadow shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(0.75f, -1.5f);
        label.transform.SetParent(transform, false);

        Width = LabelWide + Step * colors.Length;
        label.rectTransform.sizeDelta = new Vector2(LabelWide - 14f, Height);
        label.rectTransform.anchoredPosition = new Vector2(-Width * 0.5f + (LabelWide - 14f) * 0.5f, 0f);
        for (int i = 0; i < colors.Length; i++)
        {
            Dots dot = new Dots { color = colors[i] };
            Image area = MakeImage(colors[i].name, transform, null, Touch, Color.clear);
            area.raycastTarget = true;
            area.rectTransform.anchoredPosition = new Vector2(-Width * 0.5f + LabelWide + Step * (i + 0.5f), 0f);
            dot.fill = MakeImage("Dot", area.transform, round, Dot, colors[i].color);
            // A hair-thin light line, so dark dots can be seen on a dark screen.
            dot.line = MakeImage("Line", area.transform, ring, Dot + 2f, new Color(1f, 1f, 1f, 0.55f));
            dot.around = MakeImage("Chosen", area.transform, ring, Dot + 14f, Color.white);
            dot.button = area.gameObject.AddComponent<Button>();
            dot.button.transition = Selectable.Transition.None;
            PlayerSettings.FigureColor color = colors[i];
            dot.button.onClick.AddListener(() => { PlayerSettings.Chosen = color; PlayerPrefs.Save(); });
            area.gameObject.AddComponent<Touched>();
            dots.Add(dot);
        }
        for (int i = 0; i < dots.Count; i++)
        {
            dots[i].button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = i > 0 ? dots[i - 1].button : null, selectOnRight = i + 1 < dots.Count ? dots[i + 1].button : null,
            };
        }
        Show(1f);
    }

    // The mouse and the keyboard share one choice, like in the lines of the menu.
    private class Touched : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public void OnPointerEnter(PointerEventData data) => EventSystem.current.SetSelectedGameObject(gameObject);

        public void OnPointerExit(PointerEventData data)
        {
            EventSystem events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == gameObject) events.SetSelectedGameObject(null);
        }
    }

    private void Update()
    {
        Show(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        Keyboard keys = Keyboard.current;
        EventSystem events = EventSystem.current;
        if (keys == null || events == null || !TakesKeys || KeyRow.IsListening) return;
        GameObject now = events.currentSelectedGameObject;
        int here = dots.FindIndex(dot => dot.button.gameObject == now);
        if (here < 0)
        {
            // Lines that don't use the right arrow themselves.
            bool free = now == null || now.GetComponent<Slider>() == null && now.GetComponent<KeyRow>() == null;
            if (!free || !keys.rightArrowKey.wasPressedThisFrame && !keys.dKey.wasPressedThisFrame) return;
            before = now;
            events.SetSelectedGameObject(dots.Find(dot => dot.color == PlayerSettings.Chosen).button.gameObject);
        }
        else if (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame
            || cameFrom == 0 && here == 0 && (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame))
        {
            events.SetSelectedGameObject(before != null && before.activeInHierarchy ? before : null);
        }
        cameFrom = here;
    }

    private int cameFrom = -1;

    private void Show(float seconds)
    {
        GameObject now = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        PlayerSettings.FigureColor chosen = PlayerSettings.Chosen;
        string name = "Color";
        foreach (Dots dot in dots)
        {
            bool on = dot.button.gameObject == now;
            if (on) name = dot.color.name;
            dot.big = Mathf.MoveTowards(dot.big, on ? 1f : 0f, seconds / 0.12f);
            Vector3 scale = Vector3.one * (1f + 0.16f * Mathf.SmoothStep(0f, 1f, dot.big));
            if (dot.fill.rectTransform.localScale != scale) dot.fill.rectTransform.localScale = dot.line.rectTransform.localScale = scale;
            if (dot.around.enabled != (dot.color == chosen)) dot.around.enabled = dot.color == chosen;
        }
        if (label.text != name) label.text = name;
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, float size, Color color)
    {
        Image image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        return image;
    }

    // A filled circle or a thin ring, with a soft edge.
    private static Sprite Circle(bool open)
    {
        const int size = 128;
        const float edge = size * 0.5f - 2f, thick = 6.5f;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = open ? "Ring" : "Dot", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float far = new Vector2(i % size - size * 0.5f + 0.5f, i / size - size * 0.5f + 0.5f).magnitude;
            float inside = Mathf.Clamp01((edge - far) / 2f + 0.5f);
            if (open) inside *= Mathf.Clamp01((far - edge + thick) / 2f + 0.5f);
            pixels[i] = new Color32(255, 255, 255, (byte)(inside * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, size, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
