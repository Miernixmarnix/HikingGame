using UnityEngine;

// A small shared helper for playing randomized one-shot sounds without repeating the same
// clip twice in a row. Used by FootstepSystem and PickupSound so both get identical
// "never immediately repeat" behavior without copy-pasting the same logic.
public static class RandomAudioUtility
{
    // Returns a random clip from 'clips', guaranteed to be different from 'lastClip' —
    // unless there's only one clip to choose from (or the array is empty/null), in which
    // case repeating is unavoidable.
    public static AudioClip PickRandomExcluding(AudioClip[] clips, AudioClip lastClip)
    {
        if (clips == null || clips.Length == 0) return null;
        if (clips.Length == 1) return clips[0];

        // Keep rolling until we get something other than the last clip played. With at
        // least 2 clips in the array, this is guaranteed to finish quickly.
        AudioClip chosen;
        do
        {
            chosen = clips[Random.Range(0, clips.Length)];
        }
        while (chosen == lastClip);

        return chosen;
    }
}
