using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Remembers where the player is and what they collected. Loads when the scene starts, or when
// the player chooses in the start menu; saves after
// every pickup, when the pause menu opens, every so often while walking, and on quit.
// Trailhead > Setup Pause Menu adds it, and Trailhead > Delete Save starts over.
public class SaveSystem : MonoBehaviour
{
    [Header("References")]
    public PlayerMovement player;
    public Inventory inventory;
    public CameraController cameraController;

    [Tooltip("Everything that can be carried. A carried item that isn't in the next scene is made from its prefab here.")]
    public ThrowableItem[] itemPrefabs = new ThrowableItem[0];

    [Tooltip("Seconds between automatic saves, so a crash never loses much progress.")]
    public float autosaveInterval = 30f;

    [Tooltip("For a scene that hikes only begin in: pressing Play here in the Editor never replaces a save from another scene.")]
    public bool onlyItsOwnSaves;

    public static string FilePath => Path.Combine(GameCopy.SaveFolder, "save.json");

    // How far below a saved position there has to be ground for that position to be used.
    private const float GroundSearchDistance = 10f;

    // Without a start menu a real build opens in the first scene and jumps to the saved one from there.
    // In the Editor, Play always stays in the scene you are working on.
    public static bool FollowSavedScene { get; set; }

    // True when the player continues from a saved spot in this scene, false on a fresh arrival.
    public bool RestoredPosition { get; private set; }

    // The way in through which the player came. Empty when they began at the usual start or in the middle of the scene.
    public string Entrance { get; private set; } = "";

    // True once the save was read, or there was none.
    public bool IsLoaded => loaded;

    // While true nothing is saved. Quitting then brings the player back to the last save.
    public bool Suspended { get; set; }

    private readonly HashSet<string> collectedPickups = new HashSet<string>();
    private readonly HashSet<string> takenItems = new HashSet<string>();
    private readonly HashSet<string> doneObjectives = new HashSet<string>();

    // The lighter and the knife got new places. Where a save from before that remembers them lying
    // doesn't count anymore.
    private static readonly string[] MovedItems = { "d1144d362ae19ce48812e8183aec4c37", "dc167693793fa224f815421c054e32bb" };

    // There is only one of these: the stick and the knife. When the player leaves one in Aruba there is none in the forest,
    // and the other way around. (Between the forest and its night they lie at their usual place again.)
    public const string StickId = "905780b019496ae46a57678c2972a0bd", KnifeId = "dc167693793fa224f815421c054e32bb";
    private static readonly string[] OnlyOnes = { StickId, KnifeId };

    // In a hike together every hiker has his own: the host the normal ones, and a friend those with his number, like "...#1".
    public static bool IsOwn(string id) => Array.IndexOf(OnlyOnes, id.Split('#')[0]) >= 0;
    public static bool IsOwnOf(string id, int number) => IsOwn(id) && id.EndsWith("#" + number);
    private readonly HashSet<string> lieElsewhere = new HashSet<string>();

    private static bool InAruba(string scene) => scene.StartsWith("Aruba");

    // The last place the player stood. Saved instead of the live position, so that quitting while
    // falling off the map doesn't trap the player there.
    private Vector3 lastGroundedPosition;
    private bool hasGroundedPosition;
    private float nextAutosave;
    private bool loaded;
    private DayClock dayNight;     // not in the story night
    private float timeOfDay = -1f;
    private List<SaveData.SceneItems> elsewhere = new List<SaveData.SceneItems>();

    // What the player takes along to the next scene while nothing is saved, so that also works when you try out a
    // scene that the save doesn't belong to.
    private static SaveData handedOver;

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        FollowSavedScene = !Application.isEditor;
        handedOver = null;
    }

    // For the next scene, in a hike together.
    public static void HandOver(SaveData data) => handedOver = data;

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
        dayNight = FindAnyObjectByType<DayClock>();
        if (!StartMenu.IsOpen) Begin();
    }

    // Loads the save, if there is one. From then on the game is saved.
    public void Begin()
    {
        if (!Load()) return; // another scene is being opened
        loaded = true;
        nextAutosave = Time.time + autosaveInterval;
    }

    private void Update()
    {
        if (!loaded) return;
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
        Write(Collect(SceneManager.GetActiveScene().name, hasGroundedPosition, Entrance));
    }

    // Call this right before loading another scene: the save then begins at the start of that
    // scene, or at the given entrance, with everything collected so far. Nothing is saved in this scene afterwards.
    public void SaveForScene(string sceneName, string entrance = "")
    {
        if (!loaded) return;
        SaveData data = Collect(sceneName, false, entrance);
        if (Suspended || CoopGame.IsShared) handedOver = data;
        if (!Suspended) Write(data);
        loaded = false;
    }

    // The scene to continue in, or null when there is no save.
    public static string SavedScene
    {
        get
        {
            SaveData data = ReadFile();
            return data == null ? null : SceneOf(data);
        }
    }

    // For a new hike. The old save is kept next to it as save.previous.json, until the next new hike.
    public static void StartOver()
    {
        if (CoopGame.IsShared || !File.Exists(FilePath)) return;
        try
        {
            File.Copy(FilePath, Path.Combine(GameCopy.SaveFolder, "save.previous.json"), true);
            File.Delete(FilePath);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"SaveSystem: could not put the old save away: {e.Message}");
        }
    }

    private static string SceneOf(SaveData data) =>
        string.IsNullOrEmpty(data.scene) ? Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(0)) : data.scene;

    public bool IsObjectiveDone(string id) => doneObjectives.Contains(id);

    // The player had it once and left it in another scene.
    public bool LiesElsewhere(string itemId) => lieElsewhere.Contains(itemId);

    public void SetObjectiveDone(string id)
    {
        if (doneObjectives.Add(id)) Save();
    }

    private SaveData Collect(string sceneName, bool hasPosition, string entrance)
    {
        // Not what another hiker holds: that is only a copy for the eyes, and switched off.
        ThrowableItem[] items = Array.FindAll(FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include), item => item.enabled);
        foreach (ThrowableItem item in items)
        {
            if (item.WasTaken) takenItems.Add(item.saveId);
        }

        SaveData data = new SaveData
        {
            version = SaveData.CurrentVersion,
            scene = sceneName,
            hasPosition = hasPosition,
            entrance = hasPosition ? "" : entrance,
            stamina = player.CurrentStamina,
            playerPosition = lastGroundedPosition,
            playerYaw = player.transform.eulerAngles.y,
            cameraPitch = cameraController.Pitch,
            timeOfDay = dayNight != null ? dayNight.Hour : timeOfDay,
            firstDawn = dayNight != null && dayNight.FirstDawn,
            items = inventory.GetSaveItems(),
            collectedPickups = new List<string>(collectedPickups),
            takenItems = new List<string>(takenItems),
            doneObjectives = new List<string>(doneObjectives),
            hasBackpack = inventory.HasBackpack,
            hasOpenedInventory = inventory.HasOpenedInventory,
            slots = inventory.GetSaveSlots(),
            selectedSlot = inventory.Selected,
        };

        // Things that are not carried stay behind when the player moves on to another scene, and wait there.
        SaveData.SceneItems here = new SaveData.SceneItems { scene = SceneManager.GetActiveScene().name };
        foreach (ThrowableItem item in items)
        {
            if (!item.IsHeld) here.throwables.Add(item.GetState());
        }
        foreach (SaveData.SceneItems one in elsewhere.FindAll(e => e.scene != here.scene).Append(here))
        {
            // Not where the player never took it, once they have the one from somewhere else.
            if (one != here && InAruba(one.scene) != InAruba(here.scene)) one.throwables.RemoveAll(t => IsOwn(t.id) && Array.Exists(items, i => i.saveId == t.id && i.WasTaken));
            if (one.scene == sceneName) data.throwables = one.throwables;
            else data.elsewhere.Add(one);
        }
        return data;
    }

    private void Write(SaveData data)
    {
        nextAutosave = Time.time + autosaveInterval;
        // A hike together has its own save, and never touches the one of the hike alone.
        if (CoopGame.IsShared)
        {
            CoopGame.Keep(data);
            return;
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
        SaveData data = handedOver ?? (CoopGame.IsShared ? null : ReadFile());
        if (handedOver != null && !CoopGame.IsShared) Suspended = true;
        handedOver = null;
        if (data == null) return true;

        string savedScene = SceneOf(data);
        bool isThisScene = savedScene == SceneManager.GetActiveScene().name;
        if (!isThisScene && FollowSavedScene && Application.CanStreamedLevelBeLoaded(savedScene))
        {
            SceneManager.LoadScene(savedScene);
            return false;
        }

        if (!isThisScene && onlyItsOwnSaves)
        {
            Suspended = true;
            return true;
        }

        inventory.LoadSaveItems(data.items);
        inventory.LoadBackpack(data.hasBackpack, data.hasOpenedInventory);

        collectedPickups.UnionWith(data.collectedPickups);
        doneObjectives.UnionWith(data.doneObjectives);
        foreach (Pickup pickup in FindObjectsByType<Pickup>(FindObjectsInactive.Include))
        {
            if (collectedPickups.Contains(pickup.saveId) || data.hasBackpack && pickup is BackpackPickup) Destroy(pickup.gameObject);
        }

        elsewhere = data.elsewhere;
        LoadItems(data, isThisScene);
        if (isThisScene && data.hasPosition) RestorePosition(data);
        else if (isThisScene) Entrance = data.entrance;
        if (Entrance != "" && data.stamina >= 0f) player.SetStamina(data.stamina);

        timeOfDay = data.timeOfDay;
        if (isThisScene && dayNight != null && timeOfDay >= 0f)
        {
            dayNight.Hour = timeOfDay;
            dayNight.FirstDawn = data.firstDawn;
        }
        return true;
    }

    private void LoadItems(SaveData data, bool isThisScene)
    {
        takenItems.UnionWith(data.takenItems);
        Dictionary<string, ThrowableItem> items = new Dictionary<string, ThrowableItem>();
        foreach (ThrowableItem item in FindObjectsByType<ThrowableItem>())
        {
            items[item.saveId] = item;
            item.WasTaken = takenItems.Contains(item.saveId);
        }

        // Items keep their save id from scene to scene. The part after a # tells copies apart.
        ThrowableItem Find(string id)
        {
            if (items.TryGetValue(id, out ThrowableItem item)) return item;
            item = MakeItem(id);
            if (item != null) items[id] = item;
            return item;
        }

        HashSet<string> placed = new HashSet<string>();
        if (isThisScene)
        {
            foreach (SaveData.ThrowableState state in data.throwables)
            {
                if (data.version < 1 && Array.IndexOf(MovedItems, state.id) >= 0) continue;
                // Never touched: then it is where the scene has it, also after the scene was changed.
                if (data.version >= 1 && !takenItems.Contains(state.id) && (state.stuck || !items.ContainsKey(state.id))) continue;
                ThrowableItem item = Find(state.id);
                if (item == null) continue;
                item.Restore(state);
                placed.Add(state.id);
            }
        }

        inventory.LoadSaveSlots(data.slots, data.selectedSlot, Find);

        string scene = SceneManager.GetActiveScene().name;
        foreach (SaveData.SceneItems one in data.elsewhere)
        {
            if (one.scene == scene || !InAruba(one.scene) && !InAruba(scene)) continue;
            foreach (SaveData.ThrowableState state in one.throwables)
            {
                if (!IsOwn(state.id) || !takenItems.Contains(state.id) || placed.Contains(state.id)) continue;
                if (items.TryGetValue(state.id, out ThrowableItem item) && item.IsHeld) continue;
                lieElsewhere.Add(state.id);
            }
        }

        // Picked up earlier and then left behind in the other scene.
        foreach (ThrowableItem item in items.Values)
        {
            if (item.WasTaken && !item.IsHeld && (!item.returnsToItsPlace && !placed.Contains(item.saveId) || lieElsewhere.Contains(item.saveId) || CoopItems.FriendHas(item.saveId))) Destroy(item.gameObject);
        }
    }

    // From its prefab, for something that isn't in this scene. Null when the game no longer knows it.
    public ThrowableItem MakeItem(string id)
    {
        string kind = id.Split('#')[0];
        ThrowableItem prefab = Array.Find(itemPrefabs, p => p.saveId == kind);
        if (prefab == null && inventory.bag != null) prefab = inventory.bag.PrefabWith(id);
        if (prefab == null) return null;
        ThrowableItem item = Instantiate(prefab, player.transform.position, prefab.transform.rotation);
        item.name = prefab.name;
        item.saveId = id;
        item.WasTaken = true;
        return item;
    }

    private void RestorePosition(SaveData data)
    {
        // Aruba grows: where the player stood may be under a new hill or in a new bush now.
        WalkableArea area = FindAnyObjectByType<WalkableArea>();
        if (area != null) data.playerPosition = area.Nearest(data.playerPosition);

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
    private static SaveData ReadFile()
    {
        if (!File.Exists(FilePath)) return null;

        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            if (data != null) return data;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            Debug.LogWarning($"SaveSystem: could not read '{FilePath}', so there is no hike to continue: {e.Message}"); // no error, because that would pause the Editor
        }

        // Keep the unreadable file, because the next save would otherwise overwrite it.
        try
        {
            File.Copy(FilePath, FilePath + ".broken", true);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"SaveSystem: could not back up the unreadable save: {e.Message}");
        }

        return null;
    }
}
