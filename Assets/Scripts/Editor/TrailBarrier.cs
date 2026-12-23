using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Invisible walls around the last stretch of the trail, so the player can look over the edge of
// the mountain but never fall off it. TrailBuilder calls this, so the walls always fit the trail.
//
// The player may go wherever it is close enough to the path and not far below it. The walls follow
// the outline of that area. Select "Summit Walls" in the Scene view to see them.
public static class TrailBarrier
{
    private const float MaxDistance = 4.5f; // meters from the middle of the path
    private const float MaxDrop = 2.2f;     // meters below the path, which is where a cliff begins
    private const float MinDistance = 1.3f; // the path itself always stays free
    private const float Cell = 0.5f;
    private const float WallHeight = 8f;

    private const int IgnoreRaycastLayer = 2; // still solid, but invisible to ground checks and item pickup

    public static void Build(List<Vector3> route, Vector3 bridgeStart, float bridgeHalfWidth, Transform parent, int groundMask)
    {
        Vector3 min = route[0], max = route[0];
        foreach (Vector3 p in route) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        float margin = MaxDistance + Cell * 3f;
        Vector2 origin = new Vector2(min.x - margin, min.z - margin);
        int columns = Mathf.CeilToInt((max.x - min.x + margin * 2f) / Cell) + 1;
        int rows = Mathf.CeilToInt((max.z - min.z + margin * 2f) / Cell) + 1;

        // Positive where the player may be, negative outside.
        float[,] free = new float[columns, rows];
        float[,] ground = new float[columns, rows];
        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                Vector2 p = origin + new Vector2(x, z) * Cell;
                float nearest = float.PositiveInfinity, pathHeight = 0f;
                foreach (Vector3 point in route)
                {
                    float distance = Vector2.Distance(p, new Vector2(point.x, point.z));
                    if (distance < nearest) { nearest = distance; pathHeight = point.y; }
                }

                bool hasGround = Physics.Raycast(new Vector3(p.x, 1000f, p.y), Vector3.down, out RaycastHit hit, 2000f, groundMask, QueryTriggerInteraction.Ignore);
                ground[x, z] = hasGround ? hit.point.y : min.y - 20f;
                float height = (ground[x, z] - (pathHeight - MaxDrop)) / MaxDrop;
                float near = (MaxDistance - nearest) / MaxDistance;
                free[x, z] = Mathf.Max(Mathf.Min(near, height), (MinDistance - nearest) / MaxDistance);
            }
        }

        Vector3 bridgeDirection = Vector3.ProjectOnPlane(route[0] - bridgeStart, Vector3.up).normalized;
        TrailBuilder.FlatMesh walls = new TrailBuilder.FlatMesh();
        for (int x = 0; x + 1 < columns; x++)
        {
            for (int z = 0; z + 1 < rows; z++)
            {
                // Two triangles per square, so the outline can never be ambiguous.
                AddWall(walls, route, bridgeDirection, bridgeHalfWidth, free, ground, origin, new Vector2Int(x, z), new Vector2Int(x + 1, z), new Vector2Int(x + 1, z + 1));
                AddWall(walls, route, bridgeDirection, bridgeHalfWidth, free, ground, origin, new Vector2Int(x, z), new Vector2Int(x + 1, z + 1), new Vector2Int(x, z + 1));
            }
        }

        AddWalls(parent, "Summit Walls (invisible)", TrailBuilder.SaveMesh(walls, "TrailSummitWalls"));
    }

    // Used for the sides of the bridge too.
    public static void AddWalls(Transform parent, string name, Mesh mesh)
    {
        GameObject go = new GameObject(name) { layer = IgnoreRaycastLayer };
        go.transform.SetParent(parent, false);
        MeshCollider collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        // Without this the player would stick to the wall when walking against it.
        collider.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(KitPrefabBuilder.PropPhysicsMaterialPath);
    }

    private static void AddWall(TrailBuilder.FlatMesh walls, List<Vector3> route, Vector3 bridgeDirection, float bridgeHalfWidth, float[,] free, float[,] ground, Vector2 origin, params Vector2Int[] corners)
    {
        List<Vector3> crossings = new List<Vector3>();
        for (int i = 0; i < 3; i++)
        {
            Vector2Int a = corners[i], b = corners[(i + 1) % 3];
            float fa = free[a.x, a.y], fb = free[b.x, b.y];
            if (fa > 0f == fb > 0f) continue;
            Vector2 p = origin + Vector2.Lerp(a, b, fa / (fa - fb)) * Cell;
            crossings.Add(new Vector3(p.x, Mathf.Max(ground[a.x, a.y], ground[b.x, b.y]), p.y));
        }
        if (crossings.Count != 2) return;

        Vector3 from = crossings[0], to = crossings[1];
        // The bridge comes in through the wall here, and closes its own sides.
        Vector3 middle = (from + to) * 0.5f;
        Vector3 fromBridge = middle - route[0];
        float ahead = Vector3.Dot(fromBridge, bridgeDirection);
        float aside = Mathf.Abs(Vector3.Dot(fromBridge, Vector3.Cross(Vector3.up, bridgeDirection)));
        if (ahead < 0f && aside < bridgeHalfWidth) return;

        Vector3[] wall = { from + Vector3.down * 4f, to + Vector3.down * 4f, to + Vector3.up * WallHeight, from + Vector3.up * WallHeight };
        Vector3 normal = Vector3.Cross(to - from, Vector3.up);
        // Solid from both sides.
        walls.AddPolygon(wall, normal, Vector2.zero);
        walls.AddPolygon(wall, -normal, Vector2.zero);
    }
}
