using UnityEngine;

// The recordings of the player's own voice, the same in every scene. There is one: Assets/Resources/Player Voice.
// What he says at a place is on that place, for example a Thought Border.
[CreateAssetMenu(menuName = "Trailhead/Player Voice")]
public class PlayerVoice : ScriptableObject
{
    [Tooltip("Everything the voice does. The volume in the settings menu comes on top of it.")]
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("Yawn, once at the start of a new hike")]
    [Tooltip("How loud is in Start Of The Hike.")]
    public AudioClip[] yawns;

    [Header("Out of breath, now and then after running until the stamina is completely gone")]
    public AudioClip[] breathIn;
    public AudioClip[] breathOut;
    [Range(0f, 1f)] public float breathVolume = 0.35f;
    [Tooltip("He is heard once in this many times that the stamina runs out: from, to. Every time another number between these.")]
    public Vector2Int breathEvery = new Vector2Int(3, 4);
    [Tooltip("Seconds that he is at least not heard again.")]
    [Range(0f, 900f)] public float breathPause = 120f;
    [Tooltip("How many times he breathes in and out then.")]
    [Range(1, 6)] public int breaths = 2;
    [Tooltip("Seconds that one breath takes: the first, and the last.")]
    public Vector2 breathSeconds = new Vector2(0.9f, 1.15f);
    [Tooltip("Running out counts again once this part of the stamina is back, so one long exhausted stretch counts once.")]
    [Range(0.1f, 1f)] public float restedAt = 0.5f;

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
