using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Opens a scene from black, picture and sound together. The start menu ends in black before it opens the
// parking lot, so a new hike begins here.
public class ArrivalFade : MonoBehaviour
{
    [Tooltip("Seconds until everything is visible.")]
    public float seconds = 1.6f;
    public Image black;

    private IEnumerator Start()
    {
        AudioListener.pause = false;
        float volume = GameSettings.MasterVolume * GameSettings.MasterVolume;
        Show(0f, volume);
        yield return null; // the first frames of a scene are slow
        yield return null;
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds)
        {
            Show(Mathf.SmoothStep(0f, 1f, t), GameSettings.MasterVolume * GameSettings.MasterVolume);
            yield return null;
        }
        GameSettings.ApplyVolume();
        gameObject.SetActive(false);
    }

    private void Awake() => black.color = Color.black;

    private void Show(float amount, float volume)
    {
        black.color = new Color(0f, 0f, 0f, 1f - amount);
        AudioListener.volume = volume * amount;
    }
}
