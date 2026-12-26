using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Opens a scene from black, picture and sound together. The start menu ends in black before it opens the
// parking lot, so a new hike begins here.
public class ArrivalFade : MonoBehaviour
{
    [Tooltip("Seconds until everything is visible.")]
    public float seconds = 1.6f;
    [Tooltip("The same for someone who comes out of the bushes.")]
    public float secondsThroughBushes = 0.55f;
    public Image black;

    private IEnumerator Start()
    {
        AudioListener.pause = false;
        float volume = GameSettings.MasterVolume * GameSettings.MasterVolume;
        Show(0f, volume);
        yield return null; // the first frames of a scene are slow
        yield return null;
        float needed = BushPassage.JustPassed ? secondsThroughBushes : seconds;
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / needed)
        {
            Show(Mathf.SmoothStep(0f, 1f, t), GameSettings.MasterVolume * GameSettings.MasterVolume);
            yield return null;
        }
        GameSettings.ApplyVolume();
        gameObject.SetActive(false);
    }

    // The other way round, for BushPassage: 0 = the game, 1 = black and silent.
    public void Darken(float amount)
    {
        StopAllCoroutines();
        gameObject.SetActive(true);
        Show(1f - amount, GameSettings.MasterVolume * GameSettings.MasterVolume);
    }

    private void Awake() => black.color = Color.black;

    private void Show(float amount, float volume)
    {
        black.color = new Color(0f, 0f, 0f, 1f - amount);
        AudioListener.volume = volume * amount;
    }
}
