using System.Collections.Generic;
using UnityEngine;

// Sits on the "BigOaks" object that holds the few very big oaks. Trailhead > Setup Big Oaks fills it in.
public class BigOaks : MonoBehaviour
{
    [Tooltip("Trees and plants switched off to make room for the oaks. They come back when Setup Big Oaks runs again without needing their place.")]
    public List<GameObject> hiddenProps = new List<GameObject>();
}
