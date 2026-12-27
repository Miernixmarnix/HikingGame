using System;
using UnityEngine;

// The fist with one long finger that the menu hiker gets while he points (see MenuHiker). It is not a part of the logo.
// Made by Trailhead > Build Pointing Hands, from the shapes in HikerFigure.
public class PointingHands : ScriptableObject
{
    public const string File = "Pointing Hands";

    [Serializable]
    public class Hand
    {
        public Mesh mesh;       // for the figure on the hill
        public Sprite picture;  // for the flat one on the screen
        public Vector2 size, pivot;
        [Tooltip("From the elbow, in parts of his height.")] public Vector2 wrist;
    }

    public Hand left, right;
}
