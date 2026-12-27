using UnityEngine;

// One look of the player: the joints that PlayerBody moves, and how long his legs and arms are.
// HixzFigure is the smooth figure of the logo, LowPolyHiker the hiker with clothes. Both walk the same way.
public abstract class PlayerFigure : MonoBehaviour
{
    [System.Serializable]
    public class Measures
    {
        [Tooltip("In meters. The hips above the ground, the back above the hips, and so on.")]
        public float hipHigh = 0.86f, hipWide = 0.078f, thigh = 0.4f, shin = 0.39f, ankle = 0.07f;
        public float spine = 0.1f, neckHigh = 0.45f, shoulderHigh = 0.375f, shoulderWide = 0.163f, upperArm = 0.29f, forearm = 0.25f, hand = 0.1f;
        [Tooltip("From the ankle to the ball of the foot and to the heel.")]
        public float ball = 0.11f, heel = 0.06f;
        [Tooltip("Half as wide as a leg at the top, at the ankle, and as a foot, and how much air there always is between the legs.")]
        public float thighWide = 0.074f, ankleWide = 0.051f, footWide = 0.047f, legGap = 0.02f;
        [Tooltip("Half as wide and half as deep as the body, and half as thick as an arm.")]
        public float bodyWide = 0.155f, bodyDeep = 0.105f, armWide = 0.036f;
        [Tooltip("Half as wide as his steps are apart, standing still and in a run.")]
        public float stepsApart = 0.1f, stepsApartRunning = 0.08f;
        [Tooltip("Where the backpack hangs on his back, and the hair on his head.")]
        public Vector2 pack = new Vector2(-0.06f, -0.21f);
        public float hairHigh = 0.13f;
    }

    public Measures size = new Measures();

    [Header("Joints")]
    public Transform hips;
    public Transform chest, head, hair, pack;
    [Tooltip("Left, right.")]
    public Transform[] thighs, shins, feet, arms, forearms, hands;

    // How the end of each arm closes around something: the direction is the axis it goes around, and the length how far in radians.
    [System.NonSerialized] public readonly Vector3[] curl = new Vector3[2];

    public abstract void SetColor(PlayerSettings.FigureColor color);

    // After the joints have moved. The arms that aren't shown are still in the shadow.
    public abstract void Follow(bool showLeftArm, bool showRightArm);
}
