using UnityEngine;

// A place where the player says something to themselves: for example where the path begins. Nothing stops them.
// Trailhead > Aruba > Build Parking Lot places the ones there.
public class ThoughtPlace : MonoBehaviour
{
    public enum When { Always, WithBackpack, WithoutBackpack }

    [Tooltip("What the player says. More than one: each time another one.")]
    public ThoughtBorder.Line[] lines;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Meters around this object.")]
    public float radius = 3f;
    public When when;
    [Tooltip("Empty = every time they come back. With a name it is said once in a hike, and the save remembers it.")]
    public string onceAs;
    [Tooltip("Seconds before it can be said again.")]
    public float quiet = 45f;

    private PlayerMovement player;
    private Inventory inventory;
    private SaveSystem save;
    private float nextTime;
    private bool wasAway = true;
    private int last = -1;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        inventory = FindAnyObjectByType<Inventory>();
        save = FindAnyObjectByType<SaveSystem>();
        nextTime = Time.time + 1f;
    }

    private void Update()
    {
        if (player == null || lines == null || lines.Length == 0) return;
        Vector3 flat = transform.position - player.transform.position;
        flat.y = 0f;
        if (flat.magnitude > radius + 1.5f) wasAway = true;
        if (flat.magnitude > radius || !wasAway || Time.time < nextTime || Time.timeScale == 0f || !save.IsLoaded || InventoryUI.IsOpen || SignLook.IsLooking || SignLook.IsNext) return;
        if (when != When.Always && inventory.HasBackpack != (when == When.WithBackpack)) return;
        if (onceAs != "" && save.IsObjectiveDone(onceAs)) { enabled = false; return; }

        int next = (last + 1) % lines.Length;
        if (!lines[next].Say(PlayerThoughts.Of(player), volume)) return;
        last = next;
        wasAway = false;
        nextTime = Time.time + quiet;
        if (onceAs != "") save.SetObjectiveDone(onceAs);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.7f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
