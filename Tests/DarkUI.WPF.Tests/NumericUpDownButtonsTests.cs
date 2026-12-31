using System.Windows;
using System.Windows.Controls;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>The up and down buttons of <see cref="NumericUpDown"/>: shown by default, and gone with their room when <see cref="NumericUpDown.ShowButtons"/> is off.</summary>
[TestClass]
public class NumericUpDownButtonsTests
{
    [TestMethod]
    [DataRow(true, Visibility.Visible)]
    [DataRow(false, Visibility.Collapsed)]
    public void TheButtons_FollowShowButtons(bool show, Visibility expected)
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new NumericUpDown { ShowButtons = show };
            var host = new Border { Child = box };

            host.Measure(new Size(120, 30));
            host.Arrange(new Rect(0, 0, 120, 30));
            host.UpdateLayout();

            Assert.AreEqual(expected, box.IncreaseButton!.Visibility);
            Assert.AreEqual(expected, box.DecreaseButton!.Visibility);
            Assert.AreEqual(!show, box.TextBox!.ActualWidth > 110, "Without the buttons the number has the whole box.");
        });
    }
}
