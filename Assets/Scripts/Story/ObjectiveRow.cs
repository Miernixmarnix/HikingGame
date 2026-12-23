using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// One line of the objectives list: a small wooden board with a box to tick. See Objectives.
public class ObjectiveRow : MonoBehaviour
{
    public Text label;
    public Image box, tick, line;   // line = drawn through the text when it is done
    public CanvasGroup group;
    public float spacing = 62f;

    private static readonly Color DoneText = new Color(0.78f, 0.86f, 0.76f, 1f);
    private const float SlideIn = 46f;

    private RectTransform rect;
    private Vector2 home;
    private float place, target;     // which line of the list, moving smoothly
    private float slide = 1f;        // 1 = still to the right and invisible
    private float bump;              // the little jump when it is ticked, from 1 to 0

    private void Awake()
    {
        rect = (RectTransform)transform;
        home = rect.anchoredPosition;
        tick.enabled = line.enabled = false;
        group.alpha = 0f;
    }

    public void Appear(string text, int index)
    {
        label.text = text;
        place = target = index;
        rect.sizeDelta = new Vector2(label.preferredWidth + label.rectTransform.offsetMin.x + 22f, rect.sizeDelta.y);
        StartCoroutine(Slide(0f, 0.45f));
    }

    public void MoveTo(int index) => target = index;

    public void Tick() => StartCoroutine(TickOff());

    public Coroutine Disappear() => StartCoroutine(Slide(1f, 0.5f));

    private IEnumerator TickOff()
    {
        tick.enabled = line.enabled = true;
        Color normal = label.color, boxNormal = box.color;
        float width = label.preferredWidth;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            // The tick pops in a bit too large and settles.
            float pop = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
            tick.rectTransform.localScale = Vector3.one * (t < 0.02f ? 0f : pop * 1.02f);
            tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 25f * (1f - t) * (1f - t));
            box.color = Color.Lerp(Color.white, boxNormal, t);
            bump = Mathf.Sin(t * Mathf.PI);
            float strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, t));
            line.rectTransform.sizeDelta = new Vector2(width * strike, line.rectTransform.sizeDelta.y);
            label.color = Color.Lerp(normal, DoneText, strike);
            yield return null;
        }
        tick.rectTransform.localScale = Vector3.one;
        tick.rectTransform.localRotation = Quaternion.identity;
        line.rectTransform.sizeDelta = new Vector2(width, line.rectTransform.sizeDelta.y);
        box.color = boxNormal;
        bump = 0f;
    }

    private IEnumerator Slide(float end, float seconds)
    {
        float start = slide;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            slide = Mathf.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        slide = end;
        LateUpdate();
    }

    private void LateUpdate()
    {
        place = Mathf.Lerp(place, target, 1f - Mathf.Exp(-9f * Time.deltaTime));
        rect.anchoredPosition = home + new Vector2(SlideIn * slide, -spacing * place);
        rect.localScale = Vector3.one * (1f + 0.05f * bump);
        group.alpha = 1f - slide;
    }
}
