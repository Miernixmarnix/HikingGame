using UnityEngine;

// What the left mouse button does with an item in hand. Things without one are thrown instead
// (see ItemHolder). It can also move the item a little, on top of the normal place in the hand.
public abstract class ItemAction : MonoBehaviour
{
    // In the view of the camera: meters right, up and forward, and a turn around the item.
    public Vector3 HandShift { get; protected set; }
    public Quaternion HandTurn { get; protected set; } = Quaternion.identity;

    // While it really does something, the hand goes along with the view completely.
    public virtual bool IsBusy => false;

    // Every frame in hand. Both are false while a menu is open.
    public abstract void Use(ItemHolder holder, bool pressed, bool down);

    // What it is doing, in one number, and the same for an item in the hand of somebody else: Show copies it there.
    public virtual byte State => 0;
    public virtual void Show(byte state) { }

    // Another item is selected, or this one is dropped.
    public abstract void PutAway();
}
