using UnityEngine;

// Somebody with a PlayerBody. The body only asks this, so it doesn't matter who moves him: LocalHiker is the player at this
// computer, and OtherHiker is somebody else, without a camera, a collider or keys.
public abstract class Hiker : MonoBehaviour
{
    public HikerState now;

    // True for the player at this computer: he sees himself from his own eyes, without his head.
    public abstract bool IsSeenFromInside { get; }
    public abstract PlayerSettings.FigureColor Color { get; }
    public abstract Transform Eyes { get; }

    // From the position to the soles of his feet, in meters.
    public abstract float FeetBelow { get; }

    // Null as long as he can't hold anything.
    public abstract ItemHand Hand { get; }

    // Fills in 'now'. PlayerBody calls it every frame, before it moves.
    public abstract void Read();
}
