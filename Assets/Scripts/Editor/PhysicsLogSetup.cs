using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Turns some of the scattered logs into physics logs that roll or shift when the player walks into
// them. Only logs on fairly level ground, away from the paths, the start and the backpack are chosen,
// so none can roll somewhere it blocks the way. The others stay solid.
//
// Safe to run again, and needed after a new Scatter. Remove Physics Logs puts the scattered logs back
// exactly as they were. Logs made by Build Start Forest belong to that tool and are left alone here.
public static class PhysicsLogSetup
{
    public const float MaxSlope = 13f;           // degrees, for new logs
    private const float MaxScatteredSlope = 18f; // the hillside with the older logs is steeper
    private const float Mass = 45f;             // kg for a log of size 1. Heavier = harder to push
    private const float TrailClearance = 5f;
    private const float StartClearance = 7f;
    private const float MaxUnevenGround = 0.16f; // meters
    private const float MaxScatteredUneven = 0.42f;
    private const string MaterialPath = "Assets/Materials/PM_PhysicsLog.physicMaterial";

    [MenuItem("Trailhead/Setup Physics Logs")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Logs] Stop Play mode first.");
            return;
        }

        Remove();
        Physics.SyncTransforms();
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        List<Vector3> keepClear = new List<Vector3>();
        if (trail != null) keepClear.AddRange(trail.route);
        if (forest != null) keepClear.AddRange(forest.backPath);

        GameObject player = GameObject.Find("Player");
        List<string> changed = new List<string>();
        int solid = 0;
        foreach (NatureScatterer scatterer in Object.FindObjectsByType<NatureScatterer>(FindObjectsInactive.Exclude))
        {
            foreach (MeshFilter filter in scatterer.GetComponentsInChildren<MeshFilter>())
            {
                GameObject log = filter.gameObject;
                if (!log.name.StartsWith("SM_Log")) continue;
                Vector3 p = log.transform.position;
                bool fits = Vector3.Angle(log.transform.up, Vector3.up) <= MaxScatteredSlope && LiesEven(log, MaxScatteredUneven)
                    && (player == null || Flat(p, player.transform.position) >= StartClearance)
                    && keepClear.All(k => Flat(p, k) >= TrailClearance)
                    && !TouchesProp(log);
                if (!fits) { solid++; continue; }
                Undo.RegisterFullObjectHierarchyUndo(log, "Setup Physics Logs");
                MakePhysical(log, true);
                changed.Add($"{log.name} {p:F0}");
            }
        }

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log($"[Logs] {changed.Count} scattered logs are physics logs now, {solid} stay solid.\n  {string.Join("\n  ", changed)}");
    }

    [MenuItem("Trailhead/Remove Physics Logs")]
    public static void Remove()
    {
        foreach (PushableLog log in Object.FindObjectsByType<PushableLog>(FindObjectsInactive.Include))
        {
            if (!log.wasStatic) continue; // belongs to the start forest
            GameObject go = log.gameObject;
            Undo.RegisterFullObjectHierarchyUndo(go, "Remove Physics Logs");
            go.transform.position = log.staticPosition;
            Object.DestroyImmediate(log);
            Object.DestroyImmediate(go.GetComponent<Rigidbody>());
            Collider collider = go.GetComponent<Collider>();
            PrefabUtility.RevertPropertyOverride(new SerializedObject(collider).FindProperty("m_Material"), InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(go.scene);
        }
    }

    public static int CountIn(GameObject root) => root.GetComponentsInChildren<PushableLog>().Length;

    public static void MakePhysical(GameObject log, bool wasStatic)
    {
        PushableLog pushable = log.GetComponent<PushableLog>();
        if (pushable == null) pushable = log.AddComponent<PushableLog>();
        pushable.wasStatic = wasStatic;
        pushable.staticPosition = log.transform.position;

        Rigidbody body = log.GetComponent<Rigidbody>();
        Vector3 size = log.transform.lossyScale;
        body.mass = Mass * size.x * size.y * size.z;
        body.linearDamping = 0.4f;
        body.angularDamping = 1.5f; // comes to rest instead of rolling on forever
        body.interpolation = RigidbodyInterpolation.Interpolate;
        log.GetComponent<Collider>().sharedMaterial = LogMaterial();
        GameObjectUtility.SetStaticEditorFlags(log, 0);

        // Out of the ground, so it doesn't jump when it wakes up.
        log.transform.position += Vector3.up * Mathf.Max(0f, Heights(log).Max(h => -h) + 0.01f);
    }

    // True if the ground under the log is level enough to rest on over its whole length.
    public static bool LiesEven(GameObject log, float tolerance = MaxUnevenGround)
    {
        List<float> heights = Heights(log);
        return heights.Count > 0 && heights.Max() - heights.Min() <= tolerance;
    }

    // How high the underside hangs above the ground, at points along the log. Negative = buried.
    private static List<float> Heights(GameObject log)
    {
        List<float> heights = new List<float>();
        Bounds local = log.GetComponent<MeshFilter>().sharedMesh.bounds;
        for (int i = -4; i <= 4; i++)
        {
            Vector3 p = log.transform.TransformPoint(new Vector3(local.center.x + local.extents.x * i / 4f, local.min.y, local.center.z));
            if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, LayerMask.GetMask("Ground"))) heights.Add(p.y - hit.point.y);
        }
        return heights;
    }

    // A log leaning against a trunk or a rock would be pushed away from it on the first touch.
    private static bool TouchesProp(GameObject log)
    {
        Collider own = log.GetComponent<Collider>();
        foreach (Collider other in Physics.OverlapBox(own.bounds.center, own.bounds.extents, Quaternion.identity, ~LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
        {
            if (other != own && Physics.ComputePenetration(own, log.transform.position, log.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out _)) return true;
        }
        return false;
    }

    private static PhysicsMaterial LogMaterial()
    {
        PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MaterialPath);
        if (material != null) return material;
        material = new PhysicsMaterial("PM_PhysicsLog") { dynamicFriction = 0.6f, staticFriction = 0.65f, bounciness = 0f };
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
}
