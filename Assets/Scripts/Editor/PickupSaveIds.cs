using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Gives every pickup and every throwable item its own save id each time a scene is saved. New pickups have none, and a
// pickup duplicated with Ctrl+D starts out with the id of the original.
[InitializeOnLoad]
public static class PickupSaveIds
{
    static PickupSaveIds()
    {
        EditorSceneManager.sceneSaving += (scene, path) => AssignIds(scene);
    }

    public static void AssignIds(Scene scene)
    {
        HashSet<string> used = new HashSet<string>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Pickup pickup in root.GetComponentsInChildren<Pickup>(true))
            {
                if (!string.IsNullOrEmpty(pickup.saveId) && used.Add(pickup.saveId)) continue;

                pickup.saveId = GUID.Generate().ToString();
                used.Add(pickup.saveId);
                EditorUtility.SetDirty(pickup);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
            }

            foreach (ThrowableItem item in root.GetComponentsInChildren<ThrowableItem>(true))
            {
                if (!string.IsNullOrEmpty(item.saveId) && used.Add(item.saveId)) continue;

                item.saveId = GUID.Generate().ToString();
                used.Add(item.saveId);
                EditorUtility.SetDirty(item);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }
    }
}
