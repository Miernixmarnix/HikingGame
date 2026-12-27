using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The small list at the top right that tells the player what to do. Every scene has its own list, on
// the "Objectives" object of its canvas: to add one, add a line there with a new id, a text and what
// has to happen. What is done is kept in the save. Trailhead > Setup HUD makes the list.
public class Objectives : MonoBehaviour
{
    public enum Goal { HasBackpack, CarriesItem }

    [Serializable]
    public class Objective
    {
        [Tooltip("A short unique name for the save file. Never change it afterwards.")]
        public string id;
        public string text;
        public Goal goal;
        [Tooltip("For Carries Item: the prefab of the thing the player has to pick up.")]
        public ThrowableItem item;
    }

    public List<Objective> list = new List<Objective>();

    [Tooltip("Seconds after the player can move before the list appears.")]
    public float delay = 0.8f;
    [Tooltip("Seconds that a finished one stays before it fades away.")]
    public float stay = 1.6f;

    [Header("Sounds")]
    public AudioClip newSound;
    public AudioClip doneSound;
    [Range(0f, 1f)] public float volume = 0.5f;

    [Header("References")]
    public PlayerMovement player;
    public Inventory inventory;
    public SaveSystem saveSystem;
    public ObjectiveRow row;    // the example that every line is copied from

    private readonly List<(Objective objective, ObjectiveRow row)> shown = new List<(Objective, ObjectiveRow)>();
    private AudioSource source;

    private IEnumerator Start()
    {
        source = GetComponent<AudioSource>();
        source.SetKind(SoundKind.Objects);
        row.gameObject.SetActive(false);

        // The save is loaded in the first frame, and waking up or walking in takes a while.
        yield return null;
        yield return null;
        while (player.ControlFactor < 1f) yield return null;
        yield return new WaitForSeconds(delay);

        bool any = false;
        foreach (Objective objective in list)
        {
            if (saveSystem.IsObjectiveDone(objective.id)) continue;
            if (IsReached(objective))
            {
                saveSystem.SetObjectiveDone(objective.id); // from before there were objectives
                continue;
            }
            ObjectiveRow line = Instantiate(row, row.transform.parent);
            line.name = objective.id;
            line.gameObject.SetActive(true);
            line.Appear(objective.text, shown.Count);
            shown.Add((objective, line));
            any = true;
            yield return new WaitForSeconds(0.15f);
        }
        if (any) source.PlayOneShot(newSound, volume);
    }

    private void Update()
    {
        for (int i = shown.Count - 1; i >= 0; i--)
        {
            if (!IsReached(shown[i].objective)) continue;
            saveSystem.SetObjectiveDone(shown[i].objective.id);
            source.PlayOneShot(doneSound, volume);
            StartCoroutine(Finish(shown[i].row));
            shown.RemoveAt(i);
        }
    }

    private IEnumerator Finish(ObjectiveRow line)
    {
        line.Tick();
        yield return new WaitForSeconds(stay);
        yield return line.Disappear();
        Destroy(line.gameObject);
        for (int i = 0; i < shown.Count; i++) shown[i].row.MoveTo(i); // the others move up
    }

    private bool IsReached(Objective objective)
    {
        return objective.goal == Goal.HasBackpack ? inventory.HasBackpack : objective.item != null && (inventory.CarriesKind(objective.item.saveId) || saveSystem.LiesElsewhere(objective.item.saveId));
    }
}
