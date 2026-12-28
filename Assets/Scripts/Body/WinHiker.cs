using UnityEngine;

// One of the hikers in the picture of WinScene: the HIXZ figure, first quiet with closed fists, and then dancing. The dance is
// only numbers: sixteen beats with four moves of our own, which begin again. Everything follows the beat that comes in.
//   1 Noodles     a wave goes through both arms while the knees bounce
//   2 Scarecrow   hips from side to side, the forearms dangle from the elbows
//   3 Chicken     stomping with flapping elbows, the head pecks along
//   4 Antlers     around on one leg, a hop, and a landing with the hip out
public class WinHiker : MonoBehaviour
{
    private const int Beats = 16, Phrase = 4;
    private const float Tau = Mathf.PI * 2f;

    // Everything is as seen from himself: x to the right, y up, z to the front. Arms have x outward, so both can be the same.
    private struct Pose
    {
        public Vector3 hips, hipTurn, chestTurn, headTurn;      // place from the middle of his feet, and angles
        public Arm left, right;
        public Leg leftLeg, rightLeg;
        public float spin, pivot, rise, hair;                   // around the foot at 'pivot', and off the ground

        public static Pose Mix(Pose a, Pose b, float t) => new Pose
        {
            hips = Vector3.Lerp(a.hips, b.hips, t), hipTurn = Vector3.Lerp(a.hipTurn, b.hipTurn, t), chestTurn = Vector3.Lerp(a.chestTurn, b.chestTurn, t), headTurn = Vector3.Lerp(a.headTurn, b.headTurn, t),
            left = Arm.Mix(a.left, b.left, t), right = Arm.Mix(a.right, b.right, t), leftLeg = Leg.Mix(a.leftLeg, b.leftLeg, t), rightLeg = Leg.Mix(a.rightLeg, b.rightLeg, t),
            spin = Mathf.Lerp(a.spin, b.spin, t), pivot = Mathf.Lerp(a.pivot, b.pivot, t), rise = Mathf.Lerp(a.rise, b.rise, t), hair = Mathf.Lerp(a.hair, b.hair, t),
        };
    }

    // Where the upper arm, the forearm and the hand point.
    private struct Arm
    {
        public Vector3 upper, fore, hand;

        public Arm(Vector3 upper, Vector3 fore, Vector3 hand) { this.upper = upper.normalized; this.fore = fore.normalized; this.hand = hand.normalized; }
        public static Arm Mix(Arm a, Arm b, float t) => new Arm(Vector3.Slerp(a.upper, b.upper, t), Vector3.Slerp(a.fore, b.fore, t), Vector3.Slerp(a.hand, b.hand, t));
    }

    // The ankle from where that foot stands, how the foot is turned (outward, toes up), and how far outward the knee is.
    private struct Leg
    {
        public Vector3 ankle;
        public float outward, toes, knee;

        public static Leg Mix(Leg a, Leg b, float t) => new Leg { ankle = Vector3.Lerp(a.ankle, b.ankle, t), outward = Mathf.Lerp(a.outward, b.outward, t), toes = Mathf.Lerp(a.toes, b.toes, t), knee = Mathf.Lerp(a.knee, b.knee, t) };
    }

    private const float Stance = 0.155f, FistCloses = 3.7f;     // half as wide as his feet are apart; radians

    private PlayerFigure figure;
    private bool mirrored;

    // The second one dances in the mirror, a touch behind, and is slower around.
    public static WinHiker Make(Transform place, PlayerSettings.FigureColor color, bool second)
    {
        PlayerFigure figure = Instantiate(PlayerSettings.Current.hixzFigure, place, false);
        figure.name = second ? "Second Hiker" : "First Hiker";
        figure.SetColor(color);
        if (figure is HixzFigure hixz) hixz.SeenFrom(false);
        if (figure.pack != null) figure.pack.gameObject.SetActive(false);
        WinHiker made = figure.gameObject.AddComponent<WinHiker>();
        made.figure = figure;
        made.mirrored = second;
        made.Show(0f, 0f, 0f);
        return made;
    }

    // 'song' = seconds in the song, 'shown' = seconds since the picture came.
    public void Dance(float song, float shown, CoopSettings settings)
    {
        float perSecond = settings.beatsPerMinute / 60f, beat = (song - settings.firstBeat) * perSecond;
        int first = Mathf.CeilToInt(settings.standFor * perSecond / Phrase) * Phrase;
        // At the end of the song they stand again, and it begins once more.
        float last = settings.song != null ? Mathf.Floor((settings.song.length - settings.firstBeat - 0.9f) * perSecond) : float.PositiveInfinity;
        float much = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(first - 0.7f, first + 0.3f, beat)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(last - 1.5f, last, beat)));
        Show(beat - first - (mirrored ? 0.07f : 0f), much, shown);
    }

    public void Show(float beat, float much, float shown)
    {
        Pose pose = Standing(shown);
        if (much > 0f) pose = Pose.Mix(pose, Dancing(Mathf.Repeat(beat, Beats)), much);
        Put(pose);
    }

    // ---- The moves ----

    private static float Sin(float turns) => Mathf.Sin(turns * Tau);
    private static float Smooth(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));
    // 1 on every beat and 0 halfway, sharper going down than coming up.
    private static float Bounce(float beat)
    {
        float t = Mathf.Repeat(beat, 1f);
        return t < 0.62f ? 1f - Mathf.SmoothStep(0f, 1f, t / 0.62f) : Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.38f);
    }
    // An arm to the side at an angle: 0 = straight out, 90 = up, -90 = down.
    private static Vector3 Side(float angle, float front = 0f) => new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), front);

    private Pose Standing(float shown)
    {
        float breath = Sin(shown / 3.4f + (mirrored ? 0.3f : 0f));
        Arm arm = new Arm(new Vector3(0.33f, -1f, -0.04f), new Vector3(0.12f, -1f, 0.16f), new Vector3(-0.1f, -1f, 0.15f));
        return new Pose
        {
            hips = new Vector3(0f, figure.size.hipHigh - 0.012f, 0f),
            chestTurn = new Vector3(-1.2f + breath * 0.7f, 0f, 0f), headTurn = new Vector3(1f - breath * 0.6f, 0f, 0f),
            left = arm, right = arm, leftLeg = Foot(), rightLeg = Foot(), pivot = 1f,
        };
    }

    private static Leg Foot(float outward = 13f, float knee = 0.3f) => new Leg { outward = outward, knee = knee };

    private Pose Dancing(float beat)
    {
        int move = (int)(beat / Phrase) % 4;
        float at = beat - move * Phrase;
        Pose pose = Move(move, at);
        // The next one begins a little before its first beat.
        const float early = 0.42f;
        return at > Phrase - early ? Pose.Mix(pose, Move((move + 1) % 4, at - Phrase), Smooth(Phrase - early, Phrase, at)) : pose;
    }

    private Pose Move(int move, float beat) => move == 0 ? Noodles(beat) : move == 1 ? Scarecrow(beat) : move == 2 ? Chicken(beat) : Antlers(beat);

    private Pose Noodles(float beat)
    {
        float down = Bounce(beat), sway = Sin(beat / 4f);
        // The wave runs from his left hand through his shoulders to his right one, once in two beats.
        Arm Wave(float begins, bool fromHand)
        {
            float turn = beat / 2f - begins, step = fromHand ? 0.17f : -0.17f;
            return new Arm(Side(-24f + 24f * Sin(turn), 0.12f), Side(-6f + 58f * Sin(turn + step), 0.22f), Side(74f * Sin(turn + step * 2f), 0.15f));
        }
        return new Pose
        {
            hips = new Vector3(sway * 0.055f, 0.665f - down * 0.085f, -0.015f), hipTurn = new Vector3(6f, sway * 8f, -sway * 4f),
            chestTurn = new Vector3(-3f + down * 5f, -sway * 13f, 9f * Sin(beat / 2f + 0.05f)), headTurn = new Vector3(-5f + down * 13f, sway * 8f, -15f * Sin(beat / 2f + 0.1f)),
            left = Wave(0f, true), right = Wave(0.5f, false), leftLeg = Foot(18f, 0.75f), rightLeg = Foot(18f, 0.75f), pivot = 1f, hair = down,
        };
    }

    private Pose Scarecrow(float beat)
    {
        // On the beat the hip is all the way out, with a little snap.
        float swing = Mathf.Cos(beat * Mathf.PI), snap = Mathf.Sign(swing) * Mathf.Pow(Mathf.Abs(swing), 0.6f), dangle = Mathf.Cos((beat - 0.32f) * Mathf.PI), down = Mathf.Abs(swing);
        Arm Hang(float side) => new Arm(Side(-3f + 9f * snap * side, 0.05f), new Vector3(dangle * 1.05f * side, -1f, 0.16f), new Vector3(Mathf.Cos((beat - 0.55f) * Mathf.PI) * 1.5f * side, -1f, 0.12f));
        return new Pose
        {
            hips = new Vector3(snap * 0.13f, 0.655f - down * 0.035f, 0f), hipTurn = new Vector3(3f, snap * 9f, snap * 13f),
            chestTurn = new Vector3(0f, -snap * 12f, -snap * 21f), headTurn = new Vector3(-3f, snap * 16f, snap * 17f),
            left = Hang(-1f), right = Hang(1f), leftLeg = Foot(20f, 0.5f), rightLeg = Foot(20f, 0.5f), pivot = 1f, hair = down * 0.7f,
        };
    }

    private Pose Chicken(float beat)
    {
        float down = Bounce(beat), flap = 0.5f + 0.5f * Mathf.Cos(beat * Tau * 2f), t = Mathf.Repeat(beat, 1f);
        // A knee comes up and stomps on the beat: right on 1 and 3, left on 2 and 4.
        bool rightNext = Mathf.Repeat(Mathf.Floor(beat), 2f) >= 1f;
        float up = Smooth(0.18f, 0.6f, t) * (1f - Mathf.Pow(Mathf.InverseLerp(0.76f, 1f, t), 2f)), side = rightNext ? 1f : -1f;
        Leg stomp = new Leg { ankle = new Vector3(0.05f, 0.27f, 0.17f) * up, outward = 16f + 14f * up, knee = 0.6f + 0.5f * up, toes = 22f * up };
        Arm wing = new Arm(new Vector3(0.86f, Mathf.Lerp(-0.62f, 0.2f, flap), -0.22f), new Vector3(-0.58f, Mathf.Lerp(-0.12f, -0.62f, flap), 0.52f), new Vector3(-0.55f, -0.45f, 0.4f));
        return new Pose
        {
            hips = new Vector3(-side * 0.062f * up, 0.665f - down * 0.07f + up * 0.02f, -0.05f), hipTurn = new Vector3(15f, side * 7f * up, side * 5f * up),
            chestTurn = new Vector3(8f + down * 6f, -side * 10f * up, -side * 5f * up), headTurn = new Vector3(-14f - down * 14f, 0f, side * 7f * up),
            left = wing, right = wing, leftLeg = rightNext ? Foot(16f, 0.6f) : stomp, rightLeg = rightNext ? stomp : Foot(16f, 0.6f), pivot = 1f, hair = down,
        };
    }

    private Pose Antlers(float beat)
    {
        // Around in a bit more than two beats, on his right foot. Then down, a hop on the third beat, and out goes the hip.
        float slower = mirrored ? 0.22f : 0f, around = Mathf.Clamp01((beat - 0.05f) / (2.2f + slower)), spin = Mathf.Lerp(around, Mathf.SmoothStep(0f, 1f, around), 0.75f);
        float leg = Smooth(-0.3f, 0.35f, beat) * (1f - Smooth(1.95f + slower, 2.35f + slower, beat));
        float dip = Smooth(2.3f, 2.72f, beat) * (1f - Smooth(2.74f, 2.95f, beat)), air = Mathf.Clamp01((beat - 2.9f) / 0.72f), rise = air * (1f - air) * 4f, land = Smooth(3.55f, 3.72f, beat);
        float wobble = Sin(beat * 1.5f) * leg;
        Arm Antler(float side) => new Arm(Side(4f + 7f * wobble * side + 10f * rise, 0.18f), new Vector3(-0.12f - 0.2f * wobble * side, 1f, 0.25f - 0.3f * rise), new Vector3(0.75f, 0.55f + 0.5f * Mathf.Sin(beat * Tau * 1.5f), 0.1f));
        return new Pose
        {
            hips = new Vector3(0.1f * leg - 0.14f * land, 0.69f - 0.025f * leg - 0.13f * dip + 0.03f * rise - 0.06f * land, 0f), hipTurn = new Vector3(3f + 9f * dip, 0f, -5f * leg - 15f * land),
            chestTurn = new Vector3(2f + 8f * dip - 5f * rise, 10f * land, 11f * leg + 26f * land), headTurn = new Vector3(-3f - 9f * dip, 6f * wobble, -13f * leg - 21f * land),
            left = Antler(-1f), right = Antler(1f),
            leftLeg = Leg.Mix(new Leg { outward = 16f, knee = 0.6f, ankle = new Vector3(0.03f, 0f, 0f), toes = -28f * rise }, new Leg { ankle = new Vector3(0.24f, 0.33f, -0.06f), outward = 55f, knee = 1.5f, toes = -20f }, leg),
            rightLeg = new Leg { outward = 16f - 8f * leg, knee = 0.6f - 0.3f * leg, toes = -28f * rise },
            spin = around < 1f ? spin * 360f : 0f, pivot = 1f, rise = rise * 0.24f, hair = dip + land - rise,
        };
    }

    // ---- On the figure ----

    private void Put(Pose pose)
    {
        PlayerFigure.Measures size = figure.size;
        float flip = mirrored ? -1f : 1f;
        Quaternion Turn(Vector3 angles) => Quaternion.Euler(angles.x, angles.y * flip, angles.z * flip);

        // Around the foot that he stands on, which stays where it is.
        Quaternion spin = Quaternion.Euler(0f, pose.spin * flip, 0f);
        Vector3 foot = new Vector3(Stance * pose.pivot * flip, 0f, 0f);
        transform.SetLocalPositionAndRotation(foot - spin * foot + Vector3.up * pose.rise, spin);

        figure.hips.SetLocalPositionAndRotation(new Vector3(pose.hips.x * flip, pose.hips.y, pose.hips.z), Turn(pose.hipTurn));
        figure.chest.localRotation = Turn(pose.chestTurn);
        figure.head.localRotation = Turn(pose.headTurn);
        figure.hair.localRotation = Quaternion.Euler(-16f * pose.hair, 0f, 0f);

        Vector3 front = transform.forward;
        for (int i = 0; i < 2; i++)
        {
            bool isLeft = i == 0 != mirrored;
            float side = i * 2 - 1;
            Leg leg = isLeft ? pose.leftLeg : pose.rightLeg;
            Vector3 ankle = transform.TransformPoint(new Vector3(side * (Stance + leg.ankle.x), size.ankle + leg.ankle.y, leg.ankle.z));
            HixzFigure.Bend(figure.thighs[i], figure.shins[i], size.thigh, size.shin, ankle, front + transform.right * (side * leg.knee), front);
            figure.feet[i].rotation = transform.rotation * Quaternion.Euler(-leg.toes, side * leg.outward, 0f);

            Arm arm = isLeft ? pose.left : pose.right;
            Quaternion chest = figure.chest.rotation;
            Vector3 Way(Vector3 way) => chest * new Vector3(way.x * side, way.y, way.z);
            Vector3 hand = Way(arm.hand);
            figure.arms[i].rotation = HixzFigure.PointDown(Way(arm.upper), Forward(Way(arm.upper), chest));
            figure.forearms[i].rotation = HixzFigure.PointDown(Way(arm.fore), Forward(Way(arm.fore), chest));
            figure.hands[i].rotation = HixzFigure.PointDown(hand, Forward(hand, chest));
            // A closed fist, with the palm to his body.
            Vector3 palm = Vector3.ProjectOnPlane(chest * new Vector3(-side * 0.7f, -0.2f, -0.7f), hand).normalized;
            figure.curl[i] = Vector3.Cross(hand, palm) * FistCloses;
        }
        figure.Follow(true, true);
    }

    private static Vector3 Forward(Vector3 bone, Quaternion chest) => Mathf.Abs(Vector3.Dot(bone, chest * Vector3.forward)) > 0.95f ? chest * Vector3.up : chest * Vector3.forward;

    // For tests: the highest that an arm is while it is nearly straight, in degrees above level. Below -90 = never straight.
    public float StraightArmUp()
    {
        float most = -180f;
        for (int i = 0; i < 2; i++)
        {
            Vector3 upper = (figure.forearms[i].position - figure.arms[i].position).normalized, fore = (figure.hands[i].position - figure.forearms[i].position).normalized;
            if (Vector3.Angle(upper, fore) < 28f) most = Mathf.Max(most, Mathf.Asin((upper + fore).normalized.y) * Mathf.Rad2Deg);
        }
        return most;
    }
}
