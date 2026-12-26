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
    // Which way they came in, when that scene has more than one (see BushPassage). Empty = its usual start.
    public string entrance = "";
    public Vector3 playerPosition;
    public float playerYaw;
    public float cameraPitch;

    // 0 to 100, and below 0 in older saves.
    public float stamina = -1f;

    // Hour of the day, 0 to 24. Below 0 in saves from before there was a night in that scene.
    public float timeOfDay = -1f;

    // Whether the slow first morning of the hike still goes on.
    public bool firstDawn;

    public List<ItemCount> items = new List<ItemCount>();

    public bool hasBackpack;
    public bool hasOpenedInventory;

    // Save ids of the items in every slot of the hotbar, and after those of everything on the backpack, with commas
    // between them. Older saves have 24 slots there; those load too.
    public List<string> slots = new List<string>();
    public int selectedSlot;

    // Where the items that are not carried were left, for the scene above only.
    public List<ThrowableState> throwables = new List<ThrowableState>();

    // The same for the scenes that the player was in before, for when they come back.
    public List<SceneItems> elsewhere = new List<SceneItems>();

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
    public class SceneItems
    {
        public string scene;
        public List<ThrowableState> throwables = new List<ThrowableState>();
    }

    [Serializable]
    public class ItemCount
    {
        public string name;
        public int count;
    }
}
