using System.Collections;
using UnityEngine;

// The first moments of a new hike: it is early, so the player yawns. Not when they continue, and not when they come back.
public class HikeStart : MonoBehaviour
{
    // The start menu sets it when a new hike begins.
    public static bool IsNew { get; set; }

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsNew = false;

    private IEnumerator Start()
    {
        bool isNew = IsNew;
        IsNew = false;
        PlayerVoice voice = PlayerVoice.Current;
        if (!isNew || voice == null || voice.yawns == null || voice.yawns.Length == 0) yield break;

        // Until the picture is there.
        ArrivalFade arrival = FindAnyObjectByType<ArrivalFade>();
        while (arrival != null && arrival.gameObject.activeSelf) yield return null;
        yield return new WaitForSeconds(Random.Range(voice.yawnAfter.x, voice.yawnAfter.y));

        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        CameraController view = FindAnyObjectByType<CameraController>();
        PlayerThoughts thoughts = PlayerThoughts.Of(player);
        if (player.IsSprinting || !thoughts.Play(RandomAudioUtility.PickRandomExcluding(voice.yawns, null), PlayerThoughts.Rank.Yawn, voice.yawnVolume, 1f, 0f)) yield break;
        yield return null;
        yield return null;

        // The head goes up a little and comes back. The player can look and walk as always.
        float nod = 0f;
        while (thoughts.IsYawning || nod > 0.001f)
        {
            if (player.IsSprinting) thoughts.Hush();
            float goal = thoughts.IsYawning ? Mathf.Sin(Mathf.PI * Mathf.Pow(thoughts.Progress, 0.8f)) : 0f;
            nod = Mathf.MoveTowards(Mathf.Lerp(nod, goal, 1f - Mathf.Exp(-6f * Time.deltaTime)), goal, 0.05f * Time.deltaTime);
            view.EffectAngles = new Vector3(-voice.yawnNod, 0f, voice.yawnNod * 0.35f) * nod;
            yield return null;
        }
        view.EffectAngles = Vector3.zero;
    }
}
