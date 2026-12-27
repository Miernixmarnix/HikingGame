using System.Collections;
using UnityEngine;

// The first moments of a new hike. In the dark a car stops and its door closes: the player got out. When the black is gone
// they yawn, because it is early. Not when they continue, and not when they come back.
// How long and how loud is in Assets/Resources/Start Of The Hike.
public class HikeStart : MonoBehaviour
{
    // The start menu sets it when a new hike begins.
    public static bool IsNew { get; set; }

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsNew = false;

    private const float LikeObjects = 0.56f; // the fader of Objects in the Sound Mixer, -5 dB
    private const float AfterDoor = 0.3f;    // seconds

    private AudioSource car;
    private float loud;

    private void Awake()
    {
        bool isNew = IsNew;
        IsNew = false;
        enabled = isNew;
    }

    private IEnumerator Start()
    {
        HikeStartSettings settings = HikeStartSettings.Current;
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        CameraController view = FindAnyObjectByType<CameraController>();
        ArrivalFade fade = FindAnyObjectByType<ArrivalFade>();
        player.ControlFactor = 0f;
        view.LookLocked = true;

        // The black silences everything else, so this one isn't in the mixer, see GameSound.
        car = gameObject.AddComponent<AudioSource>();
        car.playOnAwake = false;
        car.spatialBlend = 0f;
        car.ignoreListenerVolume = true;

        fade.Darken(1f);
        float time = 0f;
        yield return null; // the first frames of a scene are slow
        yield return null;
        // In a hike together both hear the car at the same moment.
        for (float waited = 0f; waited < 15f && CoopGame.IsConnected && !CoopGame.IsFriendHere; waited += Step)
        {
            fade.Darken(1f);
            yield return null;
        }
        yield return Wait(settings.pauses.x);
        yield return Play(settings.engine, settings.engineVolume);
        yield return Wait(settings.pauses.y);
        yield return Play(settings.doorOpens, settings.doorOpensVolume);
        yield return Wait(settings.pauses.z);
        yield return Play(settings.doorCloses, settings.doorClosesVolume);
        yield return Wait(Mathf.Max(AfterDoor, settings.black - time));

        for (float t = 0f; t < 1f; t += Step / settings.fade)
        {
            fade.Darken(1f - Mathf.SmoothStep(0f, 1f, t));
            if (t >= settings.controlAt) LetGo();
            yield return null;
        }
        fade.End();
        LetGo();
        if (CoopGame.HasOwnVoice) yield return Yawn(settings, player, view);

        // In game time, so the Escape menu stops it halfway.
        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                fade.Darken(1f); // also when the volume is changed in the Escape menu
                time += Step;
                yield return null;
            }
        }

        IEnumerator Play(AudioClip clip, float volume)
        {
            if (clip == null) yield break;
            loud = volume;
            car.clip = clip;
            SetVolume();
            car.Play();
            yield return Wait(clip.length);
        }

        void LetGo()
        {
            if (!view.LookLocked) return;
            view.LookLocked = false;
            player.ControlFactor = 1f;
        }
    }

    private static float Step => Mathf.Min(Time.deltaTime, 0.05f);

    private void Update()
    {
        if (car == null) return;
        SetVolume();
        if (Time.timeScale == 0f) car.Pause();
        else car.UnPause();
    }

    private void SetVolume()
    {
        float sliders = GameSettings.MasterVolume * GameSettings.EffectsVolume;
        car.volume = loud * LikeObjects * sliders * sliders;
    }

    private static IEnumerator Yawn(HikeStartSettings settings, PlayerMovement player, CameraController view)
    {
        PlayerThoughts thoughts = PlayerThoughts.Of(player);
        if (!thoughts.Play(RandomAudioUtility.PickRandomExcluding(PlayerVoice.Current.yawns, null), PlayerThoughts.Rank.Yawn, settings.yawnVolume, 1f, 0f)) yield break;
        yield return null;
        yield return null;

        // The head goes up a little and comes back. The player can look and walk as always.
        float nod = 0f;
        while (thoughts.IsYawning || nod > 0.001f)
        {
            float goal = thoughts.IsYawning ? Mathf.Sin(Mathf.PI * Mathf.Pow(thoughts.Progress, 0.8f)) : 0f;
            nod = Mathf.MoveTowards(Mathf.Lerp(nod, goal, 1f - Mathf.Exp(-6f * Time.deltaTime)), goal, 0.05f * Time.deltaTime);
            view.EffectAngles = new Vector3(-settings.yawnNod, 0f, settings.yawnNod * 0.35f) * nod;
            yield return null;
        }
        view.EffectAngles = Vector3.zero;
    }
}
