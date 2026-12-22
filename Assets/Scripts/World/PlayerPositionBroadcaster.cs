using UnityEngine;

// Broadcasts the player's world position as a GLOBAL shader property every frame — readable
// by any shader in the scene without needing a per-material reference to the player.
//
// This feeds a grass shader I'm building next session: grass will read _PlayerPos and bend
// its blades away from wherever the player currently is standing.
public class PlayerPositionBroadcaster : MonoBehaviour
{
    [Tooltip("Name of the global shader vector property this writes the player's position to. Must match whatever the grass shader reads.")]
    public string propertyName = "_PlayerPos";

    // Shader.PropertyToID converts the property name string into an int ID once, up front.
    // Using the cached int ID every frame (instead of passing the string to
    // Shader.SetGlobalVector each time) avoids a string-hashing cost every single frame.
    private int propertyId;

    private void Awake()
    {
        propertyId = Shader.PropertyToID(propertyName);
    }

    // LateUpdate runs after every other Update this frame (including player movement/camera
    // scripts), so the position broadcast here is guaranteed to be this frame's FINAL,
    // fully-settled player position rather than a stale one from before movement was applied.
    private void LateUpdate()
    {
        Shader.SetGlobalVector(propertyId, transform.position);
    }
}
