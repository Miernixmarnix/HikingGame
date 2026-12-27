using UnityEngine;

// The figure of the HIXZ logo in 3D: one smooth skin in one color. His arms and legs are soft tubes. They follow a row of
// small bones that go round every bend in an arc, so nothing gets thin or folds when he bends his elbows and knees.
// Trailhead > Build HIXZ Figure makes the skin and the prefab in Assets/Prefabs/Player/HIXZ Figure.
[ExecuteAlways]
public class HixzFigure : PlayerFigure
{
    // The logo is 998 high and he is 1.7 meters, so this is one unit of the logo.
    public const float Unit = 1.7f / 998f;

    // Where the small bones are, in units from the shoulder or from the hip along the straight limb.
    public static readonly float[] ArmBones = { -30f, -8f, 14f, 36f, 58f, 102f, 152f, 168.5f, 185f, 201.5f, 218f, 276f, 324f, 344f, 364f };
    public static readonly float[] LegBones = { -40f, -15f, 10f, 35f, 60f, 105f, 147f, 174.5f, 202f, 229.5f, 257f, 320f, 376f, 390f, 404f };
    private const float ArmRootEnd = 58f, ArmRootBegin = -30f, LegRootEnd = 60f, LegRootBegin = -40f;
    private const float ElbowArc = 33f, KneeArc = 55f, WristArc = 20f, AnkleArc = 14f;
    private const float ShoulderLift = 54f, ShoulderDrop = 14.5f;     // how far a shoulder comes up along with a raised arm, and down with a hanging one
    private const float HangIn = 14f, HangDown = 9f;
    private const float LiftFrom = -52f, LiftUntil = 125f, ElbowPoint = 27f;

    // How the limbs point in the skin as it was made.
    public static Vector3 ArmRest(int i) => new Vector3(i == 0 ? -0.82f : 0.82f, -0.57f, 0f).normalized;
    public static Vector3 LegRest(int i) => new Vector3(i == 0 ? -0.07f : 0.07f, -1f, 0f).normalized;
    // The body, the neck, the head and the hair come first, and then the arms and the legs.
    public const int Hips = 0, Back = 1, Chest = 2, Neck = 3, Head = 4, Hair = 5, Limbs = 6;
    public static int Bone(bool leg, int i, int k) => Limbs + (leg ? 2 : 0) * ArmBones.Length + i * (leg ? LegBones.Length : ArmBones.Length) + k;
    public static int BoneCount => Limbs + 2 * ArmBones.Length + 2 * LegBones.Length;

    [Header("Skin")]
    public Transform[] bones;
    [Tooltip("What the player sees of himself: the same bones, but his head and an arm that would be in the way are folded in.")]
    public Transform[] ownBones;
    public SkinnedMeshRenderer whole, own;

    [Tooltip("On = seen by the player from his own eyes. Off = seen from outside, like in the menus.")]
    public bool fromInside = true;

    // While the skin is fitted to the bones.
    public static bool BeingMade { get; set; }

    private MaterialPropertyBlock look;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Edge = Shader.PropertyToID("_Edge");

    public override void SetColor(PlayerSettings.FigureColor color)
    {
        look ??= new MaterialPropertyBlock();
        look.SetColor(BaseColor, color.color);
        look.SetFloat(Edge, color.edge);
        whole.SetPropertyBlock(look);
        own.SetPropertyBlock(look);
    }

    public void SeenFrom(bool inside)
    {
        fromInside = inside;
        own.enabled = inside;
        whole.shadowCastingMode = inside ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
    }

    public override void Follow(bool showLeftArm, bool showRightArm)
    {
        Matrix4x4 toMe = transform.worldToLocalMatrix;
        Quaternion turnToMe = Quaternion.Inverse(transform.rotation);
        Vector3 At(Transform joint) => toMe.MultiplyPoint3x4(joint.position);
        Quaternion Turn(Transform joint) => turnToMe * joint.rotation;

        Quaternion hipTurn = Turn(hips), chestTurn = Turn(chest), headTurn = Turn(head);
        Vector3 chestAt = At(chest), headAt = At(head);
        Put(Hips, At(hips), hipTurn);
        Put(Back, chestAt, Quaternion.Slerp(hipTurn, chestTurn, 0.5f));
        Put(Chest, chestAt, chestTurn);
        bones[Chest].localScale = chest.localScale;
        Put(Neck, headAt, Quaternion.Slerp(chestTurn, headTurn, 0.5f));
        Put(Head, headAt, headTurn);
        Put(Hair, At(hair), Turn(hair));

        for (int i = 0; i < 2; i++)
        {
            Vector3 shoulder = At(arms[i]), elbow = At(forearms[i]), wrist = At(hands[i]);
            Vector3 upper = (elbow - shoulder).normalized;
            // A shoulder comes up when the arm is raised.
            float raised = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.15f, 0.35f, Vector3.Dot(upper, chestTurn * Vector3.up)));
            // A hanging arm lets it slope softly from the neck.
            float hangs = BeingMade ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.83f, 0.98f, Vector3.Dot(upper, chestTurn * Vector3.down)));
            Vector3 lift = BeingMade ? Vector3.zero : chestTurn * new Vector3((i == 0 ? 1f : -1f) * HangIn * hangs, raised * (ShoulderLift + ShoulderDrop) - ShoulderDrop - HangDown * hangs, 0f) * Unit;
            Limb(false, i, ArmBones, shoulder, elbow, wrist, Turn(hands[i]) * Vector3.down, chestTurn, ArmRest(i),
                ArmRootBegin, ArmRootEnd, size.upperArm / Unit, size.forearm / Unit, ElbowArc, WristArc, lift, null, turnToMe * curl[i]);
            Limb(true, i, LegBones, At(thighs[i]), At(shins[i]), At(feet[i]), Vector3.down, hipTurn, LegRest(i),
                LegRootBegin, LegRootEnd, size.thigh / Unit, size.shin / Unit, KneeArc, AnkleArc, Vector3.zero, Turn(feet[i]), Vector3.zero);
        }

        if (!fromInside) return;
        for (int k = 0; k < ownBones.Length; k++)
        {
            if (ownBones[k] == bones[k]) continue;
            bool isHead = k == Head || k == Hair || k == Neck;
            bool show = !isHead && (k < Bone(false, 1, 0) ? showLeftArm : showRightArm);
            if (show)
            {
                ownBones[k].SetLocalPositionAndRotation(bones[k].localPosition, bones[k].localRotation);
                ownBones[k].localScale = Vector3.one;
            }
            else
            {
                // Folded into the body, so there is no hole where it begins.
                int root = isHead ? Neck : Bone(false, k < Bone(false, 1, 0) ? 0 : 1, 0);
                Vector3 inside = isHead ? chestAt + chestTurn * Vector3.up * (size.neckHigh - 0.05f) : bones[root].localPosition;
                ownBones[k].SetLocalPositionAndRotation(inside, bones[k].localRotation);
                ownBones[k].localScale = Vector3.one * 0.001f;
            }
        }
    }

    private void Put(int bone, Vector3 at, Quaternion turn) => bones[bone].SetLocalPositionAndRotation(at, turn);

    // Lays the small bones along an arm or a leg. 'end' is how the foot is turned; a hand only follows its direction.
    private void Limb(bool leg, int i, float[] places, Vector3 root, Vector3 joint, Vector3 last, Vector3 endWay, Quaternion body, Vector3 rest,
        float rootBegin, float rootEnd, float upperLength, float lowerLength, float arc, float endArc, Vector3 lift, Quaternion? end, Vector3 curled)
    {
        // The turns come only from the directions, so nothing is wrung.
        Vector3 upperWay = (joint - root).normalized, lowerWay = (last - joint).normalized, restWay = body * rest;
        Quaternion restTurn = body * Quaternion.FromToRotation(Vector3.down, rest);
        Quaternion upperTurn = Quaternion.FromToRotation(restWay, upperWay) * restTurn;
        Quaternion lowerTurn = Quaternion.FromToRotation(upperWay, lowerWay) * upperTurn;
        Quaternion endTurn = end ?? Quaternion.FromToRotation(lowerWay, endWay) * lowerTurn;
        if (end != null) endWay = endTurn * Vector3.down;
        else endWay = endWay.normalized;
        float curls = curled.magnitude, curlLength = places[places.Length - 1] - upperLength - lowerLength - endArc; // units that go around what he holds

        for (int k = 0; k < places.Length; k++)
        {
            float s = places[k];
            Vector3 at;
            Quaternion turn;
            if (s < rootEnd)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rootBegin, rootEnd, s));
                turn = Quaternion.Slerp(restTurn, upperTurn, t);
                at = root + lift * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LiftFrom, 0f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, LiftUntil, s))) + turn * Vector3.down * (s * Unit);
            }
            else if (s < upperLength + arc)
            {
                float t = Mathf.InverseLerp(upperLength - arc, upperLength + arc, s);
                Vector3 tip = leg ? joint : joint + (upperWay - lowerWay) * (ElbowPoint * 0.5f * Unit); // a bent elbow is a little pointed
                turn = Quaternion.Slerp(upperTurn, lowerTurn, Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), 0.5f));
                at = t <= 0f ? root + upperWay * (s * Unit) : Arc(joint - upperWay * (arc * Unit), tip, joint + lowerWay * (arc * Unit), t);
                at += lift * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, LiftUntil, s)));
            }
            else
            {
                float along = s - upperLength, t = Mathf.InverseLerp(lowerLength - endArc, lowerLength + endArc, along);
                turn = Quaternion.Slerp(lowerTurn, endTurn, t);
                at = t <= 0f ? joint + lowerWay * (along * Unit)
                    : t >= 1f && curls > 0.01f ? Around(last + endWay * (endArc * Unit), (along - lowerLength - endArc) / curlLength, ref turn)
                    : t >= 1f ? last + endWay * ((along - lowerLength) * Unit)
                    : Arc(last - lowerWay * (endArc * Unit), last, last + endWay * (endArc * Unit), t);
            }
            Put(Bone(leg, i, k), at, turn);
        }

        // Along a part of a circle.
        Vector3 Around(Vector3 from, float part, ref Quaternion turn)
        {
            float angle = curls * part, wide = curlLength * Unit / curls;
            Vector3 inward = Vector3.Cross(curled / curls, endWay);
            turn = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, curled / curls) * turn;
            return from + endWay * (Mathf.Sin(angle) * wide) + inward * ((1f - Mathf.Cos(angle)) * wide);
        }
    }

    private static Vector3 Arc(Vector3 a, Vector3 b, Vector3 c, float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

    // ---- The pose of the logo ----

    // The joints of the logo in units from the middle between the hips, x as in the picture, z towards us.
    private static readonly Vector3 OutAnkle = new Vector3(-141.2f, 38.8f, 0f), StraightAnkle = new Vector3(70.7f, 36.5f, 0f);
    private static readonly Vector3 HipElbow = new Vector3(-226f, 589f, -15f), HipWrist = new Vector3(-96.7f, 521f, 32f), HipHand = new Vector3(-17f, 518f, 60f);
    private static readonly Vector3 BrowElbow = new Vector3(237.5f, 827f, 95f), BrowWrist = new Vector3(133.7f, 924f, 95f), BrowHand = new Vector3(40f, 960f, 86f);
    public const float LogoHeadTilt = 3.9f, LogoHeadShift = 5f;
    // How far the knee of the leg to the side points outward, and how each foot is turned: out, and over on its side.
    private const float KneeOut = 0.14f;
    public static readonly Vector2 OutFoot = new Vector2(11f, 31f), StraightFoot = new Vector2(-2f, 0f);

    // How the logo stands: from his ankles and from his shoulders, in meters, as seen from his hips on the ground. 'raised' is the arm
    // above his eyes: 1 = the right one, as the player sees his own shadow, and 0 = the left one, for who stands in front of him.
    public static void Logo(int raised, bool hipArm, out Vector3 elbow, out Vector3 wrist, out Vector3 hand)
    {
        Vector3 flip = new Vector3(raised == 1 ? Unit : -Unit, Unit, Unit);
        elbow = Vector3.Scale(hipArm ? HipElbow : BrowElbow, flip);
        wrist = Vector3.Scale(hipArm ? HipWrist : BrowWrist, flip);
        hand = Vector3.Scale(hipArm ? HipHand : BrowHand, flip);
    }

    public static Vector3 LogoAnkle(int raised, bool ofHipArm) => Vector3.Scale(ofHipArm ? OutAnkle : StraightAnkle, new Vector3(raised == 1 ? Unit : -Unit, Unit, Unit));

    // Stands exactly like the logo, with his feet at zero.
    public void StandLikeLogo(int raised)
    {
        hips.SetLocalPositionAndRotation(Vector3.up * size.hipHigh, Quaternion.identity);
        chest.localRotation = hair.localRotation = Quaternion.identity;
        chest.localScale = Vector3.one;
        head.localRotation = Quaternion.Euler(0f, 0f, raised == 1 ? LogoHeadTilt : -LogoHeadTilt);
        head.localPosition = new Vector3((raised == 1 ? -LogoHeadShift : LogoHeadShift) * Unit, head.localPosition.y, 0f);
        for (int side = 0; side < 2; side++)
        {
            bool isHip = side != raised;
            Logo(raised, isHip, out Vector3 elbow, out Vector3 wrist, out Vector3 hand);
            Point(arms[side], transform.TransformPoint(elbow));
            Point(forearms[side], transform.TransformPoint(wrist));
            Point(hands[side], transform.TransformPoint(hand));
            Vector3 ankle = transform.TransformPoint(LogoAnkle(raised, isHip));
            Bend(thighs[side], shins[side], size.thigh * transform.lossyScale.x, size.shin * transform.lossyScale.x, ankle, transform.forward + transform.right * (isHip ? KneeOut * (side * 2 - 1) : 0f), transform.forward);
            Vector2 foot = isHip ? OutFoot : StraightFoot;
            feet[side].rotation = transform.rotation * Quaternion.Euler(0f, foot.x * (side * 2 - 1), foot.y * (side * 2 - 1));
        }
        Follow(true, true);
    }

    private void Point(Transform bone, Vector3 to) => bone.rotation = PointDown(to - bone.position, transform.forward);

    // Two bones from a joint to a place, with the knee or the elbow towards 'side'. The bones point down.
    public static void Bend(Transform upper, Transform lower, float upperLength, float lowerLength, Vector3 to, Vector3 side, Vector3 front)
    {
        Vector3 from = upper.position, way = to - from;
        float length = Mathf.Clamp(way.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.06f, upperLength + lowerLength - 0.001f);
        way.Normalize();
        float along = (upperLength * upperLength - lowerLength * lowerLength + length * length) / (2f * length);
        Vector3 out90 = (side - way * Vector3.Dot(side, way)).normalized;
        Vector3 middle = from + way * along + out90 * Mathf.Sqrt(Mathf.Max(upperLength * upperLength - along * along, 0f)), end = from + way * length;
        upper.rotation = PointDown(middle - from, front);
        lower.rotation = PointDown(end - middle, front);
    }

    public static Quaternion PointDown(Vector3 bone, Vector3 front)
    {
        Vector3 up = -bone.normalized;
        return Quaternion.LookRotation(front - up * Vector3.Dot(front, up), up);
    }
}
