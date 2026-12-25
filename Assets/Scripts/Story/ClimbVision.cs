using UnityEngine;
using UnityEngine.UI;

// What tiredness does to the player's eyes: a soft dark halo around the screen, and small dark dots that
// drift by and dissolve. ClimbEffects decides how strong it is.
[RequireComponent(typeof(CanvasRenderer))]
public class ClimbVision : MaskableGraphic
{
    private const int Corners = 48, Rings = 7, Dots = 40, DotCorners = 10;

    private float halo, dots, time;

    // Both from 0 (nothing) to 1. 'time' moves the dots.
    public void Show(float haloStrength, float dotStrength, float now)
    {
        bool wasVisible = halo > 0f || dots > 0f;
        halo = haloStrength;
        dots = dotStrength;
        time = now;
        if (wasVisible || halo > 0f || dots > 0f) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (halo > 0.001f) DrawHalo(mesh, rect);
        if (dots > 0.001f) DrawDots(mesh, rect);
    }

    private void DrawHalo(VertexHelper mesh, Rect rect)
    {
        Vector2 half = rect.size * 0.5f;
        float inner = Mathf.Lerp(1f, 0.22f, halo); // 1 is the middle of an edge, 1.41 a corner
        float darkest = Mathf.Lerp(0.3f, 1f, halo) * Mathf.Clamp01(halo * 6f);
        for (int ring = 0; ring <= Rings; ring++)
        {
            float t = ring / (float)Rings;
            float size = Mathf.Lerp(inner, 1.42f, t);
            Color32 shade = Shade(darkest * t * t * (3f - 2f * t));
            for (int i = 0; i <= Corners; i++)
            {
                float angle = i * Mathf.PI * 2f / Corners;
                mesh.AddVert(rect.center + Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size, half), shade, Vector2.zero);
                if (ring == 0 || i == 0) continue;
                int b = ring * (Corners + 1) + i, a = b - Corners - 1;
                mesh.AddTriangle(a - 1, b - 1, b);
                mesh.AddTriangle(a - 1, b, a);
            }
        }
    }

    // Every dot has its own rhythm, and comes back somewhere else each time. The middle stays clear.
    private void DrawDots(VertexHelper mesh, Rect rect)
    {
        for (int i = 0; i < Dots; i++)
        {
            float life = Mathf.Lerp(3.5f, 7f, Random01(i, 1));
            float turn = time / life + Random01(i, 2);
            int round = Mathf.FloorToInt(turn);
            float t = turn - round;
            int seed = i + round * Dots;
            if (Random01(seed, 3) > Mathf.Lerp(0.2f, 1f, dots)) continue; // few at first

            float angle = Random01(seed, 4) * Mathf.PI * 2f, far = Mathf.Lerp(0.42f, 0.98f, Mathf.Sqrt(Random01(seed, 5)));
            Vector2 place = Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * far, rect.size * 0.5f);
            Vector2 drift = new Vector2(Random01(seed, 6) - 0.5f, Random01(seed, 7) - 0.65f) * (rect.height * 0.12f);
            Vector2 wander = new Vector2(Mathf.Sin(time * 1.3f + seed), Mathf.Cos(time * 1.1f + seed * 2f)) * (rect.height * 0.006f);
            float size = rect.height * Mathf.Lerp(0.0035f, 0.0105f, Random01(seed, 8));
            float alpha = Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(0.2f, 0.72f, dots) * Mathf.Clamp01(dots * 5f);
            DrawDot(mesh, rect.center + place + drift * t + wander, size, alpha);
        }
    }

    // Dark in the middle and soft at the edge.
    private void DrawDot(VertexHelper mesh, Vector2 center, float size, float alpha)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(center, Shade(alpha), Vector2.zero);
        for (int i = 0; i < DotCorners; i++)
        {
            float angle = i * Mathf.PI * 2f / DotCorners;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size;
            mesh.AddVert(center + direction * 0.55f, Shade(alpha * 0.85f), Vector2.zero);
            mesh.AddVert(center + direction * 1.3f, Shade(0f), Vector2.zero);
            int a = first + 1 + i * 2, b = first + 1 + (i + 1) % DotCorners * 2;
            mesh.AddTriangle(first, a, b);
            mesh.AddTriangle(a, a + 1, b + 1);
            mesh.AddTriangle(a, b + 1, b);
        }
    }

    // 'dark' is how dark it looks. The screen mixes colors in linear light, where the same alpha looks weaker.
    private Color32 Shade(float dark) => new Color(color.r, color.g, color.b, color.a * (1f - Mathf.Pow(1f - Mathf.Clamp01(dark), 2.2f)));

    private static float Random01(int seed, int which) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + which * 78.233f) * 43758.547f, 1f);
}
