using UnityEngine;

// Lets the clouds of the parking lot pass by very slowly, and stay around the player.
public class CloudDrift : MonoBehaviour
{
    [Tooltip("Degrees per minute around the player.")]
    [Range(0f, 30f)] public float speed = 4f;

    private void Update() => transform.Rotate(0f, speed / 60f * Time.deltaTime, 0f);
}
