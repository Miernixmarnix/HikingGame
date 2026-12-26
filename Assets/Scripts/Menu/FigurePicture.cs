using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Shows the HIXZ figure on the screen instead of in the world, as a picture that is drawn anew every frame. He stands in front
// of nothing, so whatever is behind the picture can be seen around him. PauseHiker uses it.
public class FigurePicture : MonoBehaviour
{
    // What is in the picture, in units of the logo: an arm that points in any direction still fits.
    private static readonly Rect Area = Rect.MinMaxRect(-580f, -60f, 580f, 1330f);
    private const float Finer = 1.4f;

    public HixzFigure Figure { get; private set; }

    private RawImage picture;
    private RenderTexture target;
    private CommandBuffer commands;
    private MaterialPropertyBlock look;
    private Mesh skin;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Edge = Shader.PropertyToID("_Edge");

    // 'holder' has its own zero between his feet, and he is 'height' high there.
    public static FigurePicture Make(RectTransform holder, float height)
    {
        PlayerSettings all = PlayerSettings.Current;
        GameObject made = new GameObject("Figure", typeof(RectTransform));
        RectTransform rect = (RectTransform)made.transform;
        rect.SetParent(holder, false);
        float unit = height / 998f;
        rect.anchorMin = rect.anchorMax = holder.pivot;
        rect.pivot = new Vector2(-Area.xMin / Area.width, -Area.yMin / Area.height);
        rect.sizeDelta = Area.size * unit;
        rect.anchoredPosition = new Vector2(MenuHiker.Beside * height, 0f);

        FigurePicture picture = made.AddComponent<FigurePicture>();
        picture.picture = made.AddComponent<RawImage>();
        picture.picture.material = all.pictureOnScreen;
        picture.picture.raycastTarget = false;
        picture.Figure = (HixzFigure)Instantiate(all.hixzFigure);
        picture.Figure.name = "HIXZ Figure (Escape menu)";
        picture.Figure.SeenFrom(false);
        picture.Figure.whole.enabled = false; // only in the picture
        return picture;
    }

    private void OnDestroy()
    {
        if (Figure != null) Destroy(Figure.gameObject);
        if (skin != null) Destroy(skin);
        if (target != null) target.Release();
        commands?.Release();
    }

    // After MenuHiker has moved him. PauseHiker calls it.
    public void Draw()
    {
        RectTransform rect = (RectTransform)transform;
        float pixels = Mathf.Abs(rect.lossyScale.y) * rect.rect.height * Finer;
        int height = Mathf.Clamp(Mathf.CeilToInt(pixels / 16f) * 16, 64, 2048), width = Mathf.CeilToInt(height * Area.width / Area.height);
        if (target == null || target.height != height)
        {
            if (target != null) target.Release();
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Figure", antiAliasing = 4 };
            picture.texture = target;
        }
        commands ??= new CommandBuffer { name = "Figure Picture" };
        look ??= new MaterialPropertyBlock();
        if (skin == null) skin = new Mesh { name = "Figure Picture" };
        Figure.whole.BakeMesh(skin, true);

        PlayerSettings.FigureColor chosen = PlayerSettings.Chosen;
        look.SetColor(BaseColor, chosen.color);
        look.SetFloat(Edge, chosen.edge);
        // He looks at us: his right is on the left of the picture.
        float unit = HixzFigure.Unit;
        Matrix4x4 view = Matrix4x4.TRS(new Vector3(0f, 0f, 3f), Quaternion.Euler(0f, 180f, 0f), Vector3.one).inverse;
        view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * view;
        Matrix4x4 lens = Matrix4x4.Ortho(Area.xMin * unit, Area.xMax * unit, Area.yMin * unit, Area.yMax * unit, 0.1f, 6f);
        commands.Clear();
        commands.SetRenderTarget(target);
        commands.ClearRenderTarget(true, true, Color.clear);
        commands.SetViewProjectionMatrices(view, lens);
        commands.DrawMesh(skin, Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one), PlayerSettings.Current.picturePaint, 0, 0, look);
        Graphics.ExecuteCommandBuffer(commands);
    }
}
