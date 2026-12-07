using System.Windows.Media;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The one WCAG contrast helper that the code and the theme tests share (plan phase 10; phase 9 visual/iris review 9).
/// </summary>
[TestClass]
public class ColorContrastTests
{
    [TestMethod]
    public void BlackOnWhite_IsTwentyOneToOne_AndTheSameColourIsOneToOne()
    {
        Assert.AreEqual(21.0, ColorContrast.GetRatio(Colors.Black, Colors.White), 0.001);
        Assert.AreEqual(21.0, ColorContrast.GetRatio(Colors.White, Colors.Black), 0.001, "The order makes no difference.");
        Assert.AreEqual(1.0, ColorContrast.GetRatio(Colors.Gray, Colors.Gray), 0.001);
    }

    [TestMethod]
    public void AKnownPair_HasTheContrastOfTheWcagFormula()
    {
        // #767676 on white is the usual lowest gray that passes 4.5:1 (4.54).
        Assert.AreEqual(4.54, ColorContrast.GetRatio(Color.FromRgb(0x76, 0x76, 0x76), Colors.White), 0.01);
        Assert.AreEqual(0.0, ColorContrast.GetLuminance(Colors.Black), 0.0001);
        Assert.AreEqual(1.0, ColorContrast.GetLuminance(Colors.White), 0.0001);
    }
}
