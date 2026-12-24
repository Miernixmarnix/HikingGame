using System.Collections.Generic;
using UnityEngine;

// Sits on the generated "StartForest" object. StartForestBuilder (Editor only) fills it in, so the
// other Trailhead tools know where the back path runs.
public class StartForestOutput : MonoBehaviour
{
    [Tooltip("Middle of the path behind the starting spot, up to its dead end, in world space. Drawn as a line when this object is selected.")]
    public List<Vector3> backPath = new List<Vector3>();

    [Tooltip("Trees and plants switched off to open the way from the start to the main trail.")]
    public List<GameObject> clearedProps = new List<GameObject>();

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = 0; i + 1 < backPath.Count; i++) Gizmos.DrawLine(backPath[i] + Vector3.up * 0.3f, backPath[i + 1] + Vector3.up * 0.3f);
    }
}
