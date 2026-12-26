using System;
using UnityEngine;

// Where the plants and stones of a scene are.
// Written by Trailhead > Aruba > Build Parking Lot and Build Spooky Trail, and read by ScatteredPlants.
[PreferBinarySerialization]
public class PlantField : ScriptableObject
{
    public Mesh[] meshes;
    public Piece[] pieces;

    [Serializable]
    public struct Plant
    {
        public int mesh;
        public Vector3 position;
        public Quaternion rotation;
        public float size;
    }

    public enum Look { Still, Tree, Shrub }

    // All plants in one square of land. They are drawn together.
    [Serializable]
    public struct Piece
    {
        public Look look;
        public Plant[] plants;
    }
}
