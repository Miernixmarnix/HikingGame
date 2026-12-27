using UnityEngine;

// Everything about the first minutes of a new hike: the black opening with the car, the yawn, and the line on the ground to
// the backpack. There is one: Assets/Resources/Start Of The Hike. Trailhead > Start Of The Hike opens it.
public class HikeStartSettings : ScriptableObject
{
    [Header("Black, while the car is heard")]
    [Tooltip("Seconds. It is never shorter than the sounds.")]
    [Range(0f, 12f)] public float black = 5.2f;
    [Tooltip("Seconds that the black takes to go away after that.")]
    [Range(0.2f, 10f)] public float fade = 3f;
    [Tooltip("The part of that fade after which the player can move and look around. 1 = when it is completely gone.")]
    [Range(0f, 1f)] public float controlAt = 0.75f;

    [Header("The car")]
    [Tooltip("It runs for a moment and is turned off.")]
    public AudioClip engine;
    [Range(0f, 1f)] public float engineVolume = 0.55f;
    public AudioClip doorOpens;
    [Range(0f, 1.6f)] public float doorOpensVolume = 1.15f;
    public AudioClip doorCloses;
    [Range(0f, 1.6f)] public float doorClosesVolume = 1.15f;
    [Tooltip("Seconds: before the engine is heard, between the engine and the door, and between opening and closing the door.")]
    public Vector3 pauses = new Vector3(0.25f, 0.1f, 0.35f);

    [Header("The yawn, when the black is gone")]
    [Tooltip("The recordings are in Player Voice.")]
    [Range(0f, 1f)] public float yawnVolume = 0.75f;
    [Tooltip("Degrees that the head goes up with it. 0 = not.")]
    [Range(0f, 6f)] public float yawnNod = 1.8f;

    [Header("The line on the ground to the backpack")]
    public Color lineColor = new Color32(0x5E, 0xA6, 0x6E, 0xFF);
    [Tooltip("Meters.")]
    [Range(0.05f, 1f)] public float lineWidth = 0.3f;
    [Tooltip("Meters per second that it grows towards the backpack.")]
    [Range(1f, 40f)] public float lineSpeed = 9f;
    [Tooltip("Seconds that it takes to go away when the backpack is picked up.")]
    [Range(0f, 5f)] public float lineFade = 0.6f;

    private static HikeStartSettings current;
    public static HikeStartSettings Current => current != null ? current : current = Resources.Load<HikeStartSettings>("Start Of The Hike");
}
