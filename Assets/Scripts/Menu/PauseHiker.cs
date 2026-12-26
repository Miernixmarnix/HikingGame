using UnityEngine;
using UnityEngine.UI;

// The small HIXZ hiker in the Escape menu. He hops up from the bottom of the screen at the right side, points
// at the cursor (see MenuHiker), and drops away when the game goes on. He is drawn on the screen and not in the
// world, so no fog, rain or tree gets in front of him. Lives inside the menu, so he is only there while it is.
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

    private const float Reach = 0.44f, Behind = 0.27f, Gap = 40f; // of his size: his arm to one side, the rest of him to the other
    private const float Hidden = -1.15f, DropSpeed = 34f, Step = 0.004f;

    private RectTransform rect, screen;
    private float place, rising; // 0 = standing, Hidden = below the screen

    private void Awake()
    {
        rect = (RectTransform)transform;
        screen = (RectTransform)rect.parent;
    }

    private void OnEnable()
    {
        place = Hidden;
        rising = 0f;
        Paint();
        PlayerSettings.ColorChanged += Paint;
        hiker.Begin(null);
        hiker.Pointing = true;
        Show();
    }

    private void OnDisable() => PlayerSettings.ColorChanged -= Paint;

    // The same color as the player.
    private void Paint()
    {
        foreach (Image part in parts) part.color = PlayerSettings.Chosen.color;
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
    }

    private void Show()
    {
        float right = Mathf.Max(Behind * size, Mathf.Min(fromRight, screen.rect.width - textEdge - Gap - Reach * size));
        Vector2 at = new Vector2(-right, fromBottom + place * (size + fromBottom));
        if (rect.anchoredPosition != at) rect.anchoredPosition = at;
        Vector3 scale = Vector3.one * (size / hiker.height);
        if (rect.localScale != scale) rect.localScale = scale;
    }
}
