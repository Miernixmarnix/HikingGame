using UnityEngine;

// Attach this to the Player GameObject (NOT to any pickup item), alongside an AudioSource.
// Plays a random "item collected" sound whenever the player picks something up.
// Living on the player instead of the item means the sound keeps playing even after the
// picked-up item is destroyed.
[RequireComponent(typeof(AudioSource))]
public class PickupSound : MonoBehaviour
{
    [Header("Audio Source")]
    // The AudioSource pickup sounds play from. If left empty, the first AudioSource on the
    // player is used.
    public AudioSource audioSource;

    [Header("Pickup Clips")]
    // Drag one or more "item collected" sound effects here. A random one plays each pickup,
    // and — thanks to RandomAudioUtility — the same clip never plays twice in a row.
    public AudioClip[] pickupClips;

    // Remembered so the next pickup avoids repeating this exact clip.
    private AudioClip lastClipPlayed;

    private void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        audioSource.SetKind(SoundKind.Objects);
    }

    // Call this from PlayerInteraction whenever a pickup is successfully collected.
    public void PlayRandomPickupSound()
    {
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(pickupClips, lastClipPlayed);
        if (clip == null) return;

        lastClipPlayed = clip;
        audioSource.PlayOneShot(clip);
    }
}
