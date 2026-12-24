using UnityEngine;
using UnityEngine.UI;

// The dot in the middle of the screen. White, and trail green (#5EA66E) while pressing E would pick
// up or use something. Trailhead > Setup HUD makes it.
public class Crosshair : MonoBehaviour
{
    public Color color = Color.white;
    public Color useColor = new Color32(0x5E, 0xA6, 0x6E, 255);

    [Header("Set by Trailhead > Setup HUD")]
    public PlayerInteraction interaction;
    public Image dot;
    [Tooltip("A very faint dark edge, so the dot doesn't get lost on snow.")]
    public Image edge;

    private void LateUpdate()
    {
        dot.enabled = edge.enabled = !PauseMenu.IsPaused && !InventoryUI.IsOpen;
        dot.color = interaction.Prompt != null ? useColor : color;
    }
}
