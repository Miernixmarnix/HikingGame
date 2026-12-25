using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A wooden button gets a coat of green paint and moves a little under the mouse. Also works while the
// game is paused. On pages that can be used with the keyboard, the chosen button is painted too.
public class HoverPaint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    [Tooltip("The layer of paint on the plank.")]
    public Graphic paint;
    public Graphic label;
    [Tooltip("Holds everything that moves.")]
    public RectTransform body;
    public Color labelColor = HixzStyle.Forest, paintedLabelColor = HixzStyle.Cream;
    public Vector2 shift = new Vector2(6f, 0f);

    private const float Seconds = 0.13f;

    private float amount;
    private bool over, down, chosen;

    private void OnEnable()
    {
        over = down = chosen = false;
        amount = 0f;
        Show();
    }

    public void OnPointerEnter(PointerEventData eventData) 
    {
        over = true;
        if (chosen || EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(null);
    }
    // A click selects a button as well, but then it should not stay painted.
    public void OnSelect(BaseEventData eventData) => chosen = !(eventData is PointerEventData);
    public void OnDeselect(BaseEventData eventData) => chosen = false;
    public void OnPointerExit(PointerEventData eventData) => over = false;
    public void OnPointerDown(PointerEventData eventData) => down = true;
    public void OnPointerUp(PointerEventData eventData) => down = false;

    private void Update()
    {
        amount = Mathf.MoveTowards(amount, over || chosen ? 1f : 0f, Time.unscaledDeltaTime / Seconds);
        Show();
    }

    private void Show()
    {
        float t = Mathf.SmoothStep(0f, 1f, amount);
        bool pressed = over && down;
        paint.color = HixzStyle.Fade(pressed ? HixzStyle.PaintPressed : HixzStyle.Paint, t);
        if (label != null) label.color = Color.Lerp(labelColor, paintedLabelColor, t);
        body.anchoredPosition = shift * t + (pressed ? Vector2.down * 2f : Vector2.zero);
    }
}
