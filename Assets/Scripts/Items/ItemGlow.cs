using UnityEngine;

// Makes an item lying on the ground glow, with a soft light just above it, so it is easy to find.
// While the player carries it, only the weak glow of its own material is left.
[RequireComponent(typeof(ThrowableItem))]
public class ItemGlow : MonoBehaviour
{
    public Light glow;

    [Tooltip("How brightly the item itself shines on the ground.")]
    [ColorUsage(false, true)] public Color shine = new Color(2.6f, 1.4f, 0.55f);

    [Tooltip("Meters above the item.")]
    public float height = 0.35f;

    [Tooltip("How much it slowly brightens and dims. 0 = steady.")]
    [Range(0f, 1f)] public float pulse = 0.25f;

    private ThrowableItem item;
    private Renderer[] body;
    private MaterialPropertyBlock shining;
    private float brightness;

    private void Awake()
    {
        item = GetComponent<ThrowableItem>();
        brightness = glow.intensity;
        body = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.sharedMaterial.IsKeywordEnabled("_EMISSION"));
        shining = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        glow.enabled = !item.IsHeld;
        if (item.IsHeld)
        {
            foreach (Renderer part in body) part.SetPropertyBlock(null);
            return;
        }

        float strength = 1f + pulse * Mathf.Sin(Time.time * 2f);
        glow.transform.position = transform.position + Vector3.up * height;
        glow.intensity = brightness * strength;
        shining.SetColor("_EmissionColor", shine * strength);
        foreach (Renderer part in body) part.SetPropertyBlock(shining);
    }
}
