using System;
using System.Collections.Generic;
using UnityEngine;

// Everything that is written to the save file. Add new fields here as the game grows; a field
// that an older save doesn't have simply keeps its default value.
[Serializable]
public class SaveData
{
    // 1 = the lighter and the knife have their new places (see SaveSystem). 0 = an older save.
    public const int CurrentVersion = 1;
    public int version;

    // The scene the player is in. Empty in saves from before there was a second scene.
    public string scene = "";

    // False when the player has just arrived in that scene and should begin at its start.
    public bool hasPosition;
    public Vector3 playerPosition;
    public float playerYaw;
    public float cameraPitch;

    // Hour of the day in the day scene, 0 to 24. Below 0 in saves from before there was a night.
    public float timeOfDay = -1f;

    public List<ItemCount> items = new List<ItemCount>();

    public bool hasBackpack;
    public bool hasOpenedInventory;

    // Save ids of the items in every slot of the hotbar, and after those of everything on the backpack, with commas
    // between them. Older saves have 24 slots there; those load too.
    public List<string> slots = new List<string>();
    public int selectedSlot;

    // Where the items that are not carried were left, for the scene above only.
    public List<ThrowableState> throwables = new List<ThrowableState>();

    // Save id of every item the player has ever had.
    public List<string> takenItems = new List<string>();

    // Ids of the finished objectives (see Objectives).
    public List<string> doneObjectives = new List<string>();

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
