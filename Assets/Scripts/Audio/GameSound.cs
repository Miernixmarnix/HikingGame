using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// The kinds of sound, with the same names as the groups in Assets/Resources/Sound Mixer.
// Steps to Voice belong to the Sound effects slider, and Birds and Nature to the Atmosphere slider.
public enum SoundKind
{
    Music,
    Steps,   // feet and landings
    Effort,  // breathing, yawning, and the sounds of a jump
    Objects, // items, pickups, objectives, and leaves that brush past
    Voice,   // spoken lines
    Birds,
    Nature,  // wind, rain, leaves and branches
}

// Every AudioSource gets a kind with source.SetKind(...), except the music and the buttons of the menus and the
// leaves between two scenes (MenuMusic, MenuSounds, BushPassage). Those go on while the main volume fades out, which Unity
// doesn't do for a source in a mixer, so they follow the sliders by themselves.
// This keeps the mixer equal to the sliders. It makes itself when the game starts and stays while the scenes change. The main volume is AudioListener.volume, see GameSettings.
public class GameSound : MonoBehaviour
{
    private const float Silence = -80f; // the mixer makes no sound at all from here

    private static readonly Dictionary<SoundKind, AudioMixerGroup> groups = new Dictionary<SoundKind, AudioMixerGroup>();
    private static GameSound current;

    private AudioSource effects, atmosphere;
    private AudioClip lastEffect, lastAtmosphere;
    private float talkingUntil = -1f, lower, songUntil = -1f, underSong, underSongBy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Begin()
    {
        groups.Clear();
        current = new GameObject("Game Sound").AddComponent<GameSound>();
        DontDestroyOnLoad(current.gameObject);
        current.effects = current.MakeSource(SoundKind.Objects);
        current.atmosphere = current.MakeSource(SoundKind.Birds);
        current.gameObject.AddComponent<MenuSounds>();
    }

    public static AudioMixerGroup GroupOf(SoundKind kind)
    {
        if (groups.TryGetValue(kind, out AudioMixerGroup group)) return group;
        foreach (AudioMixerGroup one in SoundSettings.Current.mixer.FindMatchingGroups(kind.ToString()))
        {
            if (one.name == kind.ToString()) group = one;
        }
        if (group == null) Debug.LogError($"The Sound Mixer has no group called {kind}.");
        return groups[kind] = group;
    }

    // Like AudioSource.PlayClipAtPoint, for a sound whose own object disappears.
    public static void PlayAt(AudioClip clip, Vector3 place, float volume, SoundKind kind)
    {
        if (clip == null) return;
        AudioSource source = new GameObject("One Sound").AddComponent<AudioSource>();
        source.transform.position = place;
        source.SetKind(kind);
        source.spatialBlend = 1f;
        source.clip = clip;
        source.volume = volume;
        source.Play();
        Destroy(source.gameObject, clip.length + 0.1f);
    }

    // Birds and wind go down a little as long as this is called.
    public static void LowerForVoice()
    {
        if (current != null) current.talkingUntil = Time.unscaledTime + 0.15f;
    }

    // The same for a song, by this many decibel.
    public static void LowerForSong(float by)
    {
        if (current == null) return;
        current.songUntil = Time.unscaledTime + 0.15f;
        current.underSongBy = by;
    }

    // For the settings menu, to hear what a slider does.
    public static void PlayEffectExample()
    {
        SoundSettings settings = SoundSettings.Current;
        current.lastEffect = Play(current.effects, settings.effectExamples, current.lastEffect, settings.effectExampleVolume);
    }

    public static void PlayAtmosphereExample()
    {
        SoundSettings settings = SoundSettings.Current;
        current.lastAtmosphere = Play(current.atmosphere, settings.atmosphereExamples, current.lastAtmosphere, settings.atmosphereExampleVolume);
    }

    private static AudioClip Play(AudioSource source, AudioClip[] clips, AudioClip last, float volume)
    {
        source.Stop();
        source.clip = RandomAudioUtility.PickRandomExcluding(clips, last);
        source.volume = volume;
        if (source.clip != null) source.Play();
        return source.clip;
    }

    private AudioSource MakeSource(SoundKind kind)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.SetKind(kind);
        return source;
    }

    // Every frame, because Unity forgets what is set while the first scene loads.
    private void LateUpdate()
    {
        SoundSettings settings = SoundSettings.Current;
        bool talking = Time.unscaledTime < talkingUntil;
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f) / settings.talkingFade;
        lower = Mathf.MoveTowards(lower, talking ? 1f : 0f, talking ? step : step / 3f);

        underSong = Mathf.MoveTowards(underSong, Time.unscaledTime < songUntil ? 1f : 0f, Mathf.Min(Time.unscaledDeltaTime, 0.1f) / 1.2f);

        settings.mixer.SetFloat("Music", Decibels(GameSettings.MusicVolume));
        settings.mixer.SetFloat("Effects", Decibels(GameSettings.EffectsVolume));
        settings.mixer.SetFloat("Atmosphere", Mathf.Max(Silence, Decibels(GameSettings.AtmosphereVolume) + settings.whileTalking * Mathf.SmoothStep(0f, 1f, lower) + underSongBy * Mathf.SmoothStep(0f, 1f, underSong)));
    }

    // Squared like the main volume, so the middle of a slider sounds like half.
    private static float Decibels(float slider) => slider <= 0.005f ? Silence : Mathf.Max(Silence, 40f * Mathf.Log10(slider));
}

public static class SoundKindExtensions
{
    public static void SetKind(this AudioSource source, SoundKind kind)
    {
        if (source != null) source.outputAudioMixerGroup = GameSound.GroupOf(kind);
    }
}
