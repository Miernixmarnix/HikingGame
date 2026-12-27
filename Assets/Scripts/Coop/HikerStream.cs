using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// The moves of the other player as they come in over the internet: about 30 a second, sometimes late, and sometimes one is
// missing. He is shown a fraction of a second ago, so there is nearly always a next one to move to smoothly. When the
// connection is worse, that fraction gets longer by itself.
public class HikerStream
{
    private const float LeastDelay = 0.075f, MostDelay = 0.35f, GoesOn = 0.25f, Jump = 3f;

    private struct Moment { public double at; public HikerState state; }

    private readonly List<Moment> moments = new List<Moment>();
    private double offset;          // from his clock to ours, for the quickest messages
    private float late, delay = 0.12f;
    private bool begun, showing;
    private double shown;           // the moment on his clock that is on the screen

    public bool HasAny => moments.Count > 0;
    public HikerState Latest => moments[moments.Count - 1].state;
    public float Delay => delay;
    public bool IsShowing => showing;
    public double Shown => shown;

    public void Clear()
    {
        moments.Clear();
        begun = showing = false;
        late = 0f;
        delay = 0.12f;
    }

    public static void Write(ref FastBufferWriter to, double at, in HikerState s, bool isBusyLooking)
    {
        to.WriteValueSafe(at);
        to.WriteValueSafe(s.position);
        to.WriteValueSafe(Mathf.FloatToHalf(s.velocity.x));
        to.WriteValueSafe(Mathf.FloatToHalf(s.velocity.y));
        to.WriteValueSafe(Mathf.FloatToHalf(s.velocity.z));
        to.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Repeat(s.yaw, 360f) / 360f * 65535f));
        to.WriteValueSafe((short)Mathf.RoundToInt(Mathf.Clamp(s.pitch, -90f, 90f) / 90f * 32767f));
        byte flags = (byte)((s.isThere ? 1 : 0) | (s.onGround ? 2 : 0) | (s.inControl ? 4 : 0) | (s.hasBackpack ? 8 : 0) | (s.bagOpen ? 16 : 0) | (isBusyLooking ? 32 : 0));
        to.WriteValueSafe(flags);
        to.WriteValueSafe(s.item);
        to.WriteValueSafe(s.itemState);
        to.WriteValueSafe(s.throws);
        to.WriteValueSafe((byte)Mathf.RoundToInt(Mathf.Clamp01(s.charge) * 255f));
    }

    // Returns whether he is looking at a sign, or about to.
    public bool Read(ref FastBufferReader from, double now)
    {
        HikerState s = default;
        from.ReadValueSafe(out double at);
        from.ReadValueSafe(out s.position);
        from.ReadValueSafe(out ushort x);
        from.ReadValueSafe(out ushort y);
        from.ReadValueSafe(out ushort z);
        s.velocity = new Vector3(Mathf.HalfToFloat(x), Mathf.HalfToFloat(y), Mathf.HalfToFloat(z));
        from.ReadValueSafe(out ushort yaw);
        from.ReadValueSafe(out short pitch);
        s.yaw = yaw / 65535f * 360f;
        s.pitch = pitch / 32767f * 90f;
        from.ReadValueSafe(out byte flags);
        s.isThere = (flags & 1) != 0;
        s.onGround = (flags & 2) != 0;
        s.inControl = (flags & 4) != 0;
        s.hasBackpack = (flags & 8) != 0;
        s.bagOpen = (flags & 16) != 0;
        from.ReadValueSafe(out s.item);
        from.ReadValueSafe(out s.itemState);
        from.ReadValueSafe(out s.throws);
        from.ReadValueSafe(out byte charge);
        s.charge = charge / 255f;
        Add(at, s, now);
        return (flags & 32) != 0;
    }

    public void Add(double at, in HikerState state, double now)
    {
        double took = now - at;
        if (!begun || took < offset || took > offset + 5.0) offset = took;
        begun = true;
        late = Mathf.Max(late, (float)(took - offset));

        int place = moments.Count;
        while (place > 0 && moments[place - 1].at > at) place--;
        if (place > 0 && moments[place - 1].at == at) return; // the same one twice
        moments.Insert(place, new Moment { at = at, state = state });
        if (moments.Count > 60) moments.RemoveAt(0);
    }

    // Where he is now, for the eyes.
    public void Show(ref HikerState state, double now, float dt)
    {
        if (moments.Count == 0) return;
        offset += dt * 0.002; // clocks of two computers never run exactly the same
        late = Mathf.Max(0f, late - dt * 0.03f);
        delay = Mathf.MoveTowards(delay, Mathf.Clamp(0.05f + late * 1.1f, LeastDelay, MostDelay), dt * 0.05f);

        // This clock never jumps, it only runs a little faster or slower until it is right.
        double wanted = now - offset - delay;
        if (!showing || System.Math.Abs(wanted - shown) > 0.7) shown = wanted;
        else shown += dt * (1.0 + System.Math.Clamp((wanted - shown - dt) * 2.0, -0.12, 0.12));
        showing = true;
        while (moments.Count > 2 && moments[1].at <= shown) moments.RemoveAt(0);
        Moment a = moments[0];
        if (moments.Count > 1 && moments[1].at <= shown) a = moments[1];
        int next = moments.FindIndex(m => m.at > shown);
        state = a.state;
        if (shown <= a.at) return;

        if (next < 0)
        {
            // Nothing new yet: he goes on for a moment, and then stands still.
            float on = (float)(shown - a.at);
            Vector3 way = a.state.velocity;
            if (a.state.onGround) way.y = 0f;
            state.position += way * Mathf.Min(on, GoesOn);
            if (on > GoesOn) state.velocity = Vector3.zero;
            return;
        }

        Moment b = moments[next];
        float time = (float)(b.at - a.at), u = Mathf.Clamp01((float)(shown - a.at) / time);
        if ((b.state.position - a.state.position).sqrMagnitude > Jump * Jump) return;
        float uu = u * u, uuu = uu * u;
        // Through both places with both speeds, so a turn is round and a jump is an arc.
        state.position = (2f * uuu - 3f * uu + 1f) * a.state.position + (uuu - 2f * uu + u) * time * a.state.velocity
            + (3f * uu - 2f * uuu) * b.state.position + (uuu - uu) * time * b.state.velocity;
        state.velocity = Vector3.Lerp(a.state.velocity, b.state.velocity, u);
        state.yaw = Mathf.LerpAngle(a.state.yaw, b.state.yaw, u);
        state.pitch = Mathf.Lerp(a.state.pitch, b.state.pitch, u);
        state.charge = b.state.charge > a.state.charge ? Mathf.Lerp(a.state.charge, b.state.charge, u) : a.state.charge;
    }
}
