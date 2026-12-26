using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The HIXZ logo hiker in the start menu and the Escape menu: the same 3D figure as the player, in the same color. His
// arms turn at the shoulder and the elbow: with every angle at 0 he stands exactly like the logo. While Pointing is on, he
// points at the cursor, or at the line that was chosen with the keyboard. His arms are weights on springs.
// Works for the figure on the hill as well as for the one on the screen (see PauseHiker). The flat parts that the setup tools
// make only hold his place and his joints; the figure takes their place when a menu opens.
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

    // From the shoulder to the elbow and from there to the fingertip, as in the logo.
    private static readonly Vector2 LeftUpper = new Vector2(-112f, -152f), LeftFore = new Vector2(209f, -74f);
    private static readonly Vector2 RightUpper = new Vector2(122f, 86f), RightFore = new Vector2(-190f, 139f);
    private const float LeftStraight = -105f, RightStraight = -107.5f;    // the elbow of an arm that points
    private const float HangingShoulder = -120f, HangingElbow = -106f;    // the right arm beside him
    private const float UpperLength = 185f, ForeLength = 250f;            // when an arm is stretched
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
    private HixzFigure figure;
    private float pleased = 99f; // seconds since he got another color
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
        withLeft = true;
        direction = 150f;
        byKeys = false;
        aim = mouseWas = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        chosen = null;
        pleased = 99f;
        Show();
    }

    // The figure that he is. Its feet are where the flat one has them.
    public void Become(HixzFigure what)
    {
        figure = what;
        figure.SetColor(PlayerSettings.Chosen);
        Show();
    }

    private void OnEnable() => PlayerSettings.ColorChanged += Recolor;
    private void OnDisable() => PlayerSettings.ColorChanged -= Recolor;

    // Another color: he hops and has a look at himself.
    private void Recolor()
    {
        if (figure == null) return;
        figure.SetColor(PlayerSettings.Chosen);
        pleased = 0f;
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
        pleased += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        Move(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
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
                rightGoal = Mathf.DeltaAngle(Drawn(RightUpper, RightFore, RightStraight), direction);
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
        Vector2 tip = upper.normalized * UpperLength + (Vector2)(Quaternion.Euler(0f, 0f, elbow) * fore.normalized) * ForeLength;
        return Mathf.Repeat(Mathf.Atan2(tip.y, tip.x) * Mathf.Rad2Deg, 360f);
    }

    private void Show()
    {
        Turn(leftShoulder, leftA.place);
        Turn(leftElbow, leftB.place);
        Turn(rightShoulder, rightA.place);
        Turn(rightElbow, rightB.place);
        Turn(transform, body.place);
        if (figure != null) Pose();
    }

    // ---- The figure ----

    private const float HopAt = 0.1f, HopSeconds = 0.34f, HopHigh = 0.15f;
    private bool posed;

    private void Pose()
    {
        // Nothing to do while he stands still like the logo.
        bool still = pleased > 2f && leftA.place == 0f && leftB.place == 0f && rightA.place == 0f && rightB.place == 0f;
        if (still && posed) return;
        posed = still;

        float hop = (pleased - HopAt) / HopSeconds, up = hop > 0f && hop < 1f ? 4f * hop * (1f - hop) * HopHigh : 0f;
        float Bump(float middle, float wide) => Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(pleased - middle) / wide);
        figure.PoseLikeLogo(0, up, 0.045f * Bump(HopAt - 0.02f, 0.1f) + 0.06f * Bump(HopAt + HopSeconds + 0.06f, 0.16f));

        // In front of us his right arm is on the left side of the picture. An arm that is stretched is no longer towards us.
        Arm(1, true, leftA.place, leftB.place, LeftStraight);
        Arm(0, false, rightA.place, rightB.place, RightStraight);

        float look = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.65f, pleased)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.75f, 1.35f, pleased));
        float side = Mathf.Sin((pleased - 0.5f) * 5.5f);
        figure.head.localRotation *= Quaternion.Euler(34f * look, 16f * side * look, 0f);
        figure.Follow(true, true);
    }

    private void Arm(int side, bool onHip, float shoulder, float elbow, float straight)
    {
        HixzFigure.Logo(0, onHip, out Vector3 bend, out Vector3 end, out Vector3 tip);
        Vector3 from = figure.size.shoulderWide * (side * 2 - 1) * Vector3.right + Vector3.up * (figure.size.hipHigh + figure.size.spine + figure.size.shoulderHigh);
        float flat = Mathf.Clamp01(elbow / straight);
        // Seen from the front, a turn to the left in the picture is a turn to the right for him.
        Vector3 Way(Vector3 way, float turn, float less) { way.z *= 1f - less; return figure.transform.TransformVector(Quaternion.Euler(0f, 0f, -turn) * way); }
        Vector3 hand = Vector3.Slerp((tip - end).normalized, (tip - bend).normalized, flat), fore = Vector3.Slerp((end - bend).normalized, (tip - bend).normalized, flat);
        figure.arms[side].rotation = HixzFigure.PointDown(Way(bend - from, shoulder, flat), figure.transform.forward);
        figure.forearms[side].rotation = HixzFigure.PointDown(Way(fore, shoulder + elbow, flat), figure.transform.forward);
        figure.hands[side].rotation = HixzFigure.PointDown(Way(hand, shoulder + elbow, flat), figure.transform.forward);
    }

    // How far the middle of the figure is to the right of the place between his feet, as a part of his height.
    public const float Beside = 37.4f / 998f;

    // Untouched when nothing moves, because the screen would be drawn anew for it.
    private static void Turn(Transform joint, float angle)
    {
        Quaternion turn = Quaternion.Euler(0f, 0f, angle);
        if (joint.localRotation != turn) joint.localRotation = turn;
    }
}
