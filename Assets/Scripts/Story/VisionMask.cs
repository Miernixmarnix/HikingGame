using UnityEngine;
using UnityEngine.UI;

// Draws darkness around what the player sees: tunnel vision, blinking eyelids or complete black.
// The clear part is an oval in the middle of the screen. Lives on a full-screen Canvas object.
[RequireComponent(typeof(CanvasRenderer))]
public class VisionMask : MaskableGraphic
{
    private const int Corners = 64;
    private const float Softness = 0.45f; // how gradually the edge gets dark
    private const float FarOutside = 40f;

    // Size of the clear oval. 1 reaches the edge of the screen, 0 is closed.
    private Vector2 opening = new Vector2(3f, 3f);

    // Not even the corners are dark at this size.
    public static readonly Vector2 FullyOpen = new Vector2(3f, 3f);

    public void SetOpening(Vector2 size)
    {
        size = Vector2.Max(size, Vector2.zero);
        if (size == opening) return;
        opening = size;
        SetVerticesDirty();
    }

    public void SetBlack() => SetOpening(Vector2.zero);

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (opening.x >= FullyOpen.x && opening.y >= FullyOpen.y) return;

        Rect rect = GetPixelAdjustedRect();
        Vector2 half = rect.size * 0.5f;
        Color clear = color;
        clear.a = 0f;

        for (int i = 0; i <= Corners; i++)
        {
            float angle = i * Mathf.PI * 2f / Corners;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 edge = Vector2.Scale(direction, opening);
            mesh.AddVert(rect.center + Vector2.Scale(edge, half), clear, Vector2.zero);
            mesh.AddVert(rect.center + Vector2.Scale(edge * (1f + Softness), half), color, Vector2.zero);
            mesh.AddVert(rect.center + Vector2.Scale(direction * FarOutside, half), color, Vector2.zero);
            if (i == 0) continue;

            int b = i * 3, a = b - 3;
            for (int ring = 0; ring < 2; ring++)
            {
                mesh.AddTriangle(a + ring, a + ring + 1, b + ring + 1);
                mesh.AddTriangle(a + ring, b + ring + 1, b + ring);
            }
        }
    }
}
