using UnityEngine;

// The lighter: a click flips the lid open and lights the flame, another click closes it again. It
// gives a little warm light, also in the drifting fog of the night (see NightFog.shader).
// Trailhead > Setup Backpack And Items puts it on the prefab.
[DefaultExecutionOrder(80)] // after the hand has moved, so the light is never a frame behind
public class Lighter : ItemAction
{
    [Header("Light")]
    [Tooltip("How bright the flame lights the surroundings.")]
    public float brightness = 4f;

    [Tooltip("Meters that the light reaches.")]
    public float range = 10f;

    [Tooltip("0 = a perfectly steady flame.")]
    [Range(0f, 1f)] public float flicker = 0.22f;

    [Tooltip("How strongly it lights up the drifting fog around it.")]
    [Range(0f, 3f)] public float fogGlow = 0.4f;

    [Header("Lid")]
    public float openAngle = 122f;
    public float openTime = 0.16f, closeTime = 0.1f;

    [Header("Sounds")]
    public AudioClip openSound;
    public AudioClip flameSound, closeSound;
    [Range(0f, 1f)] public float volume = 0.6f;

    [Header("Parts")]
    public Transform lid;
    public Transform flame;
    public Light flameLight;
    [Tooltip("Shines on the lighter only. The other light would turn it white from so close.")]
    public Light bodyLight;

    private static readonly int GlowPlace = Shader.PropertyToID("_TrailheadFlame"), GlowColor = Shader.PropertyToID("_TrailheadFlameColor");
    private const float LightHeight = 0.22f; // above the flame, so the hand doesn't get all the light

    private AudioSource source;
    private bool open, lit;
    private float lidOpen;      // 0 to 1
    private float burning;      // 0 to 1
    private float flick;        // the little flick of the wrist, from 1 to 0
    private Vector3 lastPlace, drag;

    public bool IsLit => lit;
    public override byte State => (byte)(open ? 1 : 0);

    // In the hand of somebody else. The fog can only glow at one place, and that is for the player's own flame.
    public override void Show(byte state)
    {
        isElsewhere = true;
        if (state != State) Flip();
    }

    private bool isElsewhere;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        Show();
    }

    public override void Use(ItemHolder holder, bool pressed, bool down)
    {
        if (pressed) Flip();
    }

    private void Flip()
    {
        open = !open;
        flick = 1f;
        if (!open) lit = false;
        source.pitch = Random.Range(0.96f, 1.05f);
        source.PlayOneShot(open ? openSound : closeSound, volume);
    }

    public override void PutAway()
    {
        if (open) GameSound.PlayAt(closeSound, transform.position, volume * 0.7f, SoundKind.Objects);
        open = lit = false;
        lidOpen = burning = flick = 0f;
        HandShift = Vector3.zero;
        HandTurn = Quaternion.identity;
        Show();
    }

    // One place in the fog can glow at a time: the flame, or the lighter lying on the ground (ItemGlow).
    public static void LightFog(Vector3 place, Color color, float strength)
    {
        Shader.SetGlobalVector(GlowPlace, new Vector4(place.x, place.y, place.z, strength));
        Shader.SetGlobalColor(GlowColor, color.linear);
    }

    private void OnDisable()
    {
        if (flameLight.enabled && !isElsewhere) LightFog(Vector3.zero, Color.black, 0f);
    }

    private void Update()
    {
        lidOpen = Mathf.MoveTowards(lidOpen, open ? 1f : 0f, Time.deltaTime / (open ? openTime : closeTime));
        if (open && !lit && lidOpen >= 1f)
        {
            lit = true;
            source.PlayOneShot(flameSound, volume);
        }
        burning = Mathf.MoveTowards(burning, lit ? 1f : 0f, Time.deltaTime / (lit ? 0.22f : 0.06f));

        flick = Mathf.MoveTowards(flick, 0f, Time.deltaTime / 0.3f);
        float bend = Mathf.Sin(flick * flick * Mathf.PI);
        HandShift = new Vector3(0f, 0.025f, 0f) * bend;
        HandTurn = Quaternion.Euler(-6f * bend, 0f, (open ? -14f : 10f) * bend);
    }

    private void LateUpdate() => Show();

    private void Show()
    {
        // The lid goes a little too far and swings back.
        float swing = open ? lidOpen + 0.25f * Mathf.Sin(lidOpen * Mathf.PI) * lidOpen : lidOpen * lidOpen;
        lid.localRotation = Quaternion.Euler(0f, 0f, openAngle * swing);

        bool visible = burning > 0f;
        if (flame.gameObject.activeSelf != visible) flame.gameObject.SetActive(visible);
        bool wentOut = flameLight.enabled && !visible;
        flameLight.enabled = bodyLight.enabled = visible;
        if (!visible)
        {
            if (wentOut && !isElsewhere) LightFog(Vector3.zero, Color.black, 0f);
            lastPlace = flame.position;
            return;
        }

        // Slow breathing and quick trembling together look like a real flame.
        float time = Time.time;
        float noise = 0.6f * Mathf.PerlinNoise(time * 2.3f, 0.5f) + 0.4f * Mathf.PerlinNoise(time * 11f, 7.5f) - 0.5f;
        float strength = burning * (1f + 2f * flicker * noise);

        // It always points up, and lags behind when the hand moves.
        if (Time.deltaTime > 0f)
        {
            Vector3 speed = Vector3.ClampMagnitude((flame.position - lastPlace) / Time.deltaTime, 6f);
            drag = Vector3.Lerp(drag, speed * 0.13f, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }
        lastPlace = flame.position;
        flame.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.up - drag);
        flame.localScale = new Vector3(burning, burning * (1f + 0.5f * noise), burning);

        flameLight.transform.position = flame.position + Vector3.up * LightHeight;
        flameLight.intensity = brightness * strength;
        flameLight.range = range;
        bodyLight.transform.position = flame.position + transform.rotation * new Vector3(0f, 0.12f, -0.16f);
        bodyLight.intensity = 0.045f * strength;
        if (!isElsewhere) LightFog(flame.position, flameLight.color, fogGlow * strength);
    }
}
