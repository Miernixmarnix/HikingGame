using UnityEngine;

// The time of the day. DayNightCycle shows it in the forest and ArubaDay in Aruba; SaveSystem takes the hour along
// from one scene to the next.
public abstract class DayClock : MonoBehaviour
{
    public const float Sunrise = 6f, Sunset = 18f;

    [Header("Time")]
    [Tooltip("Real seconds from sunrise to sunset.")]
    [Min(5f)] public float dayLength = 276f;

    [Tooltip("Real seconds from sunset to sunrise.")]
    [Min(5f)] public float nightLength = 84f;

    // The hour of the day, from 0 to 24. The sun rises at 6 and sets at 18, however long that takes.
    public float Hour
    {
        get => hour;
        set => hour = Mathf.Repeat(value, 24f);
    }

    // 1 = day, 0 = night.
    public float Daylight { get; protected set; } = 1f;

    // The clock stops, for the start menu.
    public bool StandsStill { get; set; }

    // True until the first morning of a hike is over. SaveSystem remembers it. In Aruba that dawn goes slower.
    public bool FirstDawn { get; set; }

    private float hour;

    protected void Tick()
    {
        if (StandsStill) return;
        // deltaTime is 0 while the Escape menu is open, so the clock stands still then.
        Hour += Time.deltaTime / SecondsPerHour();
    }

    protected virtual float SecondsPerHour() => Mathf.Max(hour >= Sunrise && hour < Sunset ? dayLength : nightLength, 1f) / 12f;
}
