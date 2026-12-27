using UnityEngine;

// The border in front of the bushes where the trail begins: without the backpack the player stops there and says that they
// need their gear first, and a line on the ground shows where it is. With the backpack it is open.
// Trailhead > Aruba > Build Parking Lot places it.
public class GearGate : ThoughtBorder
{
    [Header("Gear")]
    public GearLine line;
    [Tooltip("Behind the border, for whoever gets past it anyway.")]
    public Collider wall;

    private readonly Memory own = new Memory();
    private Inventory inventory;

    // It has its own lines, so it doesn't count along with the borders on the roads.
    protected override Memory Said => own;
    // For now a hike together stays on the parking lot.
    protected override bool IsOpen => HasBackpack && !CoopGame.IsShared;
    private bool HasBackpack => inventory != null && inventory.HasBackpack;

    protected override Line[] Lines => HasBackpack ? CoopGame.IsGuest ? VoiceLines.Second.notYet : notYet : CoopGame.IsGuest ? VoiceLines.Second.withoutBackpack : lines;
    protected override bool Hums => !HasBackpack && base.Hums;

    private static readonly Line[] notYet = { new Line { text = "Let's look around here a little longer first." } };

    protected override void Start()
    {
        base.Start();
        inventory = FindAnyObjectByType<Inventory>();
    }

    private void Update() => wall.enabled = !IsOpen;

    protected override void OnSaid()
    {
        if (!HasBackpack) line.Show();
    }
}
