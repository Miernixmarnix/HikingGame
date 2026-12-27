using UnityEngine;

// What a player says at every place, together in one file, so a line or its recording can change without code. The host says
// Marnix's lines, which are on the places themselves. The friend who joins has the file Assets/Resources/Second Voice.
// A line without a recording is only shown. Trailhead > Update Voice Recordings puts recordings in it by itself.
[CreateAssetMenu(menuName = "Trailhead/Voice Lines")]
public class VoiceLines : ScriptableObject
{
    [Header("On the parking lot")]
    [Tooltip("At the bushes without the backpack. The first one first.")]
    public ThoughtBorder.Line[] withoutBackpack =
    {
        new ThoughtBorder.Line { text = "Wait, my backpack's still back there." },
        new ThoughtBorder.Line { text = "Not without my gear." },
    };
    [Tooltip("At the bushes with the backpack, as long as a hike together stays on the parking lot.")]
    public ThoughtBorder.Line[] notYet = { new ThoughtBorder.Line { text = "I'll stick around here for a bit." } };
    [Tooltip("At the sign of the trail, once in a hike.")]
    public ThoughtBorder.Line sign = new ThoughtBorder.Line { text = "HIXZ Trail. Sounds like the one." };
    [Tooltip("At the borders on the roads.")]
    public ThoughtBorder.Line[] roads =
    {
        new ThoughtBorder.Line { text = "Pretty sure the trail's the other way." },
        new ThoughtBorder.Line { text = "Nope, that's just the road." },
    };

    [Header("On the trail. Ready for later: a hike together doesn't go there yet")]
    [Tooltip("Just after the bushes, once in a hike.")]
    public ThoughtBorder.Line afterBushes = new ThoughtBorder.Line { text = "Right behind you." };
    [Tooltip("At the openings beside the trail.")]
    public ThoughtBorder.Line[] sideOpenings = { new ThoughtBorder.Line { text = "Let's not get lost in there." } };
    [Tooltip("At the end of the climb.")]
    public ThoughtBorder.Line endOfClimb = new ThoughtBorder.Line { text = "I can almost see it." };

    public ThoughtBorder.Line[] All
    {
        get
        {
            var all = new System.Collections.Generic.List<ThoughtBorder.Line>();
            all.AddRange(withoutBackpack);
            all.AddRange(notYet);
            all.Add(sign);
            all.AddRange(roads);
            all.Add(afterBushes);
            all.AddRange(sideOpenings);
            all.Add(endOfClimb);
            return all.ToArray();
        }
    }

    private static VoiceLines second;
    public static VoiceLines Second => second != null ? second : second = Resources.Load<VoiceLines>("Second Voice");

    // What belongs to a line that the friend says, or null. Both have the same scene, so nothing has to be sent.
    public static AudioClip RecordingOf(string text, string name)
    {
        bool Is(ThoughtBorder.Line line) => line.text == text && line.voice != null && line.voice.name == name;
        foreach (ThoughtBorder.Line line in Second.All) if (Is(line)) return line.voice;
        foreach (SignLook sign in FindObjectsByType<SignLook>(FindObjectsInactive.Include)) if (Is(sign.line)) return sign.line.voice;
        foreach (ThoughtBorder border in FindObjectsByType<ThoughtBorder>())
        {
            foreach (ThoughtBorder.Line line in border.lines) if (Is(line)) return line.voice;
        }
        return null;
    }
}
