using UnityEngine;
using UnityEngine.UI;

// Makes a Toggle look like a switch: the knob slides over and the track turns green.
[RequireComponent(typeof(Toggle))]
public class ToggleSwitch : MonoBehaviour
{
    public Image track;
    public RectTransform knob;
    public Color offColor = HixzStyle.DeepGreen, onColor = HixzStyle.TrailGreen;

    private const float Seconds = 0.14f;

    private Toggle toggle;
    private float place;

    private void Awake() => toggle = GetComponent<Toggle>();

    // Whatever page this is on sets the value while it opens, so start there without sliding.
    private void Start() => Show(toggle.isOn ? 1f : 0f);
    private void OnDisable() => place = -1f;

    private void LateUpdate()
    {
        float target = toggle.isOn ? 1f : 0f;
        if (place != target) Show(place < 0f ? target : Mathf.MoveTowards(place, target, Time.unscaledDeltaTime / Seconds));
    }

    private void Show(float value)
    {
        place = value;
        float t = Mathf.SmoothStep(0f, 1f, value);
        track.color = Color.Lerp(offColor, onColor, t);
        float side = (track.rectTransform.rect.width - track.rectTransform.rect.height) * 0.5f;
        knob.anchoredPosition = new Vector2(Mathf.Lerp(-side, side, t), 0f);
    }
}
