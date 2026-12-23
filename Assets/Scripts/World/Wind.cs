using UnityEngine;

// The wind in this scene. The grass, trees, bushes and ferns all move with it, through their shaders.
// Trailhead > Setup Moving Trees and Trailhead > Grow Grass add this object.
[ExecuteAlways]
public class Wind : MonoBehaviour
{
    private static readonly int WindId = Shader.PropertyToID("_TrailheadWind");

    [Tooltip("Where the wind blows to, in degrees. 0 = +Z, 90 = +X.")]
    [Range(0f, 360f)] public float direction = 60f;

    [Tooltip("0 = nothing moves, 1 = a normal breeze.")]
    [Range(0f, 3f)] public float strength = 1f;

    [Tooltip("How quickly everything sways and how fast the gusts pass by.")]
    [Range(0.1f, 3f)] public float speed = 1f;

    private void OnEnable() => Apply();
    private void OnValidate() => Apply();
    private void OnDisable() => Shader.SetGlobalVector(WindId, new Vector4(1f, 0f, 0f, 1f));

    // Call this after changing a value from another script.
    public void Apply()
    {
        if (!isActiveAndEnabled) return;
        float angle = direction * Mathf.Deg2Rad;
        Shader.SetGlobalVector(WindId, new Vector4(Mathf.Sin(angle), Mathf.Cos(angle), strength, speed));
    }
}
