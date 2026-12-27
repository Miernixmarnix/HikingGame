using UnityEngine;

// The player at this computer, for PlayerBody. It is made together with the body.
public class LocalHiker : Hiker
{
    private PlayerMovement player;
    private CameraController view;
    private Rigidbody body;
    private Inventory inventory;
    private ItemHolder holder;
    private float feetBelow;

    public static LocalHiker Of(PlayerMovement player)
    {
        if (player.TryGetComponent(out LocalHiker made)) return made;
        made = player.gameObject.AddComponent<LocalHiker>();
        made.player = player;
        made.view = player.GetComponentInChildren<CameraController>();
        made.body = player.GetComponent<Rigidbody>();
        Collider collider = player.GetComponent<Collider>();
        made.feetBelow = collider != null ? collider.bounds.extents.y : 1f;
        return made;
    }

    public override bool IsSeenFromInside => true;
    public override PlayerSettings.FigureColor Color => PlayerSettings.Chosen;
    public override Transform Eyes => view != null ? view.transform : transform;
    public override float FeetBelow => feetBelow;
    public override ItemHand Hand => holder != null ? holder.Hand : null;

    public override void Read()
    {
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        if (holder == null) holder = FindAnyObjectByType<ItemHolder>();

        now.position = transform.position;
        now.velocity = body.linearVelocity;
        now.yaw = transform.eulerAngles.y;
        now.pitch = view != null ? view.Pitch : 0f;
        // Nobody walks around behind the start menu, or stands there while a story lets the player lie on the ground.
        now.isThere = !StartMenu.IsOpen && (view == null || view.EffectOffset.sqrMagnitude < 0.06f);
        now.onGround = player.IsGrounded;
        now.inControl = player.ControlFactor >= 1f;
        now.hasBackpack = inventory != null && inventory.HasBackpack;
        now.bagOpen = InventoryUI.IsOpen;

        ThrowableItem held = holder != null ? holder.Held : null;
        now.item = held != null && inventory != null && inventory.bag != null ? inventory.bag.NumberOf(held) : (byte)0;
        now.itemState = held != null && holder.Hand.Action != null ? holder.Hand.Action.State : (byte)0;
        now.charge = holder != null ? holder.Charge : 0f;
        now.throws = holder != null ? holder.Throws : (byte)0;
    }
}
