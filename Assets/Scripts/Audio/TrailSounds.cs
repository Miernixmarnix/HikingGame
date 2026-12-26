using UnityEngine;

// The birds, creaking branches and rustling leaves of Aruba. In the morning many birds sing, and at night none. On the
// spooky trail they stop where the trees close above the path. Then there is only wind, a branch that creaks somewhere,
// and now and then a rustle in the bushes. The tools under Trailhead > Aruba make it.
public class TrailSounds : MonoBehaviour
{
    [Tooltip("Only on the spooky trail.")]
    public TrailMood mood;
    public DayClock day;
    public AmbienceDirector ambience;
    public Transform player;

    [Tooltip("How many times more often the birds sing at six in the morning.")]
    [Range(1f, 6f)] public float morningBirds = 2f;

    [Tooltip("A bird or two, only in the open parts.")]
    public Sounds birds = new Sounds { volume = 0.3f, pause = new Vector2(12f, 30f), distance = new Vector2(12f, 22f), height = 4f };
    public Sounds creaks = new Sounds { volume = 0.5f, pause = new Vector2(11f, 26f), distance = new Vector2(5f, 11f), height = 3f };
    public Sounds rustles = new Sounds { volume = 0.4f, pause = new Vector2(16f, 38f), distance = new Vector2(3.5f, 7f), height = 0.5f };

    [Tooltip("Part of the usual volume of the birds and the wind around the player: in the open, and under the darkest trees.")]
    public Vector2 aroundVolume = new Vector2(0.8f, 0.6f);

    [System.Serializable]
    public class Sounds
    {
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume;
        [Tooltip("Seconds between two of them.")] public Vector2 pause;
        [Tooltip("Meters from the player, and above the ground.")] public Vector2 distance;
        public float height;

        [System.NonSerialized] public AudioSource source;
        [System.NonSerialized] public float next;
        [System.NonSerialized] public AudioClip last;
    }

    private void Start()
    {
        foreach (Sounds one in new[] { birds, creaks, rustles })
        {
            one.source = new GameObject("Trail Sound").AddComponent<AudioSource>();
            one.source.transform.SetParent(transform, false);
            one.source.SetKind(one == birds ? SoundKind.Birds : SoundKind.Nature);
            one.source.playOnAwake = false;
            one.source.spatialBlend = 0.9f;
            one.source.minDistance = 3f;
            one.source.maxDistance = 40f;
            one.source.dopplerLevel = 0f;
            one.next = Time.time + Random.Range(one.pause.x, one.pause.y) * (one == birds ? 0.2f : 0.6f);
        }
    }

    private void Update()
    {
        float shade = mood != null ? mood.Shade : 0f;
        if (mood != null)
        {
            // The birds are in the bed for sheltered places, and the wind in the one for open places.
            ambience.SetExposureOverride(Mathf.Max(Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.2f, 0.75f, shade)), Mathf.Lerp(0.35f, 1f, mood.Airy * 1.2f)), 3f);
            ambience.masterVolume = Mathf.Lerp(aroundVolume.x, aroundVolume.y, shade) * Mathf.Lerp(1f, 1.25f, mood.Airy);
        }

        // At night the birds sleep.
        float early = Mathf.InverseLerp(5f, 5.6f, day.Hour) * Mathf.InverseLerp(9.5f, 7f, day.Hour);
        TryPlay(birds, Mathf.InverseLerp(0.4f, 0.15f, shade) * day.Daylight, Mathf.Lerp(1f, morningBirds, early));
        TryPlay(creaks, Mathf.InverseLerp(0.25f, 0.7f, shade));
        TryPlay(rustles, Mathf.Lerp(0.35f, 1f, shade));
    }

    private void TryPlay(Sounds one, float amount, float often = 1f)
    {
        if (Time.time < one.next) return;
        one.next = Time.time + Random.Range(one.pause.x, one.pause.y) / often;
        AudioClip clip = RandomAudioUtility.PickRandomExcluding(one.clips, one.last);
        if (clip == null || amount <= 0.05f) return;
        one.last = clip;
        float around = Random.Range(0f, Mathf.PI * 2f);
        one.source.transform.position = player.position + new Vector3(Mathf.Sin(around), 0f, Mathf.Cos(around)) * Random.Range(one.distance.x, one.distance.y) + Vector3.up * one.height;
        one.source.clip = clip;
        one.source.volume = one.volume * amount * Random.Range(0.7f, 1f);
        one.source.pitch = Random.Range(0.88f, 1.1f);
        one.source.Play();
    }
}
