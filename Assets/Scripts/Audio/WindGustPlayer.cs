using System.Collections;
using UnityEngine;

// Plays occasional randomized wind gust one-shots on top of AmbienceDirector's beds. Gusts
// get more frequent and louder as the player's exposure rises — the same Exposure value the
// bed crossfade uses, so both systems always agree on "how exposed am I right now."
//
// Put this on the same GameObject as AmbienceDirector.
[RequireComponent(typeof(AmbienceDirector))]
public class WindGustPlayer : MonoBehaviour
{
    [Tooltip("The AmbienceDirector to read Exposure from. If left empty, this auto-finds one on the same GameObject.")]
    public AmbienceDirector director;

    [Tooltip("Gust sound effects to pick from at random.")]
    public AudioClip[] gustClips;

    [Tooltip("How many gusts can play at once (pooled AudioSources, so overlapping gusts don't cut each other off).")]
    public int voiceCount = 3;

    [Tooltip("Random seconds between gusts while barely exposed (min, max).")]
    public Vector2 intervalAtCalm = new Vector2(14f, 28f);

    [Tooltip("Random seconds between gusts while fully exposed (min, max).")]
    public Vector2 intervalAtExposed = new Vector2(5f, 12f);

    [Tooltip("Gust volume while barely exposed.")]
    public float volumeAtCalm = 0.12f;

    [Tooltip("Gust volume while fully exposed.")]
    public float volumeAtExposed = 0.55f;

    [Tooltip("Each gust gets a random pitch from this range, for variety.")]
    public Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    [Tooltip("Maximum left/right stereo pan a gust can be randomized to (0 = center only, 1 = fully hard left/right).")]
    public float maxPan = 0.7f;

    [Tooltip("Below this exposure, gusts stop entirely rather than playing quietly.")]
    public float minExposureToPlay = 0.05f;

    // Pooled one-shot AudioSources gusts are played from.
    private AudioSource[] voices;

    // Avoids playing the same gust clip twice back to back.
    private AudioClip lastClipPlayed;

    // How often to check back in when exposure is currently too low to play at all.
    private const float BelowThresholdRecheckInterval = 1f;

    private void Awake()
    {
        if (director == null)
        {
            director = GetComponent<AmbienceDirector>();
        }

        voices = new AudioSource[voiceCount];
        for (int i = 0; i < voiceCount; i++)
        {
            voices[i] = CreateVoice(i);
        }
    }

    private AudioSource CreateVoice(int index)
    {
        GameObject go = new GameObject($"GustVoice_{index}");
        go.transform.SetParent(transform, false);

        AudioSource source = go.AddComponent<AudioSource>();
        source.SetKind(SoundKind.Nature);
        source.loop = false;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D, matching the ambience beds
        return source;
    }

    // Started in Start (not Awake) so AmbienceDirector has definitely finished its own Awake
    // — and produced a real Exposure value — before this coroutine ever reads it.
    private void Start()
    {
        StartCoroutine(GustLoop());
    }

    private IEnumerator GustLoop()
    {
        while (true)
        {
            float exposure = director != null ? director.Exposure : 0f;

            if (exposure < minExposureToPlay)
            {
                // Too calm for gusts right now — check back shortly rather than committing to
                // a long wait based on an exposure value that might rise well before then.
                yield return new WaitForSeconds(BelowThresholdRecheckInterval);
                continue;
            }

            Vector2 interval = Vector2.Lerp(intervalAtCalm, intervalAtExposed, exposure);
            float wait = Random.Range(interval.x, interval.y);
            yield return new WaitForSeconds(wait);

            // Re-read exposure now — the player may have climbed, descended, or the wait may
            // have simply been long enough that the value has drifted since we last checked.
            exposure = director != null ? director.Exposure : 0f;
            if (exposure < minExposureToPlay) continue;

            PlayGust(exposure);
        }
    }

    private void PlayGust(float exposure)
    {
        AudioSource voice = FindFreeVoice();
        if (voice == null) return; // all voices busy — skip this gust rather than cutting one off

        AudioClip clip = RandomAudioUtility.PickRandomExcluding(gustClips, lastClipPlayed);
        if (clip == null) return;

        lastClipPlayed = clip;

        voice.clip = clip;
        voice.volume = Mathf.Lerp(volumeAtCalm, volumeAtExposed, exposure);
        voice.pitch = Random.Range(pitchRange.x, pitchRange.y);
        voice.panStereo = Random.Range(-maxPan, maxPan);
        voice.Play();
    }

    private AudioSource FindFreeVoice()
    {
        foreach (AudioSource voice in voices)
        {
            if (!voice.isPlaying) return voice;
        }
        return null;
    }
}
