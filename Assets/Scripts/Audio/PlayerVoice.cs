using UnityEngine;

// The recordings of the player's own voice, the same in every scene. There is one: Assets/Resources/Player Voice.
// What he says at a place is on that place: a Thought Border or a Thought Place.
[CreateAssetMenu(menuName = "Trailhead/Player Voice")]
public class PlayerVoice : ScriptableObject
{
    [Tooltip("Everything the voice does. The volume in the settings menu comes on top of it.")]
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("Yawn, once at the start of a new hike")]
    public AudioClip[] yawns;
    [Range(0f, 1f)] public float yawnVolume = 0.75f;
    [Tooltip("Seconds after the picture is there: from, to.")]
    public Vector2 yawnAfter = new Vector2(1.5f, 2.4f);
    [Tooltip("Degrees that the head goes up with it. 0 = not.")]
    [Range(0f, 6f)] public float yawnNod = 1.8f;

    [Header("Out of breath after running")]
    public AudioClip[] breathIn;
    public AudioClip[] breathOut;
    [Range(0f, 1f)] public float breathVolume = 0.8f;
    [Tooltip("It begins when this part of the stamina is left. At the second number it is as heavy as it gets.")]
    public Vector2 staminaLeft = new Vector2(0.65f, 0.1f);
    [Tooltip("Seconds that one breath takes: when nearly rested, and when exhausted.")]
    public Vector2 breathSeconds = new Vector2(1.1f, 0.74f);

    [Header("Jumping")]
    [Tooltip("Never the same one twice in a row.")]
    public AudioClip[] jumps;
    [Range(0f, 1f)] public float jumpVolume = 0.5f;
    [Tooltip("The part of the jumps with a sound, as far as the pause allows it.")]
    [Range(0f, 1f)] public float jumpChance = 0.5f;
    [Tooltip("Seconds without a sound after a jump that had one: from, to.")]
    public Vector2 jumpPause = new Vector2(2.5f, 4f);
    [Tooltip("Jumping on and on makes that pause longer every time, up to this many times.")]
    [Range(1f, 5f)] public float jumpPauseGrows = 2.5f;
    [Tooltip("The first jump after this many seconds without jumping always has a sound.")]
    [Range(1f, 30f)] public float jumpRest = 8f;

    private static PlayerVoice current;
    public static PlayerVoice Current => current != null ? current : current = Resources.Load<PlayerVoice>("Player Voice");
}
