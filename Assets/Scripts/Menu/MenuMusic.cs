using System.Collections;
using UnityEngine;

// The music of the start menu. It fades in with the menu, keeps playing on every page, and fades out while the
// hike begins, also when that is in another scene. The end of the song fades out while it quietly begins
// again, so it goes on without a silence. Follows the Volume setting.
public class MenuMusic : MonoBehaviour
{
    public AudioClip song;
    [Range(0f, 1f)] public float volume = 0.6f;
    public float fadeIn = 3f, fadeOut = 2.5f;
    [Tooltip("How much of the forest sounds stays under the music. 0 = none, 1 = as loud as in the game.")]
    [Range(0f, 1f)] public float forest = 0.35f;
    [Tooltip("Seconds that the end of the song fades out, while the next beginning fades in.")]
    [Range(0f, 20f)] public float overlap = 10f;

    private readonly AudioSource[] players = new AudioSource[2];
    private AmbienceDirector ambience;
    private const float SilentFor = 0.5f; // seconds

    private float ambienceVolume, amount, silent, lastTime;
    private int current;
    private bool leaving;

    public void Begin()
    {
        ambience = FindAnyObjectByType<AmbienceDirector>();
        if (ambience != null)
        {
            ambienceVolume = ambience.masterVolume;
            ambience.masterVolume *= forest;
        }
        if (song == null) return;
        for (int i = 0; i < players.Length; i++)
        {
            AudioSource player = players[i] = gameObject.AddComponent<AudioSource>();
            player.clip = song;
            player.playOnAwake = false;
            player.spatialBlend = 0f;
            player.priority = 0;
            // The menu turns all other sound down with the picture, but the music goes on a little longer.
            player.ignoreListenerVolume = player.ignoreListenerPause = true;
            player.volume = 0f;
        }
        players[0].Play();
    }

    // The forest is back as it was; the music dies away by itself.
    public void End()
    {
        if (ambience != null) ambience.masterVolume = ambienceVolume;
        FadeAway();
    }

    public void FadeAway()
    {
        if (leaving || players[0] == null) return;
        leaving = true;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        StartCoroutine(Leave());
    }

    private void Update()
    {
        if (players[0] == null) return;
        if (!leaving) amount = Mathf.MoveTowards(amount, 1f, Time.unscaledDeltaTime / Mathf.Max(fadeIn, 0.01f));
        AudioSource now = players[current];
        if (now.isPlaying)
        {
            silent = 0f;
            lastTime = now.time;
            if (!leaving && lastTime > song.length - overlap)
            {
                current = 1 - current;
                players[current].time = lastTime = 0f;
                players[current].Play();
            }
        }
        else if (!leaving && song.loadState != AudioDataLoadState.Loading)
        {
            // Clicking on another window silences the game, and the song goes on by itself when the player is back. So a
            // moment of silence is no reason to start it again: then it would be heard twice. Only when it really stopped,
            // for example because a headset was plugged in, it goes on from where it was.
            silent += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (silent > SilentFor)
            {
                silent = 0f;
                players[1 - current].Stop();
                now.Play();
                now.time = lastTime;
            }
        }
        float sliders = GameSettings.MasterVolume * GameSettings.MusicVolume; // see GameSound
        float loudness = volume * Mathf.SmoothStep(0f, 1f, amount) * sliders * sliders;
        players[current].volume = loudness;
        AudioSource before = players[1 - current];
        before.volume = loudness * Mathf.SmoothStep(0f, 1f, (song.length - before.time) / Mathf.Max(overlap, 0.01f));
    }

    private IEnumerator Leave()
    {
        while (amount > 0f)
        {
            amount -= Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(fadeOut, 0.01f);
            yield return null;
        }
        foreach (AudioSource player in players) player.Stop();
        song.UnloadAudioData();
        Destroy(gameObject);
    }
}
