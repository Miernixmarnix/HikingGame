using UnityEngine;

// Attach this to any ground object (terrain, a floor mesh, a path, a rock, etc.) to tell
// FootstepSystem what surface it is. If the ground under the player has NO SurfaceType
// component at all, FootstepSystem falls back to its Default clip set automatically.
public class SurfaceType : MonoBehaviour
{
    // Add new surface types here as you record more footstep sounds. Adding a value here
    // needs no other code changes — just add a matching entry (with clips) to FootstepSystem's
    // Surface Sets list in the Inspector.
    public enum Surface
    {
        Default,
        Grass,
        Soil,
        Rock
    }

    public Surface surface = Surface.Default;

    [Tooltip("Sounds dull when something is thrown against it, like the jeep.")]
    public bool hollow;
}
