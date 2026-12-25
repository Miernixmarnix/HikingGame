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

    [Tooltip("On = the glow is gone for good once the player has picked it up.")]
    public bool onlyUntilTaken;

    [Tooltip("Parts that keep their own colors, like a badge with a picture.")]
    public Renderer[] steady = new Renderer[0];

    [Tooltip("How strongly it lights up the drifting fog of the night around it. 0 = not at all.")]
    [Range(0f, 5f)] public float fogGlow;

    private bool shines = true;
    private ThrowableItem item;
    private Renderer[] body;
    private MaterialPropertyBlock shining;
    private float brightness;

    private void Awake()
    {
        item = GetComponent<ThrowableItem>();
        brightness = glow.intensity;
        body = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.sharedMaterial != null && r.sharedMaterial.IsKeywordEnabled("_EMISSION") && System.Array.IndexOf(steady, r) < 0);
        shining = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        bool wanted = !item.IsHeld && !(onlyUntilTaken && item.WasTaken);
        if (!wanted)
        {
            if (shines) StopShining();
            return;
        }
        shines = glow.enabled = true;

        float strength = 1f + pulse * Mathf.Sin(Time.time * 2f);
        glow.transform.position = transform.position + Vector3.up * height;
        glow.intensity = brightness * strength;
        shining.SetColor("_EmissionColor", shine * strength);
        foreach (Renderer part in body) part.SetPropertyBlock(shining);
        if (fogGlow > 0f) Lighter.LightFog(glow.transform.position, glow.color, fogGlow * strength);
    }

    private void OnDisable() => StopShining();

    private void StopShining()
    {
        shines = glow.enabled = false;
        foreach (Renderer part in body) part.SetPropertyBlock(null);
        if (fogGlow > 0f) Lighter.LightFog(Vector3.zero, Color.black, 0f);
    }
}
