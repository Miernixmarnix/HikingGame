# How to add an item

Every item you can pick up is really held: the right hand closes around it, the shadow shows it, and it stays out of the
ground, rocks and trees. You don't write any code for that. An item only needs three things on its prefab.

1. **A collider and a Rigidbody**, for when it lies on the ground or flies through the air.
2. **Throwable Item**: its name, and `Hold Position` and `Hold Angles` (where you see it).
3. **Item Grip**: where the hand goes.
   - `Grip`: the place on the item that is in the hand. For a stick that is above the middle, for a knife the handle.
   - `Along`: the direction that goes through the fist, along the handle.
   - `Palm`: from the item to the hand. Leave it at zero for a hand on the right side, or use (0, -1, 0) for a hand below it.
   - `Thickness`: half as thick as the item is at the grip.
   - `Size`: how large it is in the hand. On the ground it is always its own size.
   - `From`, `To`, `Radius`: a rod with round ends that covers the whole item. This is what can't go through things.

Then:

1. In the menu, choose **Trailhead > Items > Give Items A Grip**. Items without a grip get a first guess.
2. Open the prefab. The hand and the rod are drawn in the Scene view. Move them to the right place.
3. Choose **Trailhead > Items > Check Items In Hand**. The Console names every item that is missing something.
4. Press Play, hold the item, and look up, down and at a rock.

To move an item farther away and keep it looking just as large, multiply `Hold Position` and `Size` by the same number.
An arm reaches about half a meter, so the hand can't be farther than 0.75 m from the eyes.
Give the new item to the backpack and to saving as well: see `Inventory` and `Item Prefabs` on the Save System.
Things that share a name but look different, like the rocks, go in `Others` of the same place on the bag (the prefab
BackpackOpen). What has a place there can also be saved; it doesn't need to be on the Save System.

## What works by itself

- **It can't get lost.** Thrown where the player can't walk, it comes back to the path near them after a few seconds
  (`LostItems`, on the camera). A new item needs nothing for that.
- **It stays clear of the legs.** The hand moves to the side when a knee comes near.
- **Walking with it**, like the hiking stick: add a `Hiking Pole` to the prefab. All its settings have a tooltip.
- **Sounds when it lands**: `Impact Clips`, and if you like others for rock and for the jeep.
