using UnityEngine;

// The first body of the player: a low poly hiker with a shirt, trousers and shoes. His prefab, meshes and materials are in
// Assets/Prefabs/Player/Hiker Low Poly. To play with him, set Figure to Low Poly Hiker on Assets/Resources/Player Body.
public class LowPolyHiker : PlayerFigure
{
    public Renderer[] leftArm, rightArm;

    // He keeps the colors of his clothes.
    public override void SetColor(PlayerSettings.FigureColor color) { }

    public override void Follow(bool showLeftArm, bool showRightArm)
    {
        foreach (Renderer part in leftArm) if (part.enabled != showLeftArm) part.enabled = showLeftArm;
        foreach (Renderer part in rightArm) if (part.enabled != showRightArm) part.enabled = showRightArm;
    }
}
