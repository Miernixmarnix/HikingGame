using UnityEngine;

// Everything that the body of a hiker needs to know of him at one moment, and nothing more. For the player himself it is read
// from the keyboard-driven player, and for somebody else it can come from anywhere, like the internet.
public struct HikerState
{
    public Vector3 position;        // the middle of the player, about a meter above his feet
    public Vector3 velocity;
    public float yaw, pitch;        // where he looks, in degrees. Pitch above 0 = down
    public bool isThere;            // false = he can't be seen, like behind the start menu
    public bool onGround;
    public bool inControl;          // false = a story moment moves him
    public bool hasBackpack, bagOpen;

    public byte item;               // what is in his hand, see BagLayout.NumberOf. 0 = nothing
    public byte itemState;          // what he does with it, see ItemAction.State
    public byte throws;             // goes up with every throw, so letting go is not mistaken for one
    public float charge;            // of a throw, 0 to 1
}
