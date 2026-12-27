using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The HIXZ logo hiker in the start menu and the Escape menu. He is made of a body and two arms that turn at the
// shoulder and the elbow: with every angle at 0 he is exactly the figure of the logo. While Pointing is on, he
// points at the cursor, or at the line that was chosen with the keyboard. His arms are weights on springs.
// Works for the figure on the hill as well as for the flat one on the screen (see PauseHiker).
[DefaultExecutionOrder(110)] // after MenuStage has placed the camera
public class MenuHiker : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("How quickly his arm follows the cursor.")]
    [Range(4f, 25f)] public float speed = 13f;
    [Tooltip("0 = the arm stops dead, higher = it swings a little too far and settles.")]
    [Range(0f, 0.8f)] public float bounce = 0.36f;
    [Tooltip("How far the forearm stays behind in a fast swing, so the elbow bends.")]
    [Range(0f, 1f)] public float weight = 0.65f;
    [Tooltip("Degrees that the elbow bends for a little poke when a line is chosen. A click pokes twice as hard.")]
    [Range(0f, 30f)] public float poke = 11f;
    [Tooltip("Degrees that he leans towards what he points at.")]
    [Range(0f, 5f)] public float lean = 1.6f;

    [Header("Parts")]
    public Transform leftShoulder;
    public Transform leftElbow, rightShoulder, rightElbow;
    [Tooltip("How high he is, in his own units.")]
    public float height = 1.85f;

    // Off = the pose of the logo.
    public bool Pointing { get; set; }
    // Off = he keeps pointing at the same place.
    public bool Following { get; set; } = true;

    // From the shoulder to the elbow and from there to the fingertip, as drawn in the logo.
    private static readonly Vector2 LeftUpper = new Vector2(-48f, -61f), LeftFore = new Vector2(85f, -38f);
    private static readonly Vector2 RightUpper = new Vector2(60f, 26f), RightFore = new Vector2(-115f, 69f);
    private const float LeftStraight = -102f, RightStraight = -124.3f;    // the elbow of an arm that points
    private const float HangingShoulder = -109f, HangingElbow = -122f;    // the right arm beside him
    private const float LeftHighest = 100f, LeftLowest = 235f, RightHighest = 75f, RightLowest = -55f; // 0 = right, 90 = up
    private const float SwapMargin = 0.13f, TooClose = 0.12f;             // of his height
    private const float Step = 0.004f;

    private struct Spring
    {
        public float place, speed;

        // Returns how much it speeds up.
        public float Move(float target, float quick, float damping, float push, float seconds)
        {
            float force = ((target - place) * quick - 2f * damping * speed) * quick + push;
            speed += force * seconds;
            place += speed * seconds;
            return force;
        }

        public bool Rests(float target) => Mathf.Abs(target - place) < 0.02f && Mathf.Abs(speed) < 0.1f;
        public void Rest(float target) { place = target; speed = 0f; }
    }

    private Spring leftA, leftB, rightA, rightB, body;
    private Transform leftHand, rightHand;
    private float leftGrown, rightGrown; // 0 = the hand of the logo, 1 = the finger
    private const float GrowTime = 0.14f;
    private Camera view;
    private bool withLeft, byKeys;
    private float direction;
    private Vector2 aim, mouseWas;
    private GameObject chosen;
    private RectTransform chosenPart;

    // 'camera' is null for a figure on the screen itself.
    public void Begin(Camera camera)
    {
        view = camera;
        Pointing = false;
        Following = true;
        leftA = leftB = rightA = rightB = body = default;
        leftGrown = rightGrown = 0f;
        GiveHands();
        withLeft = true;
        direction = 150f;
        byKeys = false;
        aim = mouseWas = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        chosen = null;
        Show();
    }

    public void SetColor(Color color)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(block);
    }

    // A push that makes the elbow bend and shoot back. The shoulder gives way, so the finger stays on its line.
    public void Poke(float degrees)
    {
        float push = degrees * speed * 2f * (withLeft ? -1f : 1f);
        if (withLeft) { leftB.speed += push; leftA.speed -= push * 0.55f; }
        else { rightB.speed += push; rightA.speed -= push * 0.55f; }
        body.speed += (withLeft ? 1f : -1f) * degrees * 0.5f;
    }

    private void LateUpdate()
    {
        FindAim();
        if (Pointing) Turn();
        Move(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        Grow(leftHand, ref leftGrown, Pointing && withLeft);
        Grow(rightHand, ref rightGrown, Pointing && !withLeft);
    }

    // ---- The finger ----

    // Hangs a fist with one long finger on both forearms. It is not in the scenes, because he only has it while he points.
    private void GiveHands()
    {
        PointingHands hands = leftHand == null ? Resources.Load<PointingHands>(PointingHands.File) : null;
        if (hands != null)
        {
            leftHand = Make(hands.left, leftElbow);
            rightHand = Make(hands.right, rightElbow);
        }
        if (leftHand != null) leftHand.localScale = rightHand.localScale = Vector3.zero;
    }

    private Transform Make(PointingHands.Hand hand, Transform forearm)
    {
        GameObject made = new GameObject("Hand") { layer = forearm.gameObject.layer };
        if (forearm.TryGetComponent(out Image arm))
        {
            Image picture = made.AddComponent<Image>();
            (picture.sprite, picture.material, picture.raycastTarget) = (hand.picture, arm.material, false);
            RectTransform rect = picture.rectTransform;
            rect.SetParent(forearm, false);
            rect.anchorMin = rect.anchorMax = ((RectTransform)forearm).pivot;
            rect.pivot = hand.pivot;
            rect.sizeDelta = hand.size;
            rect.anchoredPosition = hand.wrist * height;
            return rect;
        }
        Renderer like = forearm.GetComponent<Renderer>(), shown = made.AddComponent<MeshRenderer>();
        made.AddComponent<MeshFilter>().sharedMesh = hand.mesh;
        (shown.sharedMaterial, shown.shadowCastingMode, shown.receiveShadows) = (like.sharedMaterial, like.shadowCastingMode, like.receiveShadows);
        MaterialPropertyBlock color = new MaterialPropertyBlock();
        like.GetPropertyBlock(color);
        shown.SetPropertyBlock(color);
        made.transform.SetParent(forearm, false);
        made.transform.localPosition = hand.wrist * height;
        return made.transform;
    }

    // It grows out of the wrist while the arm swings up, and is gone before the arm is back in the pose of the logo.
    private static void Grow(Transform hand, ref float grown, bool points)
    {
        if (hand == null) return;
        grown = Mathf.MoveTowards(grown, points ? 1f : 0f, Time.unscaledDeltaTime / GrowTime);
        Vector3 size = Vector3.one * Mathf.SmoothStep(0f, 1f, grown);
        if (hand.localScale != size) hand.localScale = size;
        if (hand.TryGetComponent(out Image picture)) picture.color = hand.parent.GetComponent<Image>().color;
    }

    // ---- Where to ----

    private void FindAim()
    {
        Mouse mouse = Mouse.current;
        Keyboard keys = Keyboard.current;
        Vector2 at = mouse != null ? mouse.position.ReadValue() : aim;
        if (keys != null && !KeyRow.IsListening && UsesKeys(keys)) { byKeys = true; mouseWas = at; }
        else if (byKeys && (at - mouseWas).sqrMagnitude > 9f) byKeys = false;

        EventSystem events = EventSystem.current;
        GameObject now = events != null ? events.currentSelectedGameObject : null;
        if (now != chosen)
        {
            chosen = now;
            chosenPart = PartOf(now);
            if (now != null && Pointing && Following) Poke(poke);
        }
        else if (now != null && Pointing && Following && mouse != null && mouse.leftButton.wasPressedThisFrame) Poke(poke * 2f);

        if (!Following) return;
        if (!byKeys) aim = at;
        else if (chosenPart != null) aim = chosenPart.TransformPoint(chosenPart.rect.center);
    }

    private static bool UsesKeys(Keyboard keys) =>
        keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame ||
        keys.wKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame;

    // The handle of a slider or a switch, or else the whole line.
    private static RectTransform PartOf(GameObject line)
    {
        if (line == null) return null;
        if (line.TryGetComponent(out Slider slider)) return slider.handleRect;
        if (line.TryGetComponent(out ToggleSwitch toggle)) return (RectTransform)toggle.knob.transform;
        return line.transform as RectTransform;
    }

    // Chooses the arm and the direction, from where the cursor is in the flat world of the figure.
    private void Turn()
    {
        Vector2 at;
        if (view == null) at = transform.InverseTransformPoint(aim);
        else
        {
            Ray ray = view.ScreenPointToRay(aim);
            Plane plane = new Plane(transform.forward, transform.position);
            if (!plane.Raycast(ray, out float distance)) return;
            at = transform.InverseTransformPoint(ray.GetPoint(distance));
        }

        if (withLeft ? at.x > SwapMargin * height : at.x < -SwapMargin * height)
        {
            withLeft = !withLeft;
            body.speed += withLeft ? 14f : -14f;
        }
        Vector2 way = at - (Vector2)(withLeft ? leftShoulder : rightShoulder).localPosition;
        if (way.magnitude < TooClose * height) return; // nobody can point at his own chest

        // Never behind his back, and within what looks natural.
        float side = 0.02f * height;
        if (withLeft) direction = Mathf.Clamp(180f + Mathf.Atan2(-way.y, -Mathf.Min(way.x, -side)) * Mathf.Rad2Deg, LeftHighest, LeftLowest);
        else direction = Mathf.Clamp(Mathf.Atan2(way.y, Mathf.Max(way.x, side)) * Mathf.Rad2Deg, RightLowest, RightHighest);
    }

    // ---- Movement ----

    private void Move(float seconds)
    {
        float leftGoal = 0f, leftBend = 0f, rightGoal = 0f, rightBend = 0f, leanGoal = 0f;
        if (Pointing)
        {
            if (withLeft)
            {
                leftGoal = direction - Drawn(LeftUpper, LeftFore, LeftStraight);
                leftBend = LeftStraight;
                rightGoal = HangingShoulder;
                rightBend = HangingElbow;
            }
            else
            {
                rightGoal = direction - Drawn(RightUpper, RightFore, RightStraight);
                rightBend = RightStraight;
            }
            leanGoal = withLeft ? lean : -lean;
        }
        if (leftA.Rests(leftGoal) && leftB.Rests(leftBend) && rightA.Rests(rightGoal) && rightB.Rests(rightBend) && body.Rests(leanGoal))
        {
            leftA.Rest(leftGoal); leftB.Rest(leftBend); rightA.Rest(rightGoal); rightB.Rest(rightBend); body.Rest(leanGoal);
        }
        else
        {
            // Small steps, so it feels the same at every frame rate.
            float loose = 1f - bounce;
            for (float rest = seconds; rest > 0f; rest -= Step)
            {
                float step = Mathf.Min(rest, Step);
                Swing(ref leftA, ref leftB, leftGoal, leftBend, Pointing && withLeft ? loose : 0.9f, step);
                Swing(ref rightA, ref rightB, rightGoal, rightBend, Pointing && !withLeft ? loose : 0.9f, step);
                body.Move(leanGoal, speed * 0.6f, 0.55f, 0f, step);
            }
        }
        Show();
    }

    // The forearm has weight too: it stays behind when the upper arm speeds up.
    private void Swing(ref Spring shoulder, ref Spring elbow, float goal, float bend, float damping, float seconds)
    {
        float force = shoulder.Move(goal, speed, damping, 0f, seconds);
        elbow.Move(bend, speed * 1.15f, Mathf.Max(damping, 0.6f), -weight * force, seconds);
    }

    // The direction from the shoulder to the fingertip when only the elbow is turned. From 0 to 360.
    private static float Drawn(Vector2 upper, Vector2 fore, float elbow)
    {
        Vector2 tip = upper + (Vector2)(Quaternion.Euler(0f, 0f, elbow) * fore);
        return Mathf.Repeat(Mathf.Atan2(tip.y, tip.x) * Mathf.Rad2Deg, 360f);
    }

    private void Show()
    {
        Turn(leftShoulder, leftA.place);
        Turn(leftElbow, leftB.place);
        Turn(rightShoulder, rightA.place);
        Turn(rightElbow, rightB.place);
        Turn(transform, body.place);
    }

    // Untouched when nothing moves, because the screen would be drawn anew for it.
    private static void Turn(Transform joint, float angle)
    {
        Quaternion turn = Quaternion.Euler(0f, 0f, angle);
        if (joint.localRotation != turn) joint.localRotation = turn;
    }
}
