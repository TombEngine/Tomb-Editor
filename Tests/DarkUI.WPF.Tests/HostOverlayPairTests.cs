using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The overlay pair of the old palettes (<c>Brush_HoverHighlight</c>, <c>Brush_PressHighlight</c>, <c>Brush_CheckedHighlight</c>,
/// <c>Color_HoveredHighlight</c>, <c>Color_PressedHighlight</c>, <c>Opacity_*Highlight</c>) and the opaque <c>Legacy_Overlay_*</c> tokens have no
/// reader in DarkUI.WPF since R3d; the hosts read them until their lane moves them to the overlay tokens, and the ceiling of each project says how
/// many are left (R8 plan, section 2.2; the target is 0 after slices I2 and I7).
/// </summary>
[TestClass]
public class HostOverlayPairTests
{
    [TestMethod]
    public void TheReadsOfTheOverlayPairKeys_StayWithinTheCeilingOfEachProject()
        => HostRatchets.Check(
            "HostOverlayPair",
            HostScans.OverlayPairReads(),
            "Read an overlay token (Color_Overlay_Hover, _Pressed, _Checked or the family's own) instead; the translucent colour carries its own alpha.");
}
