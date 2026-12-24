using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A soft green glow behind a button, slider or switch that comes up under the mouse. Also works while
// the game is paused.
public class HoverGlow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Graphic glow;
    [Range(0f, 1f)] public float rest = 0f, hover = 0.45f;

    private const float Speed = 9f;

    private Selectable control;
    private float strength;
    private bool over;

    private void Awake() => control = GetComponent<Selectable>();

    private void OnEnable()
    {
        over = false;
        strength = rest;
        Show();
    }

    public void OnPointerEnter(PointerEventData eventData) => over = true;
    public void OnPointerExit(PointerEventData eventData) => over = false;

    private void Update()
    {
        float target = control != null && !control.IsInteractable() ? 0f : over ? hover : rest;
        if (Mathf.Approximately(strength, target)) return;
        strength = Mathf.Lerp(strength, target, 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime));
        if (Mathf.Abs(strength - target) < 0.004f) strength = target;
        Show();
    }

    private void Show() => glow.color = HixzStyle.Fade(glow.color, strength);
}
