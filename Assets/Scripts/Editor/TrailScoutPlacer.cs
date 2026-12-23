using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts the lost scout beside the trail, about halfway up. Safe to run again: the scout already
// in the scene is moved, never duplicated. Run it after "Build Trail" if the route changed.
//
// He stands on his own in the scene, not under Trail_Output or a scatterer, so Build Trail,
// Remove Trail, Scatter and Fix Clipping Props all leave him alone.
//
// The prefab is made once from the model and then never overwritten, so changes made to it by
// hand (a voice, a script, another collider) are kept.
public static class TrailScoutPlacer
{
    private const string ModelPath = "Assets/Models/Characters/SM_TrailScout_A.fbx";
    private const string PrefabFolder = "Assets/Prefabs/Characters";
    private const string PrefabPath = PrefabFolder + "/TrailScout_A.prefab";
    private const string SceneName = "TrailScout_Halfway";

    private const float SearchRange = 14f;     // how far from the exact halfway point he may stand, in meters
    private const float PathClearance = 1.75f; // from the middle of the path; the path is 1.1 m wide each way
    private const float ElbowRoom = 0.75f;     // free space around him
    private const float MaxSlope = 25f;
    private const float FeetRadius = 0.25f;

    [MenuItem("Trailhead/Place Trail Scout")]
    public static void Place()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Scout] Stop Play mode first.");
            return;
        }

        int groundMask = LayerMask.GetMask("Ground");
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        if (groundMask == 0 || trail == null || trail.route.Count < 10)
        {
            Debug.LogError("[Scout] Needs the 'Ground' layer and a trail. Run Trailhead > Build Trail first.");
            return;
        }

        GameObject prefab = GetOrCreatePrefab();
        if (prefab == null) return;

        GameObject scout = GameObject.Find(SceneName);
        Physics.SyncTransforms();
        if (!FindSpot(trail, scout, groundMask, out Vector3 spot, out Vector3 lookAt, out float fromHalfway))
        {
            Debug.LogError("[Scout] No flat, free spot beside the trail near the halfway point.");
            return;
        }

        if (scout == null)
        {
            scout = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            scout.name = SceneName;
            Undo.RegisterCreatedObjectUndo(scout, "Place Trail Scout");
        }
        Undo.RecordObject(scout.transform, "Place Trail Scout");
        Vector3 facing = Vector3.ProjectOnPlane(lookAt - spot, Vector3.up);
        scout.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(facing));
        PrefabUtility.RecordPrefabInstancePropertyModifications(scout.transform);

        EditorSceneManager.MarkSceneDirty(scout.scene);
        Debug.Log($"[Scout] Standing at {spot}, {fromHalfway:0.0} m along the path from the exact halfway point.", scout);
    }

    private static GameObject GetOrCreatePrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        if (model == null || material == null)
        {
            Debug.LogError($"[Scout] Needs '{ModelPath}' and '{KitPrefabBuilder.MaterialPath}'.");
            return null;
        }

        KitPrefabBuilder.EnsureFolderExists(PrefabFolder);

        // The model sits inside an empty parent, so scripts and sounds added later stay on the
        // parent even if the model is swapped for another one.
        GameObject root = new GameObject("TrailScout_A");
        GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        foreach (MeshRenderer renderer in body.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;

        CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
        capsule.radius = 0.32f;
        capsule.height = 1.85f;
        capsule.center = new Vector3(0f, 0.925f, 0f);
        capsule.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(KitPrefabBuilder.PropPhysicsMaterialPath);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    // Tries both sides of the path around the halfway point and keeps the flattest, nearest spot.
    private static bool FindSpot(TrailOutput trail, GameObject scout, int groundMask, out Vector3 spot, out Vector3 lookAt, out float fromHalfway)
    {
        spot = lookAt = default;
        fromHalfway = 0f;
        List<Vector3> route = trail.route;

        float[] walked = new float[route.Count];
        for (int i = 1; i < route.Count; i++) walked[i] = walked[i - 1] + Vector3.Distance(route[i - 1], route[i]);
        float halfway = walked[route.Count - 1] * 0.5f;

        float bestScore = float.PositiveInfinity;
        for (int i = 3; i < route.Count - 3; i++)
        {
            float offset = walked[i] - halfway;
            if (Mathf.Abs(offset) > SearchRange) continue;
            Vector3 side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(route[i + 1] - route[i - 1], Vector3.up)).normalized;

            foreach (float direction in new[] { 1f, -1f })
            {
                for (float distance = 1.8f; distance <= 2.6f; distance += 0.2f)
                {
                    Vector3 p = route[i] + side * direction * distance;
                    if (!Ground(p, groundMask, out RaycastHit hit)) continue;
                    float slope = Vector3.Angle(hit.normal, Vector3.up);
                    if (slope > MaxSlope || Mathf.Abs(hit.point.y - route[i].y) > 0.8f) continue;
                    if (route.Any(r => new Vector2(r.x - p.x, r.z - p.z).magnitude < PathClearance)) continue;

                    // Ground height under both feet, so neither of them hovers.
                    float low = hit.point.y, high = hit.point.y;
                    bool grounded = true;
                    for (int a = 0; a < 8 && grounded; a++)
                    {
                        Vector3 foot = p + Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward * FeetRadius;
                        grounded = Ground(foot, groundMask, out RaycastHit under);
                        low = Mathf.Min(low, under.point.y);
                        high = Mathf.Max(high, under.point.y);
                    }
                    if (!grounded) continue;

                    float score = (high - low) * 40f + slope * 0.1f + Mathf.Abs(offset) * 0.25f + distance;
                    if (score >= bestScore) continue;
                    if (!IsFree(hit.point, trail, scout, groundMask)) continue;

                    bestScore = score;
                    spot = new Vector3(p.x, Mathf.Lerp(low, hit.point.y, 0.5f), p.z);
                    fromHalfway = offset;
                    // Turned towards hikers coming up the path.
                    lookAt = route[Mathf.Max(0, i - 6)];
                }
            }
        }
        return !float.IsInfinity(bestScore);
    }

    private static bool IsFree(Vector3 feet, TrailOutput trail, GameObject scout, int groundMask)
    {
        foreach (Collider other in Physics.OverlapCapsule(feet + Vector3.up * ElbowRoom, feet + Vector3.up * 1.6f, ElbowRoom, ~groundMask, QueryTriggerInteraction.Ignore))
        {
            if (scout != null && other.transform.IsChildOf(scout.transform)) continue;
            if (other.transform.IsChildOf(trail.markers.transform)) continue; // hidden while playing
            if (other.transform.parent == trail.transform && other.name == "Path") continue; // checked by distance
            return false;
        }

        // Tree crowns have no collider, and props hidden by the trail come back with Remove Trail.
        Bounds body = new Bounds(feet + Vector3.up * 0.95f, new Vector3(1f, 1.9f, 1f));
        foreach (NatureScatterer scatterer in Object.FindObjectsByType<NatureScatterer>(FindObjectsInactive.Include))
        {
            Transform props = scatterer.container != null ? scatterer.container : scatterer.transform;
            if (props.GetComponentsInChildren<Renderer>(true).Any(r => r.bounds.Intersects(body))) return false;
        }
        return true;
    }

    private static bool Ground(Vector3 p, int groundMask, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out hit, 400f, groundMask);
    }
}
