using UnityEngine;
using UnityEngine.UI;

// A short line near the top of the screen, like "Your friend is here.": plain white text that fades in and out by itself.
public class CoopNote : MonoBehaviour
{
    private const float FadeIn = 0.45f, FadeOut = 0.8f, Stays = 4f, FromTop = 96f, AboveChoices = 105f;

    private static CoopNote shown;
    private CanvasGroup group;
    private float time;

    public static void Show(string line)
    {
        if (shown != null) Destroy(shown.gameObject);
        InteractionUI like = FindAnyObjectByType<InteractionUI>(FindObjectsInactive.Include);
        shown = new GameObject("Coop Note").AddComponent<CoopNote>();
        DontDestroyOnLoad(shown.gameObject);
        shown.group = PlayerThoughts.MakeCanvas(shown.transform);
        Text text = PlayerThoughts.MakeText(shown.group.transform, like, 1f);
        text.text = line;
        text.alignment = TextAnchor.UpperCenter;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -FromTop);
        rect.sizeDelta = new Vector2(1000f, 60f);
        if (!WinScene.IsShown) return;
        // YOU WON is there: just above the two choices.
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, AboveChoices);
        shown.group.GetComponent<Canvas>().sortingOrder = 22;
    }

    private void Update()
    {
        time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        group.alpha = Mathf.Min(time / FadeIn, (Stays + FadeIn + FadeOut - time) / FadeOut);
        if (time > Stays + FadeIn + FadeOut) Destroy(gameObject);
    }
}
