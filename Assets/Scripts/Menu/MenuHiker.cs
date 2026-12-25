using UnityEngine;

// The HIXZ logo hiker in the start menu. He is made of a body and two arms that turn at the shoulder and the
// elbow: with every angle at 0 he is exactly the figure of the logo. MenuStage tells him when to point.
public class MenuHiker : MonoBehaviour
{
    [Header("Pointing, in degrees (x = shoulder, y = elbow, minus is clockwise)")]
    [Tooltip("The arm that points at the text in the sky.")]
    public Vector2 pointingArm = new Vector2(-82f, -102f);
    [Tooltip("The arm that hangs beside him.")]
    public Vector2 hangingArm = new Vector2(-109f, -122f);

    [Header("Movement")]
    [Tooltip("How quickly the arms swing.")]
    [Range(3f, 20f)] public float quickness = 7.5f;
    [Tooltip("1 = the arms stop dead, lower = they swing a little too far and settle.")]
    [Range(0.4f, 1f)] public float damping = 0.7f;
    [Tooltip("Seconds that the hanging arm starts later.")]
    [Range(0f, 0.5f)] public float delay = 0.1f;

    [Header("Parts")]
    public Transform leftShoulder;
    public Transform leftElbow, rightShoulder, rightElbow;

    private Swing left, right;
    private float sinceChange;
    private bool pointing;

    // From 0 (the logo) to 1 (pointing), like a weight on a spring. It can turn around at any moment.
    private struct Swing
    {
        public float place, speed;

        public void Move(float target, float quickness, float damping, float seconds)
        {
            speed += ((target - place) * quickness - 2f * damping * speed) * quickness * seconds;
            place += speed * seconds;
        }
    }

    public bool Pointing
    {
        get => pointing;
        set
        {
            if (pointing == value) return;
            pointing = value;
            sinceChange = 0f;
        }
    }

    public void Begin(Color color)
    {
        pointing = false;
        left = right = default;
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(block);
        Show();
    }

    private void Update()
    {
        sinceChange += Time.deltaTime;
        float rest = Mathf.Min(Time.deltaTime, 0.1f), target = pointing ? 1f : 0f;
        for (; rest > 0f; rest -= 0.005f)
        {
            float step = Mathf.Min(rest, 0.005f);
            left.Move(target, quickness, damping, step);
            right.Move(sinceChange < delay ? 1f - target : target, quickness, (damping + 1f) * 0.5f, step); // or it would swing through his body
        }
        Show();
    }

    private void Show()
    {
        Turn(leftShoulder, pointingArm.x * left.place);
        Turn(leftElbow, pointingArm.y * left.place);
        Turn(rightShoulder, hangingArm.x * right.place);
        Turn(rightElbow, hangingArm.y * right.place);
    }

    private static void Turn(Transform joint, float angle) => joint.localRotation = Quaternion.Euler(0f, 0f, angle);
}
