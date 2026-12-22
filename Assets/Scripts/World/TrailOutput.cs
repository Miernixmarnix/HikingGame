using System.Collections.Generic;
using UnityEngine;

// Sits on the generated "Trail_Output" object. TrailBuilder (Editor only) fills it in, so it
// knows exactly what to put back when the trail is rebuilt or removed.
public class TrailOutput : MonoBehaviour
{
    [Tooltip("The trail markers. Hidden while playing, because they are solid cubes standing on the path. They are never changed in the Editor.")]
    public GameObject markers;

    [Tooltip("Trees and rocks switched off because they stood on the path. Trailhead > Remove Trail switches them back on.")]
    public List<GameObject> disabledProps = new List<GameObject>();

    [Tooltip("Middle of the path from start to end, in world space. Drawn as a line when this object is selected.")]
    public List<Vector3> route = new List<Vector3>();

    private void Awake()
    {
        if (markers != null) markers.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = 0; i + 1 < route.Count; i++) Gizmos.DrawLine(route[i] + Vector3.up * 0.3f, route[i + 1] + Vector3.up * 0.3f);
    }
}
