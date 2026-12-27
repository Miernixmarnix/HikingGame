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
    };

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
            string name = PlayerPrefs.GetString(ColorKey, "");
            FigureColor[] all = Current.colors;
            foreach (FigureColor one in all) if (one.name == name) return one;
            return all[0];
        }
        set
        {
            if (value == Chosen) return;
            PlayerPrefs.SetString(ColorKey, value.name);
            ColorChanged?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ColorChanged = null;
}
