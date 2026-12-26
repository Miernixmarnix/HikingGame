using UnityEngine;
using UnityEngine.UI;

// The small HIXZ hiker in the Escape menu. He hops up from the bottom of the screen at the right side, points
// at the cursor (see MenuHiker), and drops away when the game goes on. He is drawn on the screen and not in the
// world, so no fog, rain or tree gets in front of him. Lives inside the menu, so he is only there while it is.
// He is the 3D figure in the color that the player chose; the dots to choose it are under his feet (see ColorRow).
public class PauseHiker : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("How high he is. The screen is 1080 high.")]
    [Range(150f, 800f)] public float size = 440f;
    [Tooltip("From his middle to the right side of the screen. On a narrow screen he moves over, away from the text.")]
    public float fromRight = 330f;
    [Tooltip("From his feet to the bottom of the screen.")]
    public float fromBottom = 0f;

    [Header("Popping up")]
    [Range(5f, 30f)] public float speed = 15f;
    [Tooltip("0 = he just stops, higher = he hops up and lands.")]
    [Range(0f, 0.8f)] public float bounce = 0.42f;

    [Header("Parts")]
    public MenuHiker hiker;
    public Image[] parts;
    [Tooltip("The right side of the widest text.")]
    public float textEdge = 756f;

    private const float RowMiddle = 58f, RowRoom = 104f; // for the dots under his feet
    private const float Reach = 0.52f, Behind = 0.27f, Gap = 40f; // of his size: his arm to one side, the rest of him to the other
    private const float Hidden = -1.15f, DropSpeed = 34f, Step = 0.004f;

    private RectTransform rect, screen;
    private FigurePicture picture;
    private ColorRow row;
    private float place, rising; // 0 = standing, Hidden = below the screen

    private void Awake()
    {
        rect = (RectTransform)transform;
        screen = (RectTransform)rect.parent;

        // The real figure takes the place of the flat parts.
        foreach (Image part in parts) part.enabled = false;
        picture = FigurePicture.Make((RectTransform)hiker.transform, hiker.height);
        row = ColorRow.Make(screen, screen.GetComponentInChildren<Text>(true));
        RectTransform place = (RectTransform)row.transform;
        place.anchorMin = place.anchorMax = new Vector2(1f, 0f);
    }

    private void OnEnable()
    {
        place = Hidden;
        rising = 0f;
        hiker.Begin(null);
        hiker.Become(picture.Figure);
        hiker.Pointing = true;
        Show();
    }

    private void LateUpdate()
    {
        bool stay = PauseMenu.IsPaused;
        hiker.Following = stay;
        for (float rest = Mathf.Min(Time.unscaledDeltaTime, 0.1f); rest > 0f; rest -= Step)
        {
            float quick = stay ? speed : DropSpeed, damping = stay ? 1f - bounce : 1f, step = Mathf.Min(rest, Step);
            rising += (((stay ? 0f : Hidden) - place) * quick - 2f * damping * rising) * quick * step;
            place += rising * step;
        }
        if (stay && Mathf.Abs(place) < 0.0005f && Mathf.Abs(rising) < 0.005f) place = rising = 0f;
        Show();
        picture.Draw();
    }

    private void Show()
    {
        float half = row.Width * 0.5f;
        float right = Mathf.Max(Behind * size, Mathf.Min(fromRight, screen.rect.width - textEdge - Gap - Mathf.Max(Reach * size, half)));
        float bottom = fromBottom + RowRoom;
        Vector2 dots = new Vector2(-Mathf.Max(right, half + 24f), fromBottom + RowMiddle);
        RectTransform line = (RectTransform)row.transform;
        if (line.anchoredPosition != dots) line.anchoredPosition = dots;
        Vector2 at = new Vector2(-right, bottom + place * (size + bottom));
        if (rect.anchoredPosition != at) rect.anchoredPosition = at;
        Vector3 scale = Vector3.one * (size / hiker.height);
        if (rect.localScale != scale) rect.localScale = scale;
    }
}
