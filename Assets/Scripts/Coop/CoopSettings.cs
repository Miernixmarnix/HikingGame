using UnityEngine;

// The chat and the scene at the end of the climb of a hike together. There is one: Assets/Resources/Hiking Together.
[CreateAssetMenu(menuName = "Trailhead/Hiking Together")]
public class CoopSettings : ScriptableObject
{
    [Header("Chat")]
    public Font chatFont;
    [Tooltip("When a message of the friend comes in.")]
    public AudioClip chatSound;
    [Range(0f, 1f)] public float chatVolume = 0.3f;

    [Header("You won: when")]
    [Tooltip("Also for someone who hikes alone, with one hiker in the picture.")]
    public bool alsoAlone = true;

    [Header("You won: the picture")]
    [Tooltip("The ledge, the camera, the light and the places of the hikers. Make another prefab with a Win Stage on it to change the place.")]
    public WinStage stage;
    [Tooltip("Where it is, from the border at the end of the climb: to the right, up and forward, in meters.")]
    public Vector3 place = new Vector3(0f, 12f, 8f);
    [Tooltip("Where the camera looks, in degrees from the direction of the path.")]
    public float turn = -90f;
    [Tooltip("The hour that the light is of. The clock of the hike itself goes on as it was.")]
    [Range(0f, 23.9f)] public float hour = 17.3f;
    public string text = "YOU WON";
    [Tooltip("Seconds after the picture appears until the two choices are there.")]
    public float choicesAfter = 6f;
    public float fadeOut = 0.9f, fadeIn = 1.1f;

    [Header("You won: music and dance")]
    public AudioClip song;
    [Range(0f, 1f)] public float songVolume = 0.5f;
    [Tooltip("How much quieter birds and wind are meanwhile, in decibel.")]
    [Range(-40f, 0f)] public float natureUnderSong = -14f;
    [Tooltip("The dance follows these two. A beat too early or too late: change First Beat a little.")]
    public float beatsPerMinute = 113.85f;
    [Tooltip("Seconds from the start of the song to its first beat.")]
    public float firstBeat = 0.072f;
    [Tooltip("Seconds that they stand still before they dance. It begins on the next beat that fits.")]
    public float standFor = 2f;

    private static CoopSettings current;
    public static CoopSettings Current => current != null ? current : current = Resources.Load<CoopSettings>("Hiking Together");
}
