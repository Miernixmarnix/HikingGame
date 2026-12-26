using UnityEngine;
using UnityEngine.UI;

// A bar with round ends, drawn as a shape instead of a picture, so it is sharp on every screen.
[RequireComponent(typeof(CanvasRenderer))]
public class RoundBar : MaskableGraphic
{
    [Tooltip("How much of it is filled, from the left.")]
    [SerializeField, Range(0f, 1f)] private float amount = 1f;

    [Tooltip("How soft the edge is, in pixels of the screen. 1 = just smooth, more = a soft shadow.")]
    public float softness = 1f;

    private const int EndSteps = 12; // corners in half a circle

    private float drawnScale;        // of the canvas, when the bar was last drawn. 0 = not drawn yet

    public float Amount
    {
        get => amount;
        set
        {
            if (amount == value) return;
            amount = value;
            SetVerticesDirty();
        }
    }

    // The soft edge depends on the scale of the canvas. That changes with the size of the window, and there
    // is no canvas at all while it is switched off, like behind the start menu. Then the bar is drawn as soon
    // as the canvas is back.
    private void LateUpdate()
    {
        if (canvas != null && canvas.scaleFactor != drawnScale) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        drawnScale = canvas != null ? canvas.scaleFactor : 0f;
        if (drawnScale <= 0f) return;

        Rect rect = GetPixelAdjustedRect();
        float radius = rect.height * 0.5f, soft = softness / drawnScale * 0.5f;
        float left = rect.xMin + radius, right = Mathf.Lerp(left, rect.xMax - radius, amount), middle = rect.center.y;
        Color32 full = color, clear = new Color(color.r, color.g, color.b, 0f);

        // A solid shape with a rim around it that fades to nothing.
        mesh.AddVert(new Vector3((left + right) * 0.5f, middle), full, Vector4.zero);
        int count = (EndSteps + 1) * 2;
        for (int i = 0; i < count; i++)
        {
            bool atRight = i <= EndSteps;
            float angle = (atRight ? i : i - 1) * Mathf.PI / EndSteps - Mathf.PI * 0.5f;
            Vector3 way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)), end = new Vector3(atRight ? right : left, middle);
            mesh.AddVert(end + way * Mathf.Max(0f, radius - soft), full, Vector4.zero);
            mesh.AddVert(end + way * (radius + soft), clear, Vector4.zero);
        }
        for (int i = 0; i < count; i++)
        {
            int a = 1 + i * 2, b = 1 + (i + 1) % count * 2;
            mesh.AddTriangle(0, b, a);
            mesh.AddTriangle(a, b, b + 1);
            mesh.AddTriangle(a, b + 1, a + 1);
        }
    }
}
