using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Remembers where the player is and what they collected. Loads when the scene starts; saves after
// every pickup, when the pause menu opens, every so often while walking, and on quit.
// Trailhead > Setup Pause Menu adds it, and Trailhead > Delete Save starts over.
public class SaveSystem : MonoBehaviour
{
    [Header("References")]
    public PlayerMovement player;
    public Inventory inventory;
    public CameraController cameraController;

    [Tooltip("Seconds between automatic saves, so a crash never loses much progress.")]
    public float autosaveInterval = 30f;

    public static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    // How far below a saved position there has to be ground for that position to be used.
    private const float GroundSearchDistance = 10f;

    // In a real build the game opens in the first scene and jumps to the saved one from there. In
    // the Editor, Play always stays in the scene you are working on.
    public static bool FollowSavedScene { get; set; }

    // True when the player continues from a saved spot in this scene, false on a fresh arrival.
    public bool RestoredPosition { get; private set; }

    // While true nothing is saved. Quitting then brings the player back to the last save.
    public bool Suspended { get; set; }

    private readonly HashSet<string> collectedPickups = new HashSet<string>();

    // The last place the player stood. Saved instead of the live position, so that quitting while
    // falling off the map doesn't trap the player there.
    private Vector3 lastGroundedPosition;
    private bool hasGroundedPosition;
    private float nextAutosave;
    private bool loaded;

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        FollowSavedScene = !Application.isEditor;
    }

    private void OnEnable()
    {
        Pickup.Collected += OnPickupCollected;
    }

    private void OnDisable()
    {
        Pickup.Collected -= OnPickupCollected;
    }

    private void Start()
    {
        if (!Load()) return; // another scene is being opened
        loaded = true;
        nextAutosave = Time.time + autosaveInterval;
    }

    private void Update()
    {
        if (player.IsGrounded)
        {
            lastGroundedPosition = player.transform.position;
            hasGroundedPosition = true;
        }

        if (Time.time >= nextAutosave) Save();
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    private void OnPickupCollected(Pickup pickup)
    {
        if (string.IsNullOrEmpty(pickup.saveId))
        {
            Debug.LogWarning($"SaveSystem: '{pickup.name}' has no save id, so it will come back next time. Save the scene in the Editor to give it one.", pickup);
        }
        else
        {
            collectedPickups.Add(pickup.saveId);
        }

        Save();
    }

    public void Save()
    {
        // Saving before loading has finished would replace the real save with an empty one.
        if (!loaded || Suspended) return;
        Write(SceneManager.GetActiveScene().name, hasGroundedPosition);
    }

    // Call this right before loading another scene: the save then begins at the start of that
    // scene, with everything collected so far. Nothing is saved in this scene afterwards.
    public void SaveForScene(string sceneName)
    {
        if (!loaded) return;
        Write(sceneName, false);
        loaded = false;
    }

    private void Write(string sceneName, bool hasPosition)
    {
        nextAutosave = Time.time + autosaveInterval;

        SaveData data = new SaveData
        {
            scene = sceneName,
            hasPosition = hasPosition,
            playerPosition = lastGroundedPosition,
            playerYaw = player.transform.eulerAngles.y,
            cameraPitch = cameraController.Pitch,
            items = inventory.GetSaveItems(),
            collectedPickups = new List<string>(collectedPickups),
            hasBackpack = inventory.HasBackpack,
            hasOpenedInventory = inventory.HasOpenedInventory,
            slots = inventory.GetSaveSlots(),
            selectedSlot = inventory.Selected,
        };

        // Things that are not carried stay behind when the player moves on to another scene.
        if (sceneName == SceneManager.GetActiveScene().name)
        {
            foreach (ThrowableItem item in FindObjectsByType<ThrowableItem>())
            {
                if (!item.IsHeld) data.throwables.Add(item.GetState());
            }
        }

        try
        {
            // Written next to the real file first, so a crash halfway never damages the save.
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
            else File.Move(temporary, FilePath);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"SaveSystem: could not write '{FilePath}': {e.Message}", this);
        }
    }

    // Returns false when the save belongs to another scene, which is then opened instead.
    private bool Load()
    {
        SaveData data = ReadFile();
        if (data == null) return true;

        string firstScene = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(0));
        string savedScene = string.IsNullOrEmpty(data.scene) ? firstScene : data.scene;
        bool isThisScene = savedScene == SceneManager.GetActiveScene().name;
        if (!isThisScene && FollowSavedScene && Application.CanStreamedLevelBeLoaded(savedScene))
        {
            SceneManager.LoadScene(savedScene);
            return false;
        }

        inventory.LoadSaveItems(data.items);
        inventory.LoadBackpack(data.hasBackpack, data.hasOpenedInventory);

        collectedPickups.UnionWith(data.collectedPickups);
        foreach (Pickup pickup in FindObjectsByType<Pickup>(FindObjectsInactive.Include))
        {
            if (collectedPickups.Contains(pickup.saveId)) Destroy(pickup.gameObject);
        }

        ThrowableItem[] throwables = FindObjectsByType<ThrowableItem>();
        if (isThisScene)
        {
            foreach (ThrowableItem item in throwables)
            {
                SaveData.ThrowableState state = data.throwables.Find(s => s.id == item.saveId);
                if (state != null) item.Restore(state);
            }
        }

        inventory.LoadSaveSlots(data.slots, data.selectedSlot, throwables);

        if (isThisScene && data.hasPosition) RestorePosition(data);
        return true;
    }

    private void RestorePosition(SaveData data)
    {
        // The terrain may have been reshaped since the save. With no ground below, the player would
        // fall forever, so they begin at the normal start instead.
        if (!Physics.Raycast(data.playerPosition, Vector3.down, GroundSearchDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Debug.LogWarning("SaveSystem: the ground at the saved position is gone, so the player starts at the beginning.", this);
            return;
        }

        Quaternion rotation = Quaternion.Euler(0f, data.playerYaw, 0f);
        player.transform.SetPositionAndRotation(data.playerPosition, rotation);
        Rigidbody body = player.GetComponent<Rigidbody>();
        body.position = data.playerPosition;
        body.rotation = rotation;
        cameraController.Pitch = data.cameraPitch;

        lastGroundedPosition = data.playerPosition;
        hasGroundedPosition = true;
        RestoredPosition = true;
    }

    // Returns null when there is no save, or when it can't be used.
    private SaveData ReadFile()
    {
        if (!File.Exists(FilePath)) return null;

        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            if (data != null) return data;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            Debug.LogError($"SaveSystem: could not read '{FilePath}': {e.Message}", this);
        }

        // Keep the unreadable file, because the next save would otherwise overwrite it.
        try
        {
            File.Copy(FilePath, FilePath + ".broken", true);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"SaveSystem: could not back up the unreadable save: {e.Message}", this);
        }

        return null;
    }
}
