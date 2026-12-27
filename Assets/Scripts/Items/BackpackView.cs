using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// The open backpack in the middle of the screen, with the real items in their places. It slides up from below,
// opens its lid, and can be turned all the way round. It is not in the world: it is drawn into a picture of its own
// that lies over the game, with its own light. InventoryUI decides what happens to the items; this shows it, and
// tells which item is under the hand. Where the items go is on the prefab (see BagLayout).
// Trailhead > Setup Backpack And Items makes and wires it.
public class BackpackView : MonoBehaviour
{
    public BagLayout bagPrefab;
    public Material itemMaterial;
    public RawImage picture;

    [Header("Opening")]
    [Tooltip("Higher = the bag slides up faster. 13 takes a little under half a second.")]
    public float slideSpeed = 13f;
    [Tooltip("1 = stops exactly in place. Lower = goes a little too far and settles.")]
    [Range(0.4f, 1f)] public float slideSettle = 0.78f;
    [Tooltip("Seconds in which the bag drops out of view. It goes faster and faster.")]
    [Range(0.1f, 1f)] public float closeTime = 0.26f;
    public float lidSpeed = 15f;
    [Range(0.4f, 1f)] public float lidSettle = 0.62f;

    [Header("View")]
    [Tooltip("Meters from the bag. Smaller = the bag is larger on screen.")]
    public float distance = 4.9f;
    [Tooltip("The height on the bag that is in the middle of the screen, in meters.")]
    public float middle = 0.6f;
    [Tooltip("Degrees that the player looks down on it.")]
    public float lookDown = 37f;
    [Tooltip("How it always opens: degrees turned away from straight ahead.")]
    public float startTurn = 27f;

    [Header("Turning")]
    [Tooltip("Degrees for dragging across a quarter of the height of the screen.")]
    public float turnSpeed = 95f;
    [Tooltip("Lower = the bag feels heavier.")]
    public float turnFollow = 13f;
    [Tooltip("How quickly it comes to a stop after letting go.")]
    public float turnStop = 4.5f;
    [Tooltip("How far it can be tilted back and toward the player, in degrees.")]
    public Vector2 tiltLimits = new Vector2(-24f, 26f);

    [Header("Items")]
    [Tooltip("How quickly items grow, come out and go back.")]
    public float itemSpeed = 13f;
    [Tooltip("How far beside a thin item the hand may be, in units of a 1080 high screen.")]
    public float reach = 15f;

    [Header("Light")]
    public Color keyLight = new Color(1f, 0.93f, 0.82f) * 0.95f;
    public Color skyLight = new Color(0.5f, 0.53f, 0.58f), groundLight = new Color(0.27f, 0.23f, 0.21f), fillLight = new Color(0.13f, 0.17f, 0.22f);
    [Tooltip("For the whole picture. A little lower at night.")]
    [Range(0.2f, 1.5f)] public float brightness = 1f;

    private const float FieldOfView = 22f, BagHeight = 1.06f;
    private const int ShadowSize = 1024, TallestPicture = 1440;

    private static readonly int ShadowMap = Shader.PropertyToID("_BagShadow"), ShadowMatrix = Shader.PropertyToID("_BagShadowMatrix"), ShadowPixel = Shader.PropertyToID("_BagShadowSize"),
        Key = Shader.PropertyToID("_BagKey"), KeyColor = Shader.PropertyToID("_BagKeyColor"), Sky = Shader.PropertyToID("_BagSky"), Ground = Shader.PropertyToID("_BagGround"), Fill = Shader.PropertyToID("_BagFill"),
        Shade = Shader.PropertyToID("_Shade");

    // One item as it is shown.
    private class Shown
    {
        public ThrowableItem Item;
        public BagLayout.Place Place;
        public BagModel Model;
        public int Spot;                // -1 = there are more than can be seen
        public float Hover, Carried;    // 0 to 1
        public Vector3 HandPlace;       // while it is carried, and where it comes back from
        public float HandSize;
        public Vector3 Swing;
        public Matrix4x4 Now;
        public Vector3 FlyTo;
        public float FlyLeft = -1f;     // seconds until it has arrived in the hotbar
    }

    private readonly List<Shown> all = new List<Shown>();
    private BagLayout bag;
    private BagModel body, lid;
    private Quaternion lidRest;
    private CommandBuffer commands;
    private RenderTexture target, shadow;
    private MaterialPropertyBlock look;

    private bool open;
    private bool visible;
    private float below, belowRate;     // meters under its place in the middle of the screen
    private float wayOut = 1f;          // meters from there until nothing of it can be seen
    private float lidOpen, lidRate;
    private float turn, wantedTurn, turnRate, tilt, wantedTilt;
    private Matrix4x4 bagPlace;
    private Vector3 eye;
    private Quaternion eyeTurn;
    private ThrowableItem carried;

    // 0 = below the screen, 1 = in the middle.
    public float Slide => Mathf.Clamp01(1f - below / wayOut);
    public bool IsVisible => visible;
    public ThrowableItem Hovered { get; private set; }

    private void Awake()
    {
        bag = Instantiate(bagPrefab, transform);
        bag.gameObject.SetActive(false);    // only for its shape
        body = new BagModel(bag.body.transform, false);
        lid = new BagModel(bag.lid.transform, false);
        lidRest = bag.lid.transform.localRotation;
        commands = new CommandBuffer { name = "Backpack" };
        look = new MaterialPropertyBlock();
        picture.enabled = false;
    }

    private void OnDestroy()
    {
        LetGoOfPictures();
        commands?.Release();
    }

    private void LetGoOfPictures()
    {
        picture.texture = null;
        picture.enabled = false;
        if (target != null) { target.Release(); Destroy(target); }
        if (shadow != null) { shadow.Release(); Destroy(shadow); }
        target = shadow = null;
    }

    public void Open()
    {
        if (!IsVisible)
        {
            turn = wantedTurn = startTurn;
            tilt = wantedTilt = turnRate = 0f;
            // Right under the edge of the screen, so it comes into view at once.
            lidOpen = lidRate = below = belowRate = 0f;
            PlaceBag();
            foreach (Shown shown in all) shown.Now = Pose(shown);
            below = wayOut = Mathf.Max(MetersInView(), 0.1f);
        }
        else
        {
            // Back to the usual view the short way.
            wantedTurn = turn + Mathf.DeltaAngle(turn, startTurn);
            wantedTilt = turnRate = 0f;
        }
        open = visible = true;
    }

    public void Close()
    {
        if (open) wayOut = Mathf.Max(MetersInView() + below, 0.1f);
        open = false;
        Hovered = carried = null;
    }

    // ------------------------------------------------------------------
    // Items
    // ------------------------------------------------------------------

    // Shows exactly these on the bag. New ones appear in their place, or come from the hand if they were carried.
    public void Show(IReadOnlyList<ThrowableItem> packed)
    {
        all.RemoveAll(s => s.FlyLeft < 0f && s.Item != carried && !Contains(packed, s.Item));
        foreach (ThrowableItem item in packed)
        {
            Shown shown = all.Find(s => s.Item == item && s.FlyLeft < 0f);
            if (shown == null && bag.For(item) != null) all.Add(shown = Make(item));
            if (shown != null && shown.Spot < 0) shown.Spot = FreeSpot(shown);
        }
    }

    private static bool Contains(IReadOnlyList<ThrowableItem> list, ThrowableItem item)
    {
        foreach (ThrowableItem other in list) if (other == item) return true;
        return false;
    }

    private Shown Make(ThrowableItem item) => new Shown { Item = item, Place = bag.For(item), Model = BagModel.Of(bag.PrefabOf(item)), Spot = -1 };

    private int FreeSpot(Shown shown)
    {
        for (int i = 0; i < shown.Place.spots.Length; i++)
        {
            if (!all.Exists(s => s != shown && s.Place == shown.Place && s.Spot == i && s.FlyLeft < 0f)) return i;
        }
        return -1;
    }

    // From now on it follows the hand. 'from' is where it comes from when it is not on the bag.
    public void Carry(ThrowableItem item, Vector2 from)
    {
        carried = item;
        Shown shown = all.Find(s => s.Item == item && s.FlyLeft < 0f);
        if (shown == null)
        {
            if (bag.For(item) == null) return;
            all.Add(shown = Make(item));
            shown.Carried = 1f;
            shown.HandSize = 0f;
        }
        if (shown.Carried < 0.01f || shown.HandSize == 0f) shown.HandPlace = OnScreen(from);
    }

    // Goes back to its place, if it has one on the bag.
    public void LetGo() => carried = null;

    // Straight away, without going back: it is somewhere else now.
    public void Forget(ThrowableItem item)
    {
        if (carried == item) carried = null;
        all.RemoveAll(s => s.Item == item);
    }

    // From the bag to a place on the screen, where it disappears.
    public void FlyAway(ThrowableItem item, Vector2 to)
    {
        if (carried == item) carried = null;
        Shown shown = all.Find(s => s.Item == item);
        if (shown == null) return;
        if (shown.Carried < 0.5f)
        {
            shown.HandPlace = shown.Now.GetColumn(3);
            shown.HandSize = ((Vector3)shown.Now.GetColumn(0)).magnitude;
            shown.Carried = 1f;
        }
        shown.FlyTo = OnScreen(to);
        shown.FlyLeft = 0.16f;
        shown.Spot = -1;
    }

    // From a place on the screen to its place on the bag.
    public void ComeFrom(ThrowableItem item, Vector2 from)
    {
        Shown shown = all.Find(s => s.Item == item && s.FlyLeft < 0f);
        if (shown == null || shown.Carried > 0.5f) return;
        shown.HandPlace = OnScreen(from);
        shown.HandSize = shown.Place.size * shown.Item.sizeOnBag;
        shown.Carried = 1f;
    }

    // ------------------------------------------------------------------
    // The hand
    // ------------------------------------------------------------------

    // Drags the bag around. 'move' is in parts of the height of the screen.
    public void Turn(Vector2 move, float time)
    {
        float degrees = -move.x * 4f * turnSpeed;
        wantedTurn += degrees;
        wantedTilt = Mathf.Clamp(wantedTilt - move.y * 2f * turnSpeed, tiltLimits.x, tiltLimits.y);
        turnRate = Mathf.Lerp(turnRate, degrees / Mathf.Max(time, 0.001f), 0.35f);
        dragging = true;
    }

    private bool dragging;

    // The item under the hand, or null. One that is chosen stays chosen until the hand is clearly away from it or
    // right on another one, so nothing flickers.
    public ThrowableItem Feel(Vector2 pointer)
    {
        float unit = Screen.height / 1080f;
        Ray ray = RayAt(pointer);
        float wall = Mathf.Min(body.Hit(ray, bagPlace), lid.Hit(ray, bagPlace * LidMatrix()));
        Shown exact = Nearest(ray, wall, out _);
        if (exact == null)
        {
            Shown last = all.Find(s => s.Item == Hovered && s.FlyLeft < 0f);
            if (last != null && Around(pointer, reach * 1.7f * unit, wall, last) != null) exact = last;
            else exact = Around(pointer, reach * unit, wall, null);
        }
        return Hovered = exact?.Item;
    }

    private Shown Around(Vector2 pointer, float radius, float wall, Shown only)
    {
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            Shown found = Nearest(RayAt(pointer + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius), wall, out _, only);
            if (found != null) return found;
        }
        return null;
    }

    // By where the items lie, not by how large they are right now. A pocket doesn't hide what sticks in it.
    private Shown Nearest(Ray ray, float wall, out float nearest, Shown only = null)
    {
        const float PocketDepth = 0.1f;
        nearest = float.PositiveInfinity;
        Shown best = null;
        foreach (Shown shown in all)
        {
            if (shown.Spot < 0 || shown.FlyLeft >= 0f || (only != null && shown != only)) continue;
            float hit = shown.Model.Hit(ray, Rest(shown));
            if (hit >= nearest || hit > wall + PocketDepth) continue;
            nearest = hit;
            best = shown;
        }
        return best;
    }

    // True when letting go here would put something back on the bag. 'room' is how far beside the bag still counts.
    public bool IsNear(Vector2 pointer, float room)
    {
        Rect around = ScreenRect(new Bounds(new Vector3(0f, BagHeight * 0.55f, 0f), new Vector3(0.7f, BagHeight * 1.1f, 0.5f)), bagPlace);
        room *= Screen.height / 1080f;
        return pointer.x > around.xMin - room && pointer.x < around.xMax + room && pointer.y > around.yMin - room && pointer.y < around.yMax + room;
    }

    // Where this item is on the screen right now, in pixels.
    public bool TryGetRect(ThrowableItem item, out Rect rect)
    {
        Shown shown = all.Find(s => s.Item == item && s.FlyLeft < 0f);
        rect = shown != null ? ScreenRect(shown.Model.Bounds, shown.Now) : default;
        return shown != null;
    }

    // ------------------------------------------------------------------
    // Moving
    // ------------------------------------------------------------------

    // The game may be paused or slowed down, so this uses the real time.
    public void Move(Vector2 pointer)
    {
        float time = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        for (float left = time; left > 0f; left -= 0.004f)
        {
            float step = Mathf.Min(left, 0.004f);
            if (open) Spring(ref below, ref belowRate, 0f, slideSpeed, slideSettle, step);
            else
            {
                belowRate += 2f * wayOut / (closeTime * closeTime) * step;
                below += belowRate * step;
            }
            // The lid opens when the bag is nearly there, and closes while it goes down.
            Spring(ref lidOpen, ref lidRate, open && Slide > 0.72f ? 1f : 0f, open ? lidSpeed : lidSpeed * 1.5f, open ? lidSettle : 1f, step);
            if (lidOpen < 0f) lidOpen = lidRate = 0f;
        }

        if (!dragging)
        {
            wantedTurn += turnRate * time;
            turnRate *= Mathf.Exp(-turnStop * time);
        }
        dragging = false;
        turn = Mathf.Lerp(turn, wantedTurn, 1f - Mathf.Exp(-turnFollow * time));
        tilt = Mathf.Lerp(tilt, wantedTilt, 1f - Mathf.Exp(-turnFollow * time));

        PlaceBag();
        MoveItems(pointer, time);
        if (!open && MetersInView() <= 0f) visible = false;
    }

    private void PlaceBag()
    {
        eyeTurn = Quaternion.Euler(lookDown, 0f, 0f);
        eye = new Vector3(0f, middle, 0f) - eyeTurn * Vector3.forward * distance;
        // Around its middle, and leaning a little into the turn. Its front is at +Z in the model.
        Vector3 center = new Vector3(0f, BagHeight * 0.5f, 0f);
        Quaternion angle = Quaternion.Euler(-tilt, 0f, 0f) * Quaternion.Euler(0f, 180f + turn, Mathf.Clamp((wantedTurn - turn) * 0.05f, -4f, 4f));
        bagPlace = Matrix4x4.TRS(center + Vector3.down * below, angle, Vector3.one) * Matrix4x4.Translate(-center);
    }

    // How far the bag has to go down until it and everything on it are under the edge of the screen.
    private float MetersInView()
    {
        float half = FieldOfView * 0.5f * Mathf.Deg2Rad;
        Vector3 edge = eyeTurn * new Vector3(0f, Mathf.Cos(half), Mathf.Sin(half));   // at a right angle to what is seen at the lower edge
        float most = Mathf.Max(Above(body.Bounds, bagPlace), Above(lid.Bounds, bagPlace * LidMatrix()));
        foreach (Shown shown in all)
        {
            if (shown.Spot >= 0 || shown.FlyLeft >= 0f) most = Mathf.Max(most, Above(shown.Model.Bounds, shown.Now));
        }
        return most;

        float Above(Bounds bounds, Matrix4x4 place)
        {
            float highest = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                highest = Mathf.Max(highest, Vector3.Dot(place.MultiplyPoint3x4(corner) - eye, edge));
            }
            return highest / edge.y;
        }
    }

    private void MoveItems(Vector2 pointer, float time)
    {
        // Back to their places at once when the bag goes away.
        float ease = 1f - Mathf.Exp(-itemSpeed * (open ? 1f : 2.5f) * time);
        for (int i = all.Count - 1; i >= 0; i--)
        {
            Shown shown = all[i];
            bool inHand = shown.Item == carried;
            if (shown.FlyLeft >= 0f)
            {
                shown.HandPlace = Vector3.Lerp(shown.HandPlace, shown.FlyTo, Mathf.Clamp01(time / Mathf.Max(shown.FlyLeft, 0.001f)));
                shown.HandSize = Mathf.Lerp(shown.HandSize, 0.13f, ease);
                shown.FlyLeft -= time;
                if (shown.FlyLeft < 0f) { all.RemoveAt(i); continue; }
            }
            else if (inHand)
            {
                Vector3 to = OnScreen(pointer), way = to - shown.HandPlace;
                shown.HandPlace = Vector3.Lerp(shown.HandPlace, to, 1f - Mathf.Exp(-30f * time));
                shown.HandSize = Mathf.Lerp(shown.HandSize > 0f ? shown.HandSize : shown.Place.size * shown.Item.sizeOnBag, shown.Place.carrySize * shown.Item.sizeOnBag, ease);
                // Hangs back a little while the hand moves.
                shown.Swing = Vector3.Lerp(shown.Swing, new Vector3(way.y, 0f, way.x) * -160f, ease);
            }
            bool out_ = inHand || shown.FlyLeft >= 0f;
            shown.Carried = Mathf.MoveTowards(Mathf.Lerp(shown.Carried, out_ ? 1f : 0f, ease), out_ ? 1f : 0f, time * 0.4f);
            shown.Hover = Mathf.MoveTowards(Mathf.Lerp(shown.Hover, shown.Item == Hovered && !inHand ? 1f : 0f, ease), shown.Item == Hovered && !inHand ? 1f : 0f, time * 0.2f);
            shown.Now = Pose(shown);
        }
    }

    private static void Spring(ref float value, ref float rate, float to, float speed, float settle, float step)
    {
        rate += (speed * speed * (to - value) - 2f * settle * speed * rate) * step;
        value += rate * step;
        if (Mathf.Abs(to - value) < 0.0005f && Mathf.Abs(rate) < 0.01f) (value, rate) = (to, 0f);
    }

    private Matrix4x4 LidMatrix()
    {
        Transform t = bag.lid.transform;
        return Matrix4x4.TRS(t.localPosition, Quaternion.Euler(-bag.lidAngle * lidOpen, 0f, 0f) * lidRest, t.localScale);
    }

    private Matrix4x4 Rest(Shown shown)
    {
        Transform spot = shown.Place.spots[shown.Spot];
        return bagPlace * bag.transform.worldToLocalMatrix * Matrix4x4.TRS(spot.position, spot.rotation, Vector3.one * shown.Place.size * shown.Item.sizeOnBag);
    }

    private Matrix4x4 Pose(Shown shown)
    {
        Vector3 place = shown.HandPlace;
        Quaternion angle = eyeTurn * Quaternion.Euler(shown.Swing) * Quaternion.Euler(shown.Place.carryAngles);
        float size = shown.HandSize;
        if (shown.Spot >= 0)
        {
            Matrix4x4 rest = Rest(shown);
            Vector3 at = rest.GetColumn(3);
            float hover = shown.Hover;
            // Out sideways as seen from the middle of the bag, up, and toward the eye.
            Vector3 aside = Vector3.ProjectOnPlane(at - (Vector3)bagPlace.GetColumn(3), bagPlace.GetColumn(1)).normalized;
            Vector3 shift = shown.Place.hoverShift;
            at += (aside * shift.x + (Vector3)bagPlace.GetColumn(1) * shift.y + (eye - at).normalized * shift.z) * hover;
            place = Vector3.Lerp(at, place, shown.Carried);
            angle = Quaternion.Slerp(rest.rotation, angle, shown.Carried);
            size = Mathf.Lerp(Mathf.Lerp(shown.Place.size * shown.Item.sizeOnBag, shown.Place.hoverSize * shown.Item.sizeOnBag, hover), size, shown.Carried);
        }
        return Matrix4x4.TRS(place, angle, Vector3.one * Mathf.Max(size, 0.0001f));
    }

    // ------------------------------------------------------------------
    // Between the screen and the bag
    // ------------------------------------------------------------------
    private Ray RayAt(Vector2 pixel)
    {
        float height = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector2 p = new Vector2((pixel.x - Screen.width * 0.5f) / (Screen.height * 0.5f), pixel.y / (Screen.height * 0.5f) - 1f) * height;
        return new Ray(eye, eyeTurn * new Vector3(p.x, p.y, 1f));
    }

    // In front of everything on the bag.
    private Vector3 OnScreen(Vector2 pixel)
    {
        Ray ray = RayAt(pixel);
        return ray.origin + ray.direction * ((distance - 0.75f) / Vector3.Dot(ray.direction, eyeTurn * Vector3.forward));
    }

    private Rect ScreenRect(Bounds bounds, Matrix4x4 place)
    {
        float height = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        Quaternion back = Quaternion.Inverse(eyeTurn);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
            Vector3 p = back * (place.MultiplyPoint3x4(corner) - eye);
            Vector2 pixel = new Vector2(p.x, p.y) / (Mathf.Max(p.z, 0.01f) * height) * (Screen.height * 0.5f) + new Vector2(Screen.width, Screen.height) * 0.5f;
            low = Vector2.Min(low, pixel);
            high = Vector2.Max(high, pixel);
        }
        return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
    }

    // ------------------------------------------------------------------
    // Drawing
    // ------------------------------------------------------------------
    public void Draw()
    {
        if (!IsVisible)
        {
            if (target != null) LetGoOfPictures();
            return;
        }
        PreparePictures();

        // The light comes over the left shoulder of the player.
        Vector3 key = new Vector3(-0.5f, 0.85f, -0.62f).normalized, middleOfBag = new Vector3(0f, BagHeight * 0.55f, 0f);
        Matrix4x4 lightView = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(middleOfBag + key * 3f, Quaternion.LookRotation(-key), Vector3.one).inverse;
        Matrix4x4 lightLens = Matrix4x4.Ortho(-1.15f, 1.15f, -1.15f, 1.15f, 0.5f, 6f);
        Matrix4x4 half = Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0f), Quaternion.identity, new Vector3(0.5f, 0.5f, 1f));
        Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, eyeTurn, Vector3.one).inverse;
        Matrix4x4 lens = Matrix4x4.Perspective(FieldOfView, (float)target.width / target.height, 1f, 12f);

        commands.Clear();
        commands.SetRenderTarget(shadow);
        commands.ClearRenderTarget(true, false, Color.clear);
        commands.SetViewProjectionMatrices(lightView, lightLens);
        DrawAll(1);

        commands.SetRenderTarget(target);
        commands.ClearRenderTarget(true, true, Color.clear);
        commands.SetViewProjectionMatrices(view, lens);
        commands.SetGlobalTexture(ShadowMap, shadow);
        commands.SetGlobalMatrix(ShadowMatrix, half * GL.GetGPUProjectionMatrix(lightLens, false) * lightView);
        commands.SetGlobalVector(ShadowPixel, Vector4.one / ShadowSize);
        commands.SetGlobalVector(Key, key);
        commands.SetGlobalVector(KeyColor, keyLight.linear * brightness);
        commands.SetGlobalVector(Sky, skyLight.linear * brightness * 1.6f);
        commands.SetGlobalVector(Ground, groundLight.linear * brightness * 1.6f);
        commands.SetGlobalVector(Fill, fillLight.linear * brightness * 1.6f);
        DrawAll(0);
        Graphics.ExecuteCommandBuffer(commands);
    }

    private void DrawAll(int pass)
    {
        DrawModel(body, bagPlace, 1f, pass);
        DrawModel(lid, bagPlace * LidMatrix(), 1f, pass);
        foreach (Shown shown in all)
        {
            if (shown.Spot < 0 && shown.Item != carried && shown.FlyLeft < 0f) continue;
            // Things in one pile are not all equally light, so that they can be told apart.
            float light = shown.Place.light * (shown.Place.spots.Length > 1 ? 0.8f + shown.Spot * 7 % 10 * 0.06f : 1f);
            DrawModel(shown.Model, shown.Now, Mathf.Lerp(light, 1f, Mathf.Max(shown.Hover, shown.Carried)), pass);
        }
    }

    private void DrawModel(BagModel model, Matrix4x4 place, float light, int pass)
    {
        foreach (BagModel.Part part in model.Parts)
        {
            part.Look.SetFloat(Shade, light);
            for (int i = 0; i < part.Mesh.subMeshCount; i++) commands.DrawMesh(part.Mesh, place * part.Matrix, itemMaterial, i, pass, part.Look);
        }
    }

    // As sharp as the screen, and only there while the bag can be seen.
    private void PreparePictures()
    {
        int height = Mathf.Max(16, Mathf.Min(Screen.height, TallestPicture)), width = Mathf.Max(16, Mathf.RoundToInt((float)Screen.width / Screen.height * height));
        if (target != null && (target.width != width || target.height != height)) LetGoOfPictures();
        if (target == null)
        {
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Backpack", antiAliasing = 4, useMipMap = false };
            target.Create();
        }
        if (shadow == null)
        {
            shadow = new RenderTexture(ShadowSize, ShadowSize, 24, RenderTextureFormat.Shadowmap) { name = "Backpack Shadow", filterMode = FilterMode.Bilinear };
            shadow.Create();
        }
        picture.texture = target;
        picture.enabled = true;
    }
}
