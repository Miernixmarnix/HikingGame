using System;
using UnityEngine;

// What is the same for the player in every scene: how fast he goes, which figure he is, and the colors to choose from.
// There is one: Assets/Resources/Player Body.
[CreateAssetMenu(menuName = "Trailhead/Player Settings")]
public class PlayerSettings : ScriptableObject
{
    public enum Figure { HixzFigure, LowPolyHiker }

    [Serializable]
    public class FigureColor
    {
        public string name;
        public Color color;
        [Tooltip("A soft lighter edge around him, so he can be seen in the dark. More for dark colors.")]
        [Range(0f, 0.5f)] public float edge;
    }

    [Header("Speed in meters per second")]
    [Tooltip("Steps, footstep sounds and the bobbing view go along with it.")]
    [Range(1f, 10f)] public float walkSpeed = 4.2f;
    [Tooltip("With Shift. About 6 is a jog and 7.5 a sprint; his arms, legs and the bobbing view follow by themselves.")]
    [Range(1f, 15f)] public float sprintSpeed = 6f;

    [Header("Stamina")]
    [Tooltip("Seconds of running from a full bar to an empty one.")]
    [Range(1f, 60f)] public float runSeconds = 8f;
    [Tooltip("Seconds without running from an empty bar to a full one.")]
    [Range(1f, 60f)] public float restSeconds = 6.7f;

    [Header("Player Body")]
    [Tooltip("Hixz Figure = the smooth figure of the logo. Low Poly Hiker = the hiker with a shirt, trousers and shoes.")]
    public Figure figure = Figure.HixzFigure;
    public PlayerFigure hixzFigure, lowPolyHiker;

    [Header("Colors of the player and of the hiker in the menus")]
    [Tooltip("The dots in the menus, from left to right. The first is for a new player; on the hill of the start menu that one is the dark color of the Stage object. Add a line to add a color.")]
    public FigureColor[] colors =
    {
        new FigureColor { name = "Black", color = new Color32(0x10, 0x12, 0x14, 255), edge = 0.4f },
        new FigureColor { name = "White", color = new Color32(0xFF, 0xFF, 0xFF, 255), edge = 0.05f },
        new FigureColor { name = "Dark blue", color = new Color32(0x1B, 0x2F, 0x5B, 255), edge = 0.25f },
        new FigureColor { name = "Dark red", color = new Color32(0x7A, 0x1E, 0x22, 255), edge = 0.12f },
        new FigureColor { name = "Dark orange", color = new Color32(0xB8, 0x50, 0x1A, 255), edge = 0.08f },
        new FigureColor { name = "Yellow", color = new Color32(0xC7, 0x9A, 0x2B, 255), edge = 0.05f },
    };

    [Tooltip("What the other hiker wears on his back. Your own body only has it in his shadow.")]
    public GameObject backpack;

    [Header("Hiking together: the colors of the one with the code, and of the friend")]
    [Tooltip("Names from the list above. The first one is for who doesn't choose.")]
    public string[] hostColors = { "Black", "Dark blue", "Yellow" };
    public string[] guestColors = { "White", "Dark orange", "Dark red" };

    private static PlayerSettings current;
    public static PlayerSettings Current => current != null ? current : current = Resources.Load<PlayerSettings>("Player Body");

    // ---- The chosen color, remembered between sessions like the other options ----

    private const string ColorKey = "Settings.PlayerColor";
    public static event Action ColorChanged;

    // By name, so another order of the list doesn't change it.
    public static bool IsFirst => Chosen == Current.colors[0];

    public static FigureColor Chosen
    {
        get
        {
            if (role != Role.Alone) return together;
            string name = GameCopy.GetString(ColorKey, "");
            FigureColor[] all = Current.colors;
            foreach (FigureColor one in all) if (one.name == name) return one;
            return all[0];
        }
        set
        {
            if (value == Chosen) return;
            if (role != Role.Alone) together = value;
            else GameCopy.SetString(ColorKey, value.name);
            ColorChanged?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ColorChanged = null;
        role = Role.Alone;
        together = null;
        palette = null;
    }

    // ---- Hiking together. That color is another one, and is forgotten afterwards ----

    public enum Role { Alone, Host, Guest }

    private static Role role;
    private static FigureColor together;
    private static FigureColor[] palette;

    public static void SetRole(Role to)
    {
        if (role == to) return;
        role = to;
        palette = null;
        together = to != Role.Alone ? Palette[0] : null;
        ColorChanged?.Invoke();
    }

    // The colors that this player can choose from now. The same array as long as that doesn't change.
    public static FigureColor[] Palette => role == Role.Alone ? Current.colors : palette ??= Of(role);

    // The color of the other one. A name that he can't have gives his first color.
    public static FigureColor Named(string name, Role of)
    {
        FigureColor[] all = Of(of);
        return Array.Find(all, one => one.name == name) ?? all[0];
    }

    private static FigureColor[] Of(Role role)
    {
        string[] names = role == Role.Host ? Current.hostColors : Current.guestColors;
        FigureColor[] found = Array.FindAll(Array.ConvertAll(names, name => Array.Find(Current.colors, one => one.name == name)), one => one != null);
        return found.Length > 0 ? found : Current.colors;
    }
}
