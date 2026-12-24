using UnityEngine;

// The colors of the HIXZ brand, in one place for everything on screen. Trail green marks what the player
// can act on and nothing else. Only for menus and other UI, never for the world itself.
// The fonts and shapes that go with them are in UIBuilder.
public static class HixzStyle
{
    public static readonly Color Forest = new Color32(0x1E, 0x2B, 0x22, 255);
    public static readonly Color TrailGreen = new Color32(0x5E, 0xA6, 0x6E, 255);
    public static readonly Color HoverGreen = new Color32(0x4A, 0x85, 0x59, 255);
    public static readonly Color LightGreen = new Color32(0x8D, 0xD4, 0x9D, 255);
    public static readonly Color DeepGreen = new Color32(0x1B, 0x30, 0x22, 255);
    public static readonly Color Panel = new Color32(0x05, 0x0A, 0x06, 255);
    public static readonly Color White = Color.white;

    // Made from the ones above.
    public static readonly Color Border = Fade(White, 0.14f);
    public static readonly Color MutedText = Fade(White, 0.62f);
    public static readonly Color PressedGreen = new Color32(0x3A, 0x6A, 0x47, 255);
    public static readonly Color Disabled = new Color32(0x2A, 0x33, 0x2D, 255);

    public static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
}
