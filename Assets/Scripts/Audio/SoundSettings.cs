using UnityEngine;
using UnityEngine.Audio;

// What every kind of sound shares. There is one: Assets/Resources/Sound Settings.
// How loud each kind is, is in the mixer: double-click Assets/Resources/Sound Mixer and drag the fader of a group.
// The faders of Music, Effects and Atmosphere belong to the sliders in the settings menu; change the groups below them.
[CreateAssetMenu(menuName = "Trailhead/Sound Settings")]
public class SoundSettings : ScriptableObject
{
    public AudioMixer mixer;

    [Header("While the player says something")]
    [Tooltip("How much quieter birds and wind get then, in decibel. 0 = not.")]
    [Range(-20f, 0f)] public float whileTalking = -4f;
    [Tooltip("Seconds that going down takes. Coming back takes three times as long.")]
    [Range(0.05f, 2f)] public float talkingFade = 0.35f;

    [Header("Examples in the settings menu")]
    [Tooltip("One of these is heard when the Sound effects slider is let go.")]
    public AudioClip[] effectExamples;
    [Range(0f, 1f)] public float effectExampleVolume = 0.45f;
    [Tooltip("One of these is heard when the Atmosphere slider is let go.")]
    public AudioClip[] atmosphereExamples;
    [Range(0f, 1f)] public float atmosphereExampleVolume = 0.5f;

    [Header("Buttons in the menus")]
    public MenuSoundSet menu;

    private static SoundSettings current;
    public static SoundSettings Current => current != null ? current : current = Resources.Load<SoundSettings>("Sound Settings");
}
