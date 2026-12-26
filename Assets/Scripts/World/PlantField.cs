using System;
using UnityEngine;

// Where the still plants and stones of a scene are: cacti, rocks.
// Written by Trailhead > Aruba > Build Parking Lot and read by ScatteredPlants.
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

    // All plants in one square of land. They are drawn together.
    [Serializable]
    public struct Piece
    {
        public Plant[] plants;
    }
}
