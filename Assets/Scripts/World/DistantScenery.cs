using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The far view around the map: a sky with painted mountains, a ring of low-poly hills outside the
// map, and the fog that blends them together. This one component controls all three, so change the
// values here and not in the Lighting window: whatever is set there is overwritten.
//
// The hills are generated from these settings whenever the scene opens, so there is no model to
// edit. They have no colliders and only exist outside the terrain on the "Ground" layer.
// Trailhead > Setup Distant Scenery creates this object, or selects it if it already exists.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DistantScenery : MonoBehaviour
{
    private static readonly int SkyTopId = Shader.PropertyToID("_SkyTop"), SkyHorizonId = Shader.PropertyToID("_SkyHorizon"), SkyBlendId = Shader.PropertyToID("_SkyBlend"),
        SunColorId = Shader.PropertyToID("_SunColor"), FogColorId = Shader.PropertyToID("_FogColor"), MountainColorId = Shader.PropertyToID("_MountainColor"),
        MoonColorId = Shader.PropertyToID("_MoonColor"), StarsId = Shader.PropertyToID("_Stars"), SunDirectionId = Shader.PropertyToID("_SunDirection"), MoonDirectionId = Shader.PropertyToID("_MoonDirection");

    [Tooltip("Another number gives other hills and other mountains.")]
    public int seed = 7;

    [Header("Fog")]
    [Tooltip("Also the color everything far away fades into.")]
    public Color fogColor = new Color(0.42f, 0.478f, 0.627f);

    [Tooltip("0 = perfectly clear. Higher hides the hills sooner.")]
    [Range(0f, 0.06f)] public float fogAmount = 0.003f;

    [Tooltip("Thicker fog low down in the forest, only while playing. 0 = the same fog everywhere.")]
    [Range(0f, 0.06f)] public float valleyFogAmount = 0f;

    [Tooltip("Heights in meters between which the fog thins out from the valley amount to the normal amount.")]
    public Vector2 valleyFogHeights = new Vector2(15f, 50f);

    [Header("Hills")]
    [Tooltip("Meters of low ground between the edge of the map and the first hills.")]
    [Range(20f, 500f)] public float hillDistance = 120f;

    [Tooltip("Meters. The nearest hills are about half this high, the farthest ones the full height.")]
    [Range(0f, 300f)] public float hillHeight = 150f;

    [Tooltip("Meters between hilltops, roughly. Low = many small hills, high = a few wide ones.")]
    [Range(60f, 600f)] public float hillWidth = 230f;

    public Color hillLowColor = new Color(0.41f, 0.49f, 0.31f);
    public Color hillHighColor = new Color(0.40f, 0.44f, 0.48f);

    [Header("Sky")]
    public Color skyTopColor = new Color(0.46f, 0.56f, 0.65f);
    public Color skyHorizonColor = new Color(0.86f, 0.75f, 0.42f);

    [Tooltip("How far up the horizon color reaches.")]
    [Range(0.02f, 1f)] public float horizonGlowHeight = 0.14f;

    [Tooltip("The sun stands where the Directional Light shines from. Rotate that light to move it.")]
    public Color sunColor = new Color(1f, 0.85f, 0.7f);

    public Color mountainColor = new Color(0.27f, 0.33f, 0.46f);

    [Tooltip("Height of the painted mountains above the horizon. 0 = no mountains.")]
    [Range(0f, 0.5f)] public float mountainHeight = 0.16f;

    [Tooltip("0 = no stars, for the day.")]
    [Range(0f, 1f)] public float stars = 0f;

    [Header("Set up by Trailhead > Setup Distant Scenery")]
    public Material skyMaterial;

    private const float FacetSize = 34f;     // meters per low-poly square
    private const float SceneryWidth = 900f; // how far it continues outside the map
    private const float RiseLength = 260f;   // from the low ground up to full height
    private const int ColorSteps = 8;

    private Mesh mesh;
    private Texture2D colors;
    private bool changed;
    private Camera view;

    // What the day and night cycle shows at this moment, instead of the values above.
    private bool showsMoment;
    private Moment moment;
    private Material momentSky;

    // One moment of the day: everything about the fog and the sky that changes with the time.
    public struct Moment
    {
        public Color fogColor, skyTop, skyHorizon, sunColor, mountainColor, moonColor;
        public float fogAmount, valleyFogAmount, horizonGlowHeight, stars;
        public Vector3 toSun, toMoon;
    }

    private void OnEnable() => Apply();
    private void OnValidate() => changed = true;

    // Outside Play mode this only runs after something in the scene changed.
    private void Update()
    {
        if (changed) Apply();
        if (!Application.isPlaying || (showsMoment ? moment.valleyFogAmount : valleyFogAmount) <= 0f) return;
        SetFogDensity();
    }

    private void SetFogDensity()
    {
        if (view == null) view = Camera.main;
        if (view != null) RenderSettings.fogDensity = FogFor(view.transform.position.y);
    }

    // Shows another time of day. The values in the Inspector and the sky material stay as they are:
    // this draws with its own copy of the material. Cheap enough to call every frame.
    public void Show(in Moment now)
    {
        if (skyMaterial == null) return;
        moment = now;
        showsMoment = true;
        if (momentSky == null) momentSky = new Material(skyMaterial) { name = "Sky At This Moment (generated)", hideFlags = HideFlags.DontSave };

        momentSky.SetColor(SkyTopId, now.skyTop);
        momentSky.SetColor(SkyHorizonId, now.skyHorizon);
        momentSky.SetFloat(SkyBlendId, now.horizonGlowHeight);
        momentSky.SetColor(SunColorId, now.sunColor);
        momentSky.SetColor(FogColorId, now.fogColor);
        momentSky.SetColor(MountainColorId, now.mountainColor);
        momentSky.SetColor(MoonColorId, now.moonColor);
        momentSky.SetFloat(StarsId, now.stars);
        momentSky.SetVector(SunDirectionId, new Vector4(now.toSun.x, now.toSun.y, now.toSun.z, 1f));
        momentSky.SetVector(MoonDirectionId, new Vector4(now.toMoon.x, now.toMoon.y, now.toMoon.z, 1f));
        if (RenderSettings.skybox != momentSky) RenderSettings.skybox = momentSky;

        RenderSettings.fog = true;
        RenderSettings.fogColor = now.fogColor;
        if (Application.isPlaying) SetFogDensity();
        else RenderSettings.fogDensity = now.fogAmount;
    }

    // Back to the values in the Inspector.
    public void StopShowing()
    {
        showsMoment = false;
        ApplyFogAndSky();
        DestroyGenerated(momentSky);
        momentSky = null;
    }

    // How thick the fog is for someone standing at this height.
    public float FogFor(float height)
    {
        float low = showsMoment ? moment.valleyFogAmount : valleyFogAmount, high = showsMoment ? moment.fogAmount : fogAmount;
        if (low <= 0f) return high;
        return Mathf.Lerp(low, high, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(valleyFogHeights.x, valleyFogHeights.y, height)));
    }

    private void OnDisable()
    {
        DestroyGenerated(mesh);
        DestroyGenerated(colors);
        DestroyGenerated(momentSky);
        showsMoment = false;
    }

    // Call this after changing a value from another script.
    public void Apply()
    {
        changed = false;
        ApplyFogAndSky();
        BuildHills();
    }

    private void ApplyFogAndSky()
    {
        RenderSettings.fog = fogAmount > 0f;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogAmount;

        if (skyMaterial == null) return;
        skyMaterial.SetColor("_SkyTop", skyTopColor);
        skyMaterial.SetColor("_SkyHorizon", skyHorizonColor);
        skyMaterial.SetFloat("_SkyBlend", horizonGlowHeight);
        skyMaterial.SetColor("_SunColor", sunColor);
        skyMaterial.SetColor("_FogColor", fogColor);
        skyMaterial.SetColor("_MountainColor", mountainColor);
        skyMaterial.SetFloat("_MountainHeight", mountainHeight);
        skyMaterial.SetFloat("_Stars", stars);
        skyMaterial.SetFloat("_Seed", Mathf.Abs(seed % 100000));
        RenderSettings.skybox = skyMaterial;
        DynamicGI.UpdateEnvironment(); // the sky also lights the shadows
    }

    // ------------------------------------------------------------------
    // Hills
    // ------------------------------------------------------------------
    private void BuildHills()
    {
        List<Bounds> map = FindMap();
        if (map.Count == 0) return;

        Bounds area = map[0];
        foreach (Bounds piece in map) area.Encapsulate(piece);
        float floor = area.min.y - 1f; // always below the terrain
        area.Expand(new Vector3(SceneryWidth * 2f, 0f, SceneryWidth * 2f));

        int columns = Mathf.CeilToInt(area.size.x / FacetSize);
        int rows = Mathf.CeilToInt(area.size.z / FacetSize);
        System.Random random = new System.Random(seed);
        Vector2 noiseOffset = new Vector2(random.Next(1000, 9000), random.Next(1000, 9000));

        Vector3[,] points = new Vector3[columns + 1, rows + 1];
        float[,] outside = new float[columns + 1, rows + 1];
        for (int x = 0; x <= columns; x++)
        {
            for (int z = 0; z <= rows; z++)
            {
                // Uneven squares look like the hand-made terrain, a perfect grid doesn't.
                float px = area.min.x + (x + (float)random.NextDouble() * 0.6f - 0.3f) * FacetSize;
                float pz = area.min.z + (z + (float)random.NextDouble() * 0.6f - 0.3f) * FacetSize;
                outside[x, z] = DistanceToMap(map, px, pz);
                points[x, z] = new Vector3(px, floor + HeightAt(px, pz, outside[x, z], noiseOffset), pz);
            }
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            float height = hillHeight > 0f ? ((a.y + b.y + c.y) / 3f - floor) / hillHeight : 0f;
            float shade = Mathf.Clamp01(height + (float)random.NextDouble() * 0.16f - 0.08f);
            Vector2 uv = new Vector2((Mathf.Floor(shade * (ColorSteps - 1) + 0.5f) + 0.5f) / ColorSteps, 0.5f);
            uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
        }

        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                // Nobody can see under the map. DistanceToMap is negative there.
                float edge = Mathf.Max(Mathf.Max(outside[x, z], outside[x + 1, z]), Mathf.Max(outside[x, z + 1], outside[x + 1, z + 1]));
                if (edge < -FacetSize) continue;

                Vector3 a = points[x, z], b = points[x, z + 1], c = points[x + 1, z + 1], d = points[x + 1, z];
                if ((x + z) % 2 == 0) { AddTriangle(a, b, c); AddTriangle(a, c, d); }
                else { AddTriangle(a, b, d); AddTriangle(b, c, d); }
            }
        }

        int[] triangles = new int[vertices.Count];
        for (int i = 0; i < triangles.Length; i++)
        {
            vertices[i] = transform.InverseTransformPoint(vertices[i]);
            triangles[i] = i;
        }

        if (mesh == null) mesh = new Mesh { name = "Distant Hills (generated)", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        PaintHills();

        // The camera has to see all the way to the other side.
        CameraRenderDistance view = FindAnyObjectByType<CameraRenderDistance>();
        if (view != null) view.ReachAtLeast(Mathf.Ceil(new Vector2(area.size.x, area.size.z).magnitude));
    }

    private float HeightAt(float x, float z, float outside, Vector2 noiseOffset)
    {
        if (outside <= 0f) return 0f;
        float Noise(float size, float shift) => Mathf.Clamp01(Mathf.PerlinNoise(x / size + noiseOffset.x + shift, z / size + noiseOffset.y + shift));

        float rise = Mathf.SmoothStep(0f, 1f, (outside - hillDistance) / RiseLength);
        float farther = Mathf.Lerp(0.55f, 1f, outside / SceneryWidth);
        // Folding the noise gives crests with valleys between them instead of round bumps.
        float crest = 1f - Mathf.Abs(2f * Noise(hillWidth * 1.6f, 0f) - 1f);
        float hills = 0.1f + 0.7f * crest * crest + 0.2f * Noise(hillWidth * 0.35f, 37f);
        float bumps = 7f * Noise(70f, 71f) * Mathf.Clamp01(outside / 60f);
        return bumps + hillHeight * rise * farther * hills;
    }

    private static List<Bounds> FindMap()
    {
        List<Bounds> map = new List<Bounds>();
        int ground = LayerMask.NameToLayer("Ground");
        foreach (MeshRenderer piece in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (piece.gameObject.layer == ground) map.Add(piece.bounds);
        }
        return map;
    }

    // Meters from the nearest piece of terrain, or negative inside one.
    private static float DistanceToMap(List<Bounds> map, float x, float z)
    {
        float nearest = float.PositiveInfinity;
        foreach (Bounds piece in map)
        {
            float dx = Mathf.Abs(x - piece.center.x) - piece.extents.x;
            float dz = Mathf.Abs(z - piece.center.z) - piece.extents.z;
            float distance = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dz), 0f);
            nearest = Mathf.Min(nearest, distance);
        }
        return nearest;
    }

    private void PaintHills()
    {
        if (colors == null) colors = new Texture2D(ColorSteps, 1) { name = "Distant Hill Colors (generated)", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int i = 0; i < ColorSteps; i++) colors.SetPixel(i, 0, Color.Lerp(hillLowColor, hillHighColor, i / (ColorSteps - 1f)));
        colors.Apply();

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetTexture("_BaseMap", colors);
        GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }

    private static void DestroyGenerated(Object generated)
    {
        if (Application.isPlaying) Destroy(generated);
        else DestroyImmediate(generated);
    }
}
