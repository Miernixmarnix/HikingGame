using UnityEngine;

// Where the two hikers stand when they have won: a few rocks high above the end of the climb, with the view behind them. It
// is only there during that scene, see WinScene. Trailhead > Co-op > Build Win Stage makes it.
public class WinStage : MonoBehaviour
{
    public Transform view;
    [Range(15f, 70f)] public float fieldOfView = 36f;
    [Tooltip("They look the way that these point. The host is on the left.")]
    public Transform host, friend, alone;
}
