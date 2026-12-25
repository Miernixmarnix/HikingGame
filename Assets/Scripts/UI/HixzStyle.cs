using UnityEngine;

// The colors of everything on screen, in one place: warm matte wood like a hand-made trail sign, with the
// greens of the HIXZ brand as paint on it. Nothing glows and nothing is see-through.
// The wood itself is drawn by WoodArt, and UIBuilder puts the pieces together.
public static class HixzStyle
{
    // The brand. Paint is only for what the player points at or has switched on, and for small details.
    public static readonly Color TrailGreen = new Color32(0x5E, 0xA6, 0x6E, 255);
    public static readonly Color Paint = new Color32(0x4A, 0x85, 0x59, 255);
    public static readonly Color PaintPressed = new Color32(0x3A, 0x6A, 0x47, 255);
    public static readonly Color Forest = new Color32(0x1E, 0x2B, 0x22, 255);

    // Wood. The pictures of the planks are grey, and these give them their color.
    public static readonly Color LightWood = new Color32(222, 167, 124, 255);   // signs and buttons
    public static readonly Color BoardWood = new Color32(134, 92, 70, 255);     // the boards behind them
    public static readonly Color DarkWood = new Color32(86, 57, 45, 255);       // beams at the back
    public static readonly Color Groove = new Color32(62, 41, 33, 255);         // cut into the wood
    public static readonly Color Slot = new Color32(118, 82, 63, 255);          // the same as in the hotbar
    public static readonly Color SlotHover = new Color32(150, 108, 84, 255);

    // Text.
    public static readonly Color Cream = new Color32(0xF6, 0xEC, 0xD8, 255);
    public static readonly Color MutedText = new Color32(0xD9, 0xC4, 0xA8, 255);
    public static readonly Color Carved = new Color32(0x3B, 0x26, 0x1C, 255);   // titles, cut into a light plank

    public static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
}
