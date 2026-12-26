using UnityEngine;
using UnityEngine.Rendering.Universal;

// The place that the start menu films: the hiker from the HIXZ logo on a hilltop, with the sun behind him.
// When a page opens, the camera comes closer to the horizon and the hiker points at the cursor.
// It floats high above the map and is switched off as soon as the hike starts.
// Everything below this object is made by Trailhead > Setup Start Menu; the settings here are kept.
[DefaultExecutionOrder(100)] // after DayNightCycle, which sets the fog every frame
public class MenuStage : MonoBehaviour
{
    [Header("Time and air")]
    [Tooltip("The hour that the menu shows. The hill is turned to the sun, so run Trailhead > Setup Start Menu after a change.")]
    [Range(0f, 24f)] public float hour = 6.54f;
    [Tooltip("How fast the mountains disappear in the haze.")]
    [Range(0f, 0.02f)] public float haze = 0.0042f;

    [Header("Camera")]
    [Range(15f, 60f)] public float fieldOfView = 30f;
    [Tooltip("Meters from the hiker, and meters above his feet.")]
    public float distance = 12.5f, height = 0.12f;
    [Tooltip("Degrees that the camera looks up.")]
    public float lookUp = 5f;
    [Tooltip("Seconds for one slow pan from left to right. It goes back just as slowly.")]
    [Range(10f, 120f)] public float panSeconds = 34f;
    [Tooltip("Meters that the camera also moves sideways, so near and far shift past each other.")]
    [Range(0f, 4f)] public float slide = 1.3f;
    [Tooltip("Where the hiker is on the screen when the pan begins and ends. 0 = left edge, 1 = right edge. He always stays clear of the menu text, also on a narrow screen.")]
    public Vector2 hikerOnScreen = new Vector2(0.7f, 0.56f);

    [Header("While a page is open")]
    [Tooltip("Smaller = zoomed in more.")]
    [Range(10f, 60f)] public float pageFieldOfView = 24.5f;
    [Tooltip("The same as above, but for the pages.")]
    public float pageDistance = 11.5f, pageHeight = 0.12f, pageLookUp = 5.7f;
    [Tooltip("Where the hiker is on the screen. Further to the right if the text needs the room.")]
    [Range(0.4f, 0.9f)] public float pageHikerOnScreen = 0.7f;
    [Tooltip("Between his finger and the text, in units of the canvas (which is 1080 high).")]
    public float gapToText = 80f;

    [Header("Hiker")]
    [Tooltip("The sun is behind him; this light comes from where we stand, so his color can be seen. His color is chosen in the menu.")]
    public Color hikerLight = new Color(1f, 0.9f, 0.84f);
    public MenuHiker hiker;

    // The right side of the menu text, from 0 to 1. StartMenu sets it.
    public float TextEdge { get; set; }
    // How wide the text of a page is, in units of the canvas.
    public float PageWidth { get; set; }
    // 0 = the menu, 1 = zoomed in for a page. StartMenu moves it.
    public float Zoom { get; set; }

    private const float PagePan = 0.75f; // how far along the pan a page is seen from: with the sun beside him, away from the text
    private const float HikerHalfWidth = 0.55f; // meters, and a bit of air
    private const float Reach = 0.78f, Behind = 0.45f; // meters from his middle to his pointing finger, and to the other side
    private const float ScreenHeight = 1080f, Margin = 90f; // of the canvas

    private Camera cam;
    private HixzFigure figure;
    private float time;
    private AntialiasingMode oldSmoothing;

    public void Begin(Camera view)
    {
        cam = view;
        time = 0f;
        gameObject.SetActive(true);
        // Smooth edges around the dark figure. Only here: the game keeps its own setting.
        UniversalAdditionalCameraData look = cam.GetUniversalAdditionalCameraData();
        oldSmoothing = look.antialiasing;
        look.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        Zoom = 0f;
        hiker.Begin(cam);
        Dress();
        Film();
    }

    // The flat figure of the setup tool makes room for the real one.
    private void Dress()
    {
        if (figure == null)
        {
            foreach (Renderer part in hiker.GetComponentsInChildren<Renderer>()) part.enabled = false;
            float size = hiker.height / 1.7f;
            figure = (HixzFigure)Instantiate(PlayerSettings.Current.hixzFigure, hiker.transform);
            figure.transform.SetLocalPositionAndRotation(Vector3.right * (MenuHiker.Beside * hiker.height), Quaternion.Euler(0f, 180f, 0f));
            figure.transform.localScale = Vector3.one * size;
            figure.SeenFrom(false);
        }
        figure.LightUp(hikerLight, transform.TransformDirection(new Vector3(-0.5f, 0.55f, -0.7f)));
        hiker.Become(figure);
    }

    public void End()
    {
        if (cam != null) cam.GetUniversalAdditionalCameraData().antialiasing = oldSmoothing;
        cam = null;
        gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (cam == null) return;
        time += Time.deltaTime * (1f - Zoom); // the pan waits while a page is open
        Film();
        RenderSettings.fogDensity = haze;
    }

    // From 0 to 1 and back, slowing down at both ends.
    private float Pan => 0.5f - 0.5f * Mathf.Cos(time / panSeconds * Mathf.PI);

    // Where the text of a page begins, in units of the canvas from the left: right where he points.
    public float PageLeft(float textWidth, float canvasWidth) => Mathf.Max(PageHiker(textWidth, canvasWidth) - Reach * PageScale - gapToText - textWidth, Margin);

    private float PageHiker(float textWidth, float canvasWidth)
    {
        float needed = Margin + textWidth + gapToText + Reach * PageScale;
        return Mathf.Min(Mathf.Max(pageHikerOnScreen * canvasWidth, needed), canvasWidth - Behind * PageScale);
    }

    // Units of the canvas for one meter at the hiker.
    private float PageScale => ScreenHeight / (2f * pageDistance * Mathf.Tan(pageFieldOfView * 0.5f * Mathf.Deg2Rad));

    private void Film()
    {
        float zoom = Mathf.Clamp01(Zoom), pan = Pan;
        float menuSide = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        float clear = TextEdge + HikerHalfWidth / (2f * distance * menuSide);
        float end = Mathf.Min(Mathf.Max(hikerOnScreen.y, clear), 0.85f);
        float begin = Mathf.Clamp(hikerOnScreen.x, end, 0.88f);
        float canvasWidth = ScreenHeight * cam.aspect;
        float onScreen = Mathf.Lerp(Mathf.Lerp(begin, end, pan), PageHiker(PageWidth, canvasWidth) / canvasWidth, zoom);

        // Turned so far that the hiker is exactly where he should be on the screen.
        float view = Mathf.Lerp(fieldOfView, pageFieldOfView, zoom), side = Mathf.Tan(view * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        Vector3 place = new Vector3((Mathf.Lerp(pan, PagePan, zoom) - 0.5f) * slide, Mathf.Lerp(height, pageHeight, zoom), -Mathf.Lerp(distance, pageDistance, zoom));
        float turn = Mathf.Atan2(-place.x, -place.z) - Mathf.Atan((2f * onScreen - 1f) * side);
        cam.transform.SetPositionAndRotation(transform.TransformPoint(place), transform.rotation * Quaternion.Euler(-Mathf.Lerp(lookUp, pageLookUp, zoom), turn * Mathf.Rad2Deg, 0f));
        cam.fieldOfView = view;
    }
}
