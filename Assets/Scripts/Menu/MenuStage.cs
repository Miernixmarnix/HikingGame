using UnityEngine;
using UnityEngine.Rendering.Universal;

// The place that the start menu films: the hiker from the HIXZ logo on a hilltop, with the sun behind him.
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

    [Header("Hiker")]
    public Color hikerColor = new Color(0.02f, 0.022f, 0.026f);
    public Renderer hiker;

    // The right side of the menu text, from 0 to 1. StartMenu sets it.
    public float TextEdge { get; set; }

    private const float HikerHalfWidth = 0.55f; // meters, and a bit of air

    private Camera cam;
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
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", hikerColor);
        hiker.SetPropertyBlock(block);
        Film();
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
        time += Time.deltaTime;
        Film();
        RenderSettings.fogDensity = haze;
    }

    // From 0 to 1 and back, slowing down at both ends.
    private float Pan => 0.5f - 0.5f * Mathf.Cos(time / panSeconds * Mathf.PI);

    private void Film()
    {
        float pan = Pan, side = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        float clear = TextEdge + HikerHalfWidth / (2f * distance * side);
        float end = Mathf.Min(Mathf.Max(hikerOnScreen.y, clear), 0.85f);
        float begin = Mathf.Clamp(hikerOnScreen.x, end, 0.88f);

        // Turned so far that the hiker is exactly where he should be on the screen.
        Vector3 place = new Vector3(Mathf.Lerp(-0.5f, 0.5f, pan) * slide, height, -distance);
        float toHiker = Mathf.Atan2(-place.x, distance);
        float turn = toHiker - Mathf.Atan((2f * Mathf.Lerp(begin, end, pan) - 1f) * side);
        cam.transform.SetPositionAndRotation(transform.TransformPoint(place), transform.rotation * Quaternion.Euler(-lookUp, turn * Mathf.Rad2Deg, 0f));
        cam.fieldOfView = fieldOfView;
    }
}
