using UnityEngine;

// Somebody else on the trail: the same figure as the player, seen from outside. He is only what is told about him (HikerState):
// no camera, no keys, nothing to bump into, and nothing that is saved. Whoever makes him sets Source, which fills in the state
// of every frame.
public class OtherHiker : Hiker
{
    public delegate void Teller(ref HikerState state);
    public Teller Source { get; set; }

    private const float StepVolume = 0.8f, Near = 1.5f, Far = 28f, PackSize = 0.56f;
    private static readonly Vector3 PackPlace = new Vector3(0f, 0f, -0.05f);

    private PlayerSettings.FigureColor color;
    private Transform eyes, things;     // things = where new items are made while they are still switched off
    private BagLayout bag;
    private FootstepSystem steps;
    private ItemHand hand;
    private PlayerBody body;
    private AudioSource feet, mouth;
    private AudioClip lastStep;
    private float feetBelow, eyesHigh;
    private byte item, throws;

    public override bool IsSeenFromInside => false;
    public override PlayerSettings.FigureColor Color => color;
    public override Transform Eyes => eyes;
    public override float FeetBelow => feetBelow;
    public override ItemHand Hand => hand;
    public PlayerBody Body => body;

    // As large as 'like', the player at this computer.
    public static OtherHiker Make(PlayerMovement like, PlayerSettings.FigureColor color)
    {
        OtherHiker made = new GameObject("Other Hiker").AddComponent<OtherHiker>();
        LocalHiker me = LocalHiker.Of(like);
        made.color = color;
        made.feetBelow = me.FeetBelow;
        made.eyesHigh = like.GetComponentInChildren<CameraController>().RestingEyes.y;
        made.bag = like.GetComponent<Inventory>().bag;
        made.steps = like.GetComponent<FootstepSystem>();
        made.eyes = new GameObject("Eyes").transform;
        made.eyes.SetParent(made.transform, false);
        made.things = new GameObject("Things").transform;
        made.things.gameObject.SetActive(false);
        made.things.SetParent(made.transform, false);
        made.hand = new ItemHand(made);

        made.feet = made.MakeSource("Steps", -made.feetBelow, SoundKind.Steps);
        made.mouth = made.MakeSource("Voice", made.eyesHigh - 0.1f, SoundKind.Voice);

        made.body = PlayerBody.AddTo(made, PlayerSettings.Figure.HixzFigure);
        made.WearBackpack();
        made.body.Stepped += runs => made.Step(runs, 1f);
        made.body.Landed += () => made.Step(false, 1.2f);
        return made;
    }

    // The real one, in place of the plain shape that is only made for a shadow. Its opening is away from him.
    private void WearBackpack()
    {
        GameObject real = PlayerSettings.Current.backpack;
        PlayerFigure figure = body.GetComponentInChildren<PlayerFigure>(true);
        if (real == null || figure == null) return;
        foreach (Renderer plain in figure.pack.GetComponentsInChildren<Renderer>(true)) plain.enabled = false;
        Transform worn = new GameObject("Real Backpack").transform;
        worn.SetParent(figure.pack, false);
        worn.localPosition = PackPlace;
        worn.localRotation = Quaternion.Euler(0f, 180f, 0f);
        worn.localScale = Vector3.one * PackSize;
        foreach (MeshRenderer part in real.GetComponentsInChildren<MeshRenderer>(true))
        {
            GameObject copy = new GameObject(part.name);
            copy.transform.SetParent(worn, false);
            copy.transform.localPosition = real.transform.InverseTransformPoint(part.transform.position);
            copy.transform.localRotation = Quaternion.Inverse(real.transform.rotation) * part.transform.rotation;
            copy.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            copy.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
        }
    }

    private AudioSource MakeSource(string name, float height, SoundKind kind)
    {
        AudioSource source = new GameObject(name).AddComponent<AudioSource>();
        source.transform.SetParent(transform, false);
        source.transform.localPosition = Vector3.up * height;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = Near;
        source.maxDistance = Far;
        source.SetKind(kind);
        return source;
    }

    // A recorded line, from where he is.
    public void Speak(AudioClip line) => mouth.PlayOneShot(line, PlayerVoice.Current.volume);

    public void SetColor(PlayerSettings.FigureColor to)
    {
        if (color == to) return;
        color = to;
        body.Paint();
    }

    public override void Read()
    {
        Source?.Invoke(ref now);
        transform.SetPositionAndRotation(now.position, Quaternion.Euler(0f, now.yaw, 0f));
        eyes.localPosition = Vector3.up * eyesHigh;
        eyes.localRotation = Quaternion.Euler(now.pitch, 0f, 0f);
        ShowItem();
    }

    // A copy of what he holds, for the eyes only. The real one is in his own game.
    private void ShowItem()
    {
        if (now.item != item)
        {
            if (hand.Item != null) Destroy(hand.Item.gameObject);
            hand.LetGo(now.item == 0 && now.throws != throws);
            item = now.item;
            ThrowableItem prefab = item != 0 ? bag.WithNumber(item) : null;
            if (prefab != null) hand.Take(Copy(prefab));
        }
        throws = now.throws;
        if (hand.Action != null) hand.Action.Show(now.itemState);
    }

    private ThrowableItem Copy(ThrowableItem prefab)
    {
        ThrowableItem copy = Instantiate(prefab, things);
        copy.name = prefab.name + " of the other hiker";
        copy.enabled = false; // so nothing looks for it, picks it up or saves it
        copy.transform.position = transform.position;
        copy.transform.SetParent(transform, true);
        copy.Hold();
        return copy;
    }

    private void Step(bool runs, float loudness)
    {
        if (!now.isThere) return;
        SurfaceType.Surface surface = SurfaceType.Surface.Default;
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, feetBelow + 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.TryGetComponent(out SurfaceType type)) surface = type.surface;
        steps.PlayFor(feet, surface, runs, loudness * StepVolume, ref lastStep);
    }

    private void OnDisable()
    {
        now.isThere = false;
    }
}
