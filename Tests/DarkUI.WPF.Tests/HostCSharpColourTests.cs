using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The host C# code takes its colours from the tokens too: a <c>Color.FromRgb</c>, <c>Color.FromArgb</c>, <c>Colors.X</c>, <c>Brushes.X</c> or hex string
/// in a file that draws with WPF colours is a colour that no theme can change (R8 plan, section 2.2). The XAML literals have their own ratchet
/// (<c>HostChromeLiteralTests</c>). The ceiling of each project is the number of literals today; a lane lowers it, and a file that has none cannot get one.
/// </summary>
[TestClass]
public class HostCSharpColourTests
{
    [TestMethod]
    public void TheColourLiteralsOfTheHostCode_StayWithinTheCeilingOfEachProject()
        => HostRatchets.Check(
            "HostCSharpColour",
            HostScans.CSharpColourLiterals(),
            "Read the Brush_ or Color_ token of the theme (TryFindResource or the DynamicResource of the view) instead of the literal.");
}
