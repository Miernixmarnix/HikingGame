using UnityEngine;

// The colors of what is on screen, in one place: the warm wood of the hotbar, plain white texts, and the
// greens of the HIXZ brand. Nothing glows.
public static class HixzStyle
{
    // The brand. Paint is only for what the player points at or has switched on, and for small details.
    public static readonly Color TrailGreen = new Color32(0x5E, 0xA6, 0x6E, 255);
    public static readonly Color Paint = new Color32(0x4A, 0x85, 0x59, 255);

    // Wood.
    public static readonly Color Groove = new Color32(62, 41, 33, 255);         // cut into the wood
    public static readonly Color Slot = new Color32(118, 82, 63, 255);          // the same as in the hotbar
    public static readonly Color SlotHover = new Color32(150, 108, 84, 255);

    // Text.
    public static readonly Color Cream = new Color32(0xF6, 0xEC, 0xD8, 255);

    public static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
}
