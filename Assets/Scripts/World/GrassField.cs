using System;
using UnityEngine;

// Where every tuft of grass in a scene stands. Written by Trailhead > Grow Grass and read by Grass.
[PreferBinarySerialization]
public class GrassField : ScriptableObject
{
    public Cell[] cells;

    // A square piece of land, with tufts first[i] up to first[i + 1] of the arrays below.
    [Serializable]
    public struct Cell
    {
        public int first, count;
        public Bounds bounds;
    }

    public Vector3[] positions;
    public Vector3[] normals;
    public Color32[] colors;   // of the ground there; a = height, 255 is full height
}
