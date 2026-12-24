using System.Collections.Generic;
using UnityEngine;

// The squirrels that live in the hollow oaks. Only to look at: nothing can touch them and they are
// never saved. At night they sleep in their tree, if the scene has the day and night cycle.
// Trailhead > Setup Squirrels adds this object.
public class Squirrels : MonoBehaviour
{
    [Tooltip("In each oak with a hollow. A change counts from the next time you press Play.")]
    [Range(0, 3)] public int perOak = 2;

    [Tooltip("When you come closer than this, in meters, they run home.")]
    [Range(2f, 15f)] public float fleeDistance = 6f;

    [Tooltip("Meters per second on the ground. They climb slower and flee faster.")]
    [Range(0.5f, 5f)] public float speed = 2.1f;

    [Tooltip("1 = 40 cm without the tail. Larger than a real squirrel, or you would hardly see it.")]
    [Range(0.5f, 2f)] public float size = 1.2f;

    [Tooltip("How far from the trunk they look for food, in meters.")]
    [Range(3.5f, 10f)] public float range = 6.5f;

    [Header("Set by Trailhead > Setup Squirrels")]
    public Squirrel prefab;

    public readonly List<Squirrel> all = new List<Squirrel>();
    public Transform Player { get; private set; }
    public bool IsDay => cycle == null || !cycle.isActiveAndEnabled || cycle.Daylight > 0.45f;

    private DayNightCycle cycle;

    private void Start()
    {
        BigOaks oaks = FindAnyObjectByType<BigOaks>();
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        cycle = FindAnyObjectByType<DayNightCycle>();
        if (oaks == null || player == null || prefab == null)
        {
            Debug.LogWarning("Squirrels need a player and the big oaks. Run Trailhead > Setup Big Oaks and then Setup Squirrels.", this);
            return;
        }
        Player = player.transform;
        foreach (Transform oak in oaks.hollowOaks)
        {
            if (oak == null) continue;
            OakTrunk trunk = new OakTrunk(oak);
            for (int i = 0; i < perOak; i++)
            {
                Squirrel squirrel = Instantiate(prefab, transform);
                squirrel.Live(this, trunk, i);
                all.Add(squirrel);
            }
        }
    }
}
