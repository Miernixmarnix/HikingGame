using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A wooden button gets a coat of green paint and moves a little under the mouse. Also works while the
// game is paused.
public class HoverPaint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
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
    private bool over, down;

    private void OnEnable()
    {
        over = down = false;
        amount = 0f;
        Show();
    }

    public void OnPointerEnter(PointerEventData eventData) => over = true;
    public void OnPointerExit(PointerEventData eventData) => over = false;
    public void OnPointerDown(PointerEventData eventData) => down = true;
    public void OnPointerUp(PointerEventData eventData) => down = false;

    private void Update()
    {
        amount = Mathf.MoveTowards(amount, over ? 1f : 0f, Time.unscaledDeltaTime / Seconds);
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
