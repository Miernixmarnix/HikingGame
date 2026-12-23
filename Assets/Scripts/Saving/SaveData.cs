using System;
using System.Collections.Generic;
using UnityEngine;

// Everything that is written to the save file. Add new fields here as the game grows; a field
// that an older save doesn't have simply keeps its default value.
[Serializable]
public class SaveData
{
    public bool hasPosition;
    public Vector3 playerPosition;
    public float playerYaw;
    public float cameraPitch;

    public List<ItemCount> items = new List<ItemCount>();

    // Pickup.saveId of every pickup that is already gone from the world.
    public List<string> collectedPickups = new List<string>();

    [Serializable]
    public class ItemCount
    {
        public string name;
        public int count;
    }
}
