using System;
using System.Collections.Generic;
using UnityEngine;

// The backpack as it looks when the player opens it, with the place of every kind of item. Lives on the prefab
// Assets/Prefabs/Gear/BackpackOpen. Everything can be changed there: move a "Spot" to move an item, and use the
// list for sizes and maximums.
//
// A new kind of item: add an element to Places, choose the item, and give it one Spot for every one that fits.
public class BagLayout : MonoBehaviour
{
    [Serializable]
    public class Place
    {
        public string name;
        public ThrowableItem item;

        [Tooltip("Others with the same name that look different, like the other rocks. They share the spots and the maximum.")]
        public ThrowableItem[] others = new ThrowableItem[0];

        [Tooltip("How many the player can carry, on the bag and in the hotbar together.")]
        public int maximum = 1;

        [Tooltip("Shown when the player looks at another one and already has the maximum.")]
        public string fullText = "";

        [Header("Look")]
        [Tooltip("How long it is on the bag, in meters. The bag is 1.06 meters high.")]
        public float size = 0.2f;

        [Tooltip("How long it becomes while the hand is over it.")]
        public float hoverSize = 0.35f;

        [Tooltip("Meters that it then comes out: sideways from the bag, up, and toward the player.")]
        public Vector3 hoverShift = new Vector3(0f, 0.03f, 0.2f);

        [Tooltip("How long it is while the hand carries it.")]
        public float carrySize = 0.3f;
        public Vector3 carryAngles;

        [Tooltip("1 = full light. Lower for things deep in the bag.")]
        [Range(0f, 1f)] public float light = 1f;

        [Tooltip("One for every item that can be seen there.")]
        public Transform[] spots = new Transform[0];
    }

    public List<Place> places = new List<Place>();

    [Header("Parts")]
    public MeshFilter body;
    public MeshFilter lid;

    [Tooltip("Degrees that the lid opens.")]
    public float lidAngle = 112f;

    // Null when there is no place for it on the bag.
    public Place For(ThrowableItem item) => places.Find(p => p.item != null && p.item.itemName == item.itemName);

    // What the item was made from, or the first of its kind. Null when there is no place for it.
    public ThrowableItem PrefabOf(ThrowableItem item)
    {
        Place place = For(item);
        if (place == null) return null;
        ThrowableItem own = PrefabWith(item.saveId);
        return own != null ? own : place.item;
    }

    // By save id. The part after a # tells copies apart.
    public ThrowableItem PrefabWith(string saveId)
    {
        string id = saveId.Split('#')[0];
        foreach (Place place in places)
        {
            if (place.item != null && place.item.saveId == id) return place.item;
            foreach (ThrowableItem other in place.others) if (other != null && other.saveId == id) return other;
        }
        return null;
    }

    // Every kind of item has a number, the same on every computer with this version of the game. 0 = none.
    public byte NumberOf(ThrowableItem item)
    {
        ThrowableItem own = PrefabOf(item);
        int number = 0;
        foreach (ThrowableItem one in Prefabs())
        {
            number++;
            if (one == own) return (byte)number;
        }
        return 0;
    }

    public ThrowableItem WithNumber(byte number)
    {
        foreach (ThrowableItem one in Prefabs()) if (--number == 0) return one;
        return null;
    }

    private IEnumerable<ThrowableItem> Prefabs()
    {
        foreach (Place place in places)
        {
            if (place.item != null) yield return place.item;
            foreach (ThrowableItem other in place.others) if (other != null) yield return other;
        }
    }

#if UNITY_EDITOR
    // Shows in the Editor where everything goes.
    private void OnDrawGizmos()
    {
        if (Application.isPlaying) return;
        Gizmos.color = new Color(1f, 1f, 1f, 0.8f);
        foreach (Place place in places)
        {
            if (place.item == null) continue;
            BagModel model = BagModel.Of(place.item);
            foreach (Transform spot in place.spots)
            {
                if (spot == null) continue;
                Matrix4x4 at = Matrix4x4.TRS(spot.position, spot.rotation, Vector3.one * place.size);
                foreach (BagModel.Part part in model.Parts)
                {
                    Gizmos.matrix = at * part.Matrix;
                    Gizmos.DrawMesh(part.Mesh);
                }
            }
        }
    }
#endif
}
