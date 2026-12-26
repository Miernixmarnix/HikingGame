using UnityEngine;

// Lets the clouds of Aruba pass by very slowly.
public class CloudDrift : MonoBehaviour
{
    [Tooltip("Degrees per minute around the player.")]
    [Range(0f, 30f)] public float speed = 4f;

    [Tooltip("Set on the long trail: the clouds stay as far away and as high as they are, wherever the player walks.")]
    public Transform around;

    private void Update()
    {
        transform.Rotate(0f, speed / 60f * Time.deltaTime, 0f);
        if (around != null) transform.position = around.position;
    }
}
