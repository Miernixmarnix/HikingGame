using System.Collections;
using UnityEngine;

// Only for testing in the Editor: with Trailhead > New Hikes Start In > Climb a new hike begins where this object is.
public class TestStart : MonoBehaviour
{
    public const string Climb = "ArubaTrailScene climb";

#if UNITY_EDITOR
    private IEnumerator Start()
    {
        if (!HikeStart.IsNew || UnityEditor.EditorPrefs.GetString(StartMenu.StartKey) != Climb) yield break;
        HikeStart.IsNew = false;
        SaveSystem save = FindAnyObjectByType<SaveSystem>();
        while (!save.IsLoaded) yield return null;
        yield return new WaitForFixedUpdate();
        Rigidbody body = FindAnyObjectByType<PlayerMovement>().GetComponent<Rigidbody>();
        body.position = transform.position;
        body.rotation = transform.rotation;
        body.transform.SetPositionAndRotation(transform.position, transform.rotation);
        body.linearVelocity = Vector3.zero;
    }
#endif
}
