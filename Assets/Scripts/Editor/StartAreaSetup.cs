using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Prepares the place where the player begins, in the day and the night scene: takes away the blue
// test blocks, puts the player on the ground looking at the beginning of the main trail, lays the
// knife on its log in view, and opens the way through the trees. Safe to run again, and Ctrl+Z undoes it.
// Afterwards run Trailhead > Grow Grass and Setup Insects, and save the scene.
public static class StartAreaSetup
{
    private const string BlockName = "Obstacle", BlockMaterial = "Obstacle";

    [MenuItem("Trailhead/Setup Start Area")]
    public static void Setup()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        int ground = LayerMask.GetMask("Ground");
        if (EditorApplication.isPlaying || player == null || trail == null || trail.route.Count == 0 || ground == 0)
        {
            Debug.LogError("[Start] Stop Play mode first, and open a scene with the player, the main trail and the 'Ground' layer.");
            return;
        }

        int removed = RemoveTestBlocks();
        Physics.SyncTransforms();

        // On the ground, with the feet just touching it, and looking along the way to the trail.
        Transform body = player.transform;
        Undo.RecordObject(body, "Setup Start Area");
        Vector3 toTrail = trail.route[0] - body.position;
        body.rotation = Quaternion.Euler(0f, Mathf.Atan2(toTrail.x, toTrail.z) * Mathf.Rad2Deg, 0f);
        if (Physics.Raycast(new Vector3(body.position.x, 1000f, body.position.z), Vector3.down, out RaycastHit hit, 2000f, ground, QueryTriggerInteraction.Ignore))
        {
            float feet = body.position.y - player.GetComponent<Collider>().bounds.min.y;
            body.position = hit.point + Vector3.up * (feet + 0.02f);
        }
        else Debug.LogWarning("[Start] There is no ground below the player.");
        Physics.SyncTransforms();

        GearSetup.MoveKnifeToStart(body);
        var cleared = StartForestBuilder.ClearWayToTrail();
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log($"[Start] Removed {removed} blue blocks. The player stands at {body.position} and looks at the trail. {cleared.Count} plants switched off on the way there: {string.Join(", ", cleared.Select(c => $"{c.name} {c.transform.position}"))}. Now run Trailhead > Grow Grass and Setup Insects, and save the scene.");
    }

    // Only the plain blue test boxes. Anything else with that name stays, and gets listed.
    private static int RemoveTestBlocks()
    {
        int removed = 0;
        foreach (Transform block in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.Contains(BlockName)))
        {
            Renderer renderer = block.GetComponent<Renderer>();
            if (renderer == null || renderer.sharedMaterial == null || renderer.sharedMaterial.name != BlockMaterial || block.childCount > 0)
            {
                Debug.LogWarning($"[Start] '{block.name}' is not a blue test block and was left alone.", block);
                continue;
            }
            Undo.DestroyObjectImmediate(block.gameObject);
            removed++;
        }
        return removed;
    }
}
