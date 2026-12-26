using UnityEngine;

// Light rain now and then, at any time of the day or night. A shower fades in, lasts half a minute to
// a minute, and fades out again. The drops, the sound, the light and the fog all follow Amount; light
// and fog go through DayNightCycle, so the time of day and the rain never fight about them.
// Everything stands still while the Escape menu is open. Trailhead > Setup Rain adds this object.
public class Rain : MonoBehaviour
{
    [Header("When")]
    [Tooltip("Seconds of dry weather between two showers, at least and at most.")]
    [Min(0f)] public float minGap = 120f;
    [Min(0f)] public float maxGap = 300f;

    [Tooltip("Seconds that a shower lasts, at least and at most. Fading in and out is part of it.")]
    [Min(5f)] public float minLength = 30f;
    [Min(5f)] public float maxLength = 60f;

    [Tooltip("Seconds that fading in takes, and fading out too.")]
    [Range(1f, 15f)] public float fade = 8f;

    [Header("How")]
    [Tooltip("How many drops fall. 0.5 = light rain.")]
    [Range(0f, 1f)] public float intensity = 0.5f;

    [Tooltip("Loudness of the rain. The volume in the settings menu comes on top.")]
    [Range(0f, 1f)] public float volume = 0.35f;

    [Header("Set by Trailhead > Setup Rain")]
    public DayNightCycle dayNight;
    public AudioSource sound;
    public Material material;

    private const int Drops = 1100;

    private static readonly int AmountId = Shader.PropertyToID("_RainAmount"), TimeId = Shader.PropertyToID("_RainTime");

    // 0 = dry, 1 = the shower is at its strongest.
    public float Amount { get; private set; }
    public bool IsRaining => length > 0f;

    private float wait, length, time;
    private Mesh mesh;
    private MaterialPropertyBlock block;

    private void OnEnable()
    {
        block ??= new MaterialPropertyBlock();
        if (mesh == null) mesh = MakeDrops();
        StopNow();
        sound.SetKind(SoundKind.Nature);
    }

    private void OnDisable()
    {
        StopNow();
        if (dayNight != null) dayNight.Rain = 0f;
    }

    private void OnDestroy() => Destroy(mesh);

    // For testing: the button in the Inspector calls these while playing.
    public void StartShower()
    {
        length = Random.Range(minLength, Mathf.Max(minLength, maxLength));
        time = 0f;
    }

    public void StopNow()
    {
        length = time = Amount = 0f;
        wait = Random.Range(minGap, Mathf.Max(minGap, maxGap));
        if (sound != null) sound.Stop();
    }

    private void Update()
    {
        // deltaTime is 0 while the Escape menu is open, so the drops hang still and the shower waits.
        if (!IsRaining)
        {
            wait -= Time.deltaTime;
            if (wait <= 0f) StartShower();
        }
        else
        {
            time += Time.deltaTime;
            float slope = Mathf.Min(fade, length * 0.5f);
            Amount = Mathf.SmoothStep(0f, 1f, Mathf.Min(time, length - time) / slope);
            if (time >= length) StopNow();
        }

        if (dayNight != null) dayNight.Rain = Amount * Mathf.InverseLerp(0f, 0.5f, intensity);
        PlaySound();
        if (Amount > 0f) Draw();
    }

    private void PlaySound()
    {
        if (sound == null) return;
        sound.volume = Amount * volume;
        bool audible = Amount > 0f && !PauseMenu.IsPaused;
        if (audible && !sound.isPlaying) sound.Play();
        else if (!audible && sound.isPlaying) sound.Pause();
    }

    private void Draw()
    {
        if (material == null) return;
        block.SetFloat(AmountId, Amount * intensity);
        block.SetFloat(TimeId, time);
        // The shader puts the drops around the camera, so the mesh itself is always in view.
        RenderParams how = new RenderParams(material) { matProps = block, worldBounds = new Bounds(Vector3.zero, Vector3.one * 10000f), layer = gameObject.layer };
        Graphics.RenderMesh(how, mesh, 0, Matrix4x4.identity);
    }

    private static Mesh MakeDrops()
    {
        System.Random random = new System.Random(5);
        Vector3[] places = new Vector3[Drops * 4];
        Vector2[] corners = new Vector2[Drops * 4], extra = new Vector2[Drops * 4];
        int[] triangles = new int[Drops * 6];
        for (int i = 0; i < Drops; i++)
        {
            Vector3 place = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
            Vector2 number = new Vector2((i + 0.5f) / Drops, 0.85f + 0.3f * (float)random.NextDouble());
            for (int k = 0; k < 4; k++)
            {
                places[i * 4 + k] = place;
                extra[i * 4 + k] = number;
            }
            // A long diamond, widest near the bottom.
            corners[i * 4] = new Vector2(0f, 0f);
            corners[i * 4 + 1] = new Vector2(-1f, 0.2f);
            corners[i * 4 + 2] = new Vector2(1f, 0.2f);
            corners[i * 4 + 3] = new Vector2(0f, 1f);
            new[] { i * 4, i * 4 + 1, i * 4 + 2, i * 4 + 1, i * 4 + 3, i * 4 + 2 }.CopyTo(triangles, i * 6);
        }
        Mesh result = new Mesh { name = "Raindrops", hideFlags = HideFlags.DontSave, vertices = places, uv = corners, uv2 = extra, triangles = triangles };
        result.UploadMeshData(true);
        return result;
    }
}
