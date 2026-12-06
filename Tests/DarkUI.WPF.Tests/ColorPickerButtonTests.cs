using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="ColorPickerButton"/> paints its swatch from <see cref="ColorPickerButton.SelectedColor"/>, also before the colour first changes.
/// </summary>
[TestClass]
public class ColorPickerButtonTests
{
    [TestMethod]
    public void ANewButton_PaintsTheDefaultColour()
    {
        DarkUiTestHost.Run(() =>
        {
            var button = new ColorPickerButton();

            Assert.AreEqual(Colors.White, ElementKit.ColorOf(button.Background));
        });
    }

    [TestMethod]
    public void ChangingTheColour_RepaintsTheSwatch()
    {
        DarkUiTestHost.Run(() =>
        {
            var button = new ColorPickerButton { SelectedColor = Colors.Red };

            Assert.AreEqual(Colors.Red, ElementKit.ColorOf(button.Background));
        });
    }
}
