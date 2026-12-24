using UnityEngine;
using UnityEngine.UI;

// Puts space between the letters of a Text, for titles like "P A U S E D". For text of one line.
[RequireComponent(typeof(Text))]
public class LetterSpacing : BaseMeshEffect
{
    [Tooltip("Extra space between two letters, in units of the canvas.")]
    public float spacing = 10f;

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;
        Text label = (Text)graphic;
        string text = label.text;
        int quads = mesh.currentVertCount / 4;

        // Unity leaves out the corners of spaces in some versions.
        bool withSpaces = quads >= text.Length;
        TextAnchor anchor = label.alignment;
        float start = (int)anchor % 3 * 0.5f; // left 0, middle a half, right 1

        int quad = 0;
        for (int i = 0; i < text.Length && quad < quads; i++)
        {
            if (!withSpaces && char.IsWhiteSpace(text[i])) continue;
            float shift = (i - (text.Length - 1) * start) * spacing;
            for (int corner = quad * 4; corner < quad * 4 + 4; corner++)
            {
                UIVertex vertex = default;
                mesh.PopulateUIVertex(ref vertex, corner);
                vertex.position.x += shift;
                mesh.SetUIVertex(vertex, corner);
            }
            quad++;
        }
    }
}
