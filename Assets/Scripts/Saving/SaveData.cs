using System;
using System.Collections.Generic;
using UnityEngine;

// Everything that is written to the save file. Add new fields here as the game grows; a field
// that an older save doesn't have simply keeps its default value.
[Serializable]
public class SaveData
{
    // The scene the player is in. Empty in saves from before there was a second scene.
    public string scene = "";

    // False when the player has just arrived in that scene and should begin at its start.
    public bool hasPosition;
    public Vector3 playerPosition;
    public float playerYaw;
    public float cameraPitch;

    public List<ItemCount> items = new List<ItemCount>();

    public bool hasBackpack;
    public bool hasOpenedInventory;

    // Save id of the item in every inventory slot, hotbar first. Empty = nothing in it.
    public List<string> slots = new List<string>();
    public int selectedSlot;

    // Where the items that are not carried were left, for the scene above only.
    public List<ThrowableState> throwables = new List<ThrowableState>();

    // Pickup.saveId of every pickup that is already gone from the world.
    public List<string> collectedPickups = new List<string>();

    [Serializable]
    public class ThrowableState
    {
        public string id;
        public Vector3 position;
        public Quaternion rotation;
        public bool stuck;
    }

    [Serializable]
    public class ItemCount
    {
        public string name;
        public int count;
    }
}
