using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Custom Inspector for NatureScatterer. Adds "Scatter" and "Clear" buttons below the normal
// fields. All the actual placement logic lives here (not on NatureScatterer itself) because
// this file is in an Editor/ folder, which Unity excludes from real game builds — exactly
// where editor-only code like this belongs.
[CustomEditor(typeof(NatureScatterer))]
public class NatureScattererEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        NatureScatterer scatterer = (NatureScatterer)target;

        EditorGUILayout.Space();

        string validationError = Validate(scatterer);
        bool canScatter = validationError == null;

        if (!canScatter)
        {
            EditorGUILayout.HelpBox(validationError, MessageType.Warning);
        }

        EditorGUILayout.BeginHorizontal();

        // DisabledScope grays out and blocks the button while wrapped, instead of letting
        // the user click it and hit an error mid-scatter.
        using (new EditorGUI.DisabledScope(!canScatter))
        {
            if (GUILayout.Button("Scatter"))
            {
                Scatter(scatterer);
            }
        }

        if (GUILayout.Button("Clear"))
        {
            Clear(scatterer);
        }

        EditorGUILayout.EndHorizontal();
    }

    // Checks for settings that would make Scatter() fail or do nothing useful. Returns a
    // human-readable reason if something's wrong, or null if everything's fine to proceed.
    private string Validate(NatureScatterer scatterer)
    {
        if (scatterer.prefabs == null || scatterer.prefabs.Length == 0)
        {
            return "Assign at least one prefab before scattering.";
        }

        bool hasAnyValidPrefab = false;
        foreach (GameObject prefab in scatterer.prefabs)
        {
            if (prefab != null) { hasAnyValidPrefab = true; break; }
        }
        if (!hasAnyValidPrefab)
        {
            return "Every entry in Prefabs is empty — assign at least one.";
        }

        if (scatterer.targetCount <= 0)
        {
            return "Target Count must be greater than 0.";
        }

        if (scatterer.minSpacing <= 0f)
        {
            return "Min Spacing must be greater than 0.";
        }

        return null;
    }

    private void Clear(NatureScatterer scatterer)
    {
        if (scatterer.container == null) return;

        Transform containerTransform = scatterer.container;

        // Copy children into a plain array first — destroying them while iterating the live
        // Transform would change childCount out from under the loop as we go.
        int childCount = containerTransform.childCount;
        Transform[] children = new Transform[childCount];
        for (int i = 0; i < childCount; i++)
        {
            children[i] = containerTransform.GetChild(i);
        }

        foreach (Transform child in children)
        {
            Undo.DestroyObjectImmediate(child.gameObject);
        }

        if (childCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(containerTransform.gameObject.scene);
        }
    }

    private void Scatter(NatureScatterer scatterer)
    {
        Clear(scatterer);

        if (scatterer.container == null)
        {
            GameObject containerGO = new GameObject(scatterer.containerName);
            Undo.RegisterCreatedObjectUndo(containerGO, "Create Scatter Container");
            containerGO.transform.SetParent(scatterer.transform, false);
            containerGO.transform.localPosition = Vector3.zero;

            Undo.RecordObject(scatterer, "Assign Scatter Container");
            scatterer.container = containerGO.transform;
            EditorUtility.SetDirty(scatterer);
        }

        // Build a flat (prefab, weight) list with nulls and non-positive weights filtered out,
        // so the weighted-pick step doesn't need to special-case bad entries on every attempt.
        List<GameObject> validPrefabs = new List<GameObject>();
        List<float> validWeights = new List<float>();
        bool weightsMatch = scatterer.weights != null && scatterer.weights.Length == scatterer.prefabs.Length;

        for (int i = 0; i < scatterer.prefabs.Length; i++)
        {
            GameObject prefab = scatterer.prefabs[i];
            if (prefab == null) continue;

            float weight = weightsMatch ? scatterer.weights[i] : 1f;
            if (weight <= 0f) continue;

            validPrefabs.Add(prefab);
            validWeights.Add(weight);
        }

        if (validPrefabs.Count == 0)
        {
            Debug.LogWarning("NatureScatterer: no usable prefabs with a positive weight — nothing to scatter.");
            return;
        }

        float totalWeight = 0f;
        foreach (float w in validWeights) totalWeight += w;

        // System.Random (not UnityEngine.Random) so it can be seeded independently of the
        // engine's global random state, keeping results reproducible run to run.
        System.Random random = new System.Random(scatterer.seed);

        // Spatial hash for fast neighbor lookups: grid cell size equals minSpacing, so any
        // already-placed point within minSpacing of a candidate can only live in the
        // candidate's own cell or one of its 8 neighbors — a 3x3 block — never further away.
        // This avoids an O(n^2) "check against every placed point" scan as counts grow into
        // the thousands.
        Dictionary<Vector2Int, List<Vector3>> spatialHash = new Dictionary<Vector2Int, List<Vector3>>();

        float minSpacingSqr = scatterer.minSpacing * scatterer.minSpacing;
        // Comparing cos(angle) instead of computing the angle itself avoids an Acos() call
        // per attempt — Vector3.Dot(normal, up) already IS the cosine of the slope angle
        // when both vectors are normalized (hit.normal always is).
        float maxSlopeCos = Mathf.Cos(scatterer.maxSlopeDegrees * Mathf.Deg2Rad);

        int placedCount = 0;
        int attempts = 0;
        int maxAttempts = scatterer.targetCount * 30;

        while (placedCount < scatterer.targetCount && attempts < maxAttempts)
        {
            attempts++;

            float x = scatterer.areaCenterXZ.x + ((float)random.NextDouble() - 0.5f) * scatterer.areaSizeXZ.x;
            float z = scatterer.areaCenterXZ.y + ((float)random.NextDouble() - 0.5f) * scatterer.areaSizeXZ.y;

            Vector3 rayOrigin = new Vector3(x, scatterer.raycastHeight, z);

            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, scatterer.raycastHeight * 2f, scatterer.groundMask))
            {
                continue;
            }

            if (hit.point.y < scatterer.minHeight || hit.point.y > scatterer.maxHeight)
            {
                continue;
            }

            float slopeCos = Vector3.Dot(hit.normal, Vector3.up);
            if (slopeCos < maxSlopeCos)
            {
                continue;
            }

            if (IsInsideAnyExclusionZone(scatterer, hit.point))
            {
                continue;
            }

            if (IsTooCloseToExistingPoint(spatialHash, hit.point, scatterer.minSpacing, minSpacingSqr))
            {
                continue;
            }

            GameObject prefab = PickWeightedPrefab(validPrefabs, validWeights, totalWeight, random);
            PlaceProp(scatterer, prefab, hit, random);

            AddToSpatialHash(spatialHash, hit.point, scatterer.minSpacing);
            placedCount++;
        }

        BigOakSetup.MakeRoom();
        EditorSceneManager.MarkSceneDirty(scatterer.gameObject.scene);
        Debug.Log($"NatureScatterer '{scatterer.name}': placed {placedCount}/{scatterer.targetCount} props in {attempts} attempts.");
    }

    private bool IsInsideAnyExclusionZone(NatureScatterer scatterer, Vector3 point)
    {
        if (scatterer.exclusionZones == null) return false;

        foreach (Collider zone in scatterer.exclusionZones)
        {
            if (zone == null) continue;

            Bounds bounds = zone.bounds;
            // Bounds.Expand grows the TOTAL size by the given amount (half on each side), so
            // doubling the padding here means each side actually grows by exclusionPadding.
            bounds.Expand(scatterer.exclusionPadding * 2f);

            if (bounds.Contains(point)) return true;
        }

        return false;
    }

    private bool IsTooCloseToExistingPoint(Dictionary<Vector2Int, List<Vector3>> spatialHash, Vector3 point, float minSpacing, float minSpacingSqr)
    {
        Vector2Int cell = GetCell(point, minSpacing);

        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                Vector2Int neighborCell = new Vector2Int(cell.x + dx, cell.y + dz);
                if (!spatialHash.TryGetValue(neighborCell, out List<Vector3> pointsInCell)) continue;

                foreach (Vector3 existing in pointsInCell)
                {
                    // Squared-distance comparison avoids a Sqrt() call per check.
                    if ((existing - point).sqrMagnitude < minSpacingSqr)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private void AddToSpatialHash(Dictionary<Vector2Int, List<Vector3>> spatialHash, Vector3 point, float minSpacing)
    {
        Vector2Int cell = GetCell(point, minSpacing);
        if (!spatialHash.TryGetValue(cell, out List<Vector3> pointsInCell))
        {
            pointsInCell = new List<Vector3>();
            spatialHash[cell] = pointsInCell;
        }
        pointsInCell.Add(point);
    }

    private Vector2Int GetCell(Vector3 point, float cellSize)
    {
        return new Vector2Int(Mathf.FloorToInt(point.x / cellSize), Mathf.FloorToInt(point.z / cellSize));
    }

    private GameObject PickWeightedPrefab(List<GameObject> prefabs, List<float> weights, float totalWeight, System.Random random)
    {
        double roll = random.NextDouble() * totalWeight;
        float cumulative = 0f;

        for (int i = 0; i < prefabs.Count; i++)
        {
            cumulative += weights[i];
            if (roll <= cumulative)
            {
                return prefabs[i];
            }
        }

        // Floating point rounding safety net — should be unreachable in practice.
        return prefabs[prefabs.Count - 1];
    }

    private void PlaceProp(NatureScatterer scatterer, GameObject prefab, RaycastHit hit, System.Random random)
    {
        // InstantiatePrefab (not Object.Instantiate) keeps the new object linked to its
        // source prefab, so it shows the blue prefab icon and can be edited/updated later
        // the same way any other prefab instance can.
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scatterer.container);
        Undo.RegisterCreatedObjectUndo(instance, "Scatter Prop");

        Vector3 position = hit.point - Vector3.up * scatterer.sinkIntoGround;

        // Start from the ground-alignment tilt (if any), then spin the prop around its own
        // trunk/vertical axis on top of that, so variety comes from spinning the prop itself
        // rather than from spinning it and THEN re-tilting (which would rotate around world Y
        // instead of the prop's own axis).
        Quaternion rotation = Quaternion.identity;
        if (scatterer.alignToGroundNormal)
        {
            Quaternion slopeRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            rotation = Quaternion.Slerp(Quaternion.identity, slopeRotation, scatterer.alignBlend);
        }

        float yawDegrees = (float)random.NextDouble() * 360f;
        rotation *= Quaternion.Euler(0f, yawDegrees, 0f);

        float uniformScale = Mathf.Lerp(scatterer.uniformScaleRange.x, scatterer.uniformScaleRange.y, (float)random.NextDouble());
        float verticalJitter = 1f + ((float)random.NextDouble() * 2f - 1f) * scatterer.extraVerticalScaleJitter;
        Vector3 scale = new Vector3(uniformScale, uniformScale * verticalJitter, uniformScale);

        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = scale;
    }
}
