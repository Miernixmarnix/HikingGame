using System;
using UnityEngine;

// A border in the player's head: over the last meters they slow down, stop, hum and think that they don't need to go this
// way. Nothing to bump into, and walking back or along it is free at once. Put Assets/Prefabs/Story/ThoughtBorder.prefab
// across a road or path, with its blue arrow pointing to where the player can't go, and set how wide it is.
[DefaultExecutionOrder(50)] // after PlayerMovement
public class ThoughtBorder : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        [TextArea(1, 3)] public string text;
        [Tooltip("A recording of this line. It then plays instead of the humph, and the text goes away after it.")]
        public AudioClip voice;

        // Returns false while the player is still saying something else.
        public bool Say(PlayerThoughts thoughts, float volume) => voice != null && thoughts.Say(text, voice.length + 1.4f, voice, volume);

        // The same, but a line that isn't recorded yet is only shown.
        public bool SayOrShow(PlayerThoughts thoughts, float volume, float seconds) => voice != null ? Say(thoughts, volume) : thoughts.Say(text, seconds, null, 0f);
    }

    [Tooltip("What the player thinks. The next time it is another one.")]
    public Line[] lines =
    {
        new Line { text = "I don't need to go this way. I should probably get to the hiking trail." },
        new Line { text = "Nothing for me down this road. The trail is the other way." },
        new Line { text = "I came here to hike, not to walk the road." },
    };
    [Tooltip("Short sounds for lines without a recording.")]
    public AudioClip[] humphs;
    [Range(0f, 1f)] public float humphVolume = 0.7f, voiceVolume = 1f;

    [Header("Where")]
    [Tooltip("Meters to both sides of this object together.")]
    public float width = 9f;
    [Tooltip("Meters before the border in which the player slows down.")]
    public float slowDown = 2.8f;

    [Tooltip("Chooses what the friend says here in a hike together, see Second Voice in Assets/Resources.")]
    public Place place;
    public enum Place { Road, SideOpening, EndOfClimb }

    [Header("When")]
    [Tooltip("Seconds that the text stays, with fading in and out. With a recording it stays a moment longer than that.")]
    public float seconds = 4.2f;
    [Tooltip("Seconds before the player thinks of it again.")]
    public float quiet = 20f;

    private const float High = 5f, Behind = 3f;

    private PlayerMovement player;
    private Rigidbody body;
    private bool steppedBack = true;

    // All borders on the roads share one, so another road doesn't give the same line again.
    protected class Memory { public float next; public int count, last = -1; }
    private static Memory roads = new Memory();
    protected virtual Memory Said => roads;

    // Nothing stops the player then.
    protected virtual bool IsOpen => false;

    protected virtual void OnSaid() { }

    // What he says here. The friend who joined has his own lines, also when he has no recordings yet.
    protected virtual Line[] Lines => !CoopGame.IsGuest ? lines : place == Place.SideOpening ? VoiceLines.Second.sideOpenings : place == Place.EndOfClimb ? new[] { VoiceLines.Second.endOfClimb } : VoiceLines.Second.roads;

    // Without a recording: not a hum in the voice of somebody else.
    protected virtual bool Hums => !CoopGame.IsGuest;

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => roads = new Memory();

    protected virtual void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) body = player.GetComponent<Rigidbody>();
        Said.next = Mathf.Min(Said.next, Time.time);
        if (place == Place.EndOfClimb) gameObject.AddComponent<WinPlace>();
    }

    private void FixedUpdate()
    {
        if (body == null || body.isKinematic || IsOpen) return;
        Vector3 spot = transform.InverseTransformPoint(body.position), onward = transform.forward;
        onward.y = 0f;
        onward.Normalize();
        float left = -spot.z; // meters to the border
        if (left > slowDown + 0.4f) steppedBack = true;
        if (left > slowDown || left < -Behind || Mathf.Abs(spot.x) > width * 0.5f || Mathf.Abs(spot.y) > High) return;

        Vector3 velocity = body.linearVelocity, flat = new Vector3(velocity.x, 0f, velocity.z);
        float speed = Vector3.Dot(flat, onward);
        if (speed <= 0.01f) return;

        // Slower and slower, so they stand still just before it, however fast they came.
        float near = Mathf.Clamp01(left / slowDown), allowed = Mathf.Max(player.WalkSpeed, 1f) * 1.7f * near * near;
        if (speed > allowed)
        {
            // Someone who walks almost straight at it stops, instead of drifting along it.
            float straight = Mathf.InverseLerp(0.55f, 0.9f, speed / flat.magnitude), keep = Mathf.Lerp(1f, allowed / speed, straight);
            flat = (flat - onward * speed) * keep + onward * allowed;
            float before = new Vector2(velocity.x, velocity.z).magnitude;
            body.linearVelocity = new Vector3(flat.x, velocity.y, flat.z);
            player.HoldBack(flat.magnitude / before);
        }
        if (near < 0.55f && steppedBack && Time.time >= Said.next && !PauseMenu.IsPaused) Think();
    }

    private void Think()
    {
        Line[] lines = Lines;
        if (lines == null || lines.Length == 0) return;
        // The first one first, and then never the same twice in a row.
        int next = Said.count < lines.Length ? Said.count : UnityEngine.Random.Range(0, lines.Length);
        if (next == Said.last && lines.Length > 1) next = (next + 1) % lines.Length;

        Line line = lines[next];
        PlayerThoughts thoughts = PlayerThoughts.Of(player);
        bool said = line.voice != null || !Hums ? line.SayOrShow(thoughts, voiceVolume, seconds) : thoughts.Say(line.text, seconds, RandomAudioUtility.PickRandomExcluding(humphs, null), humphVolume, UnityEngine.Random.Range(0.96f, 1.04f));
        if (!said) return; // still busy with something else

        Said.count++;
        Said.last = next;
        Said.next = Time.time + quiet;
        steppedBack = false;
        OnSaid();
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.35f);
        Gizmos.DrawCube(Vector3.up * 1.2f, new Vector3(width, 2.4f, 0.05f));
        Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(0f, 1.2f, -slowDown * 0.5f), new Vector3(width, 2.4f, slowDown));
        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Gizmos.DrawLine(Vector3.up, Vector3.up + Vector3.forward * 1.5f);
    }
}
