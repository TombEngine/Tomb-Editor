using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>A number box that loops goes on at the other end of its range with the rest of the step, as an angle does.</summary>
[TestClass]
public class NumericUpDownLoopTests
{
    [TestMethod]
    [DataRow(359.5, 0.0, 360.0, 1.0, true, 0.5)]
    [DataRow(0.0, 0.0, 360.0, 1.0, false, 359.0)]
    [DataRow(0.25, 0.0, 360.0, 1.0, false, 359.25)]
    [DataRow(358.0, 0.0, 360.0, 5.0, true, 3.0)]
    [DataRow(89.5, -90.0, 90.0, 1.0, true, -89.5)]
    [DataRow(-360.0, -360.0, 360.0, 1.0, false, 359.0)]
    [DataRow(359.0, 0.0, 360.0, 1.0, true, 360.0)]
    public void AStepOverTheEndKeepsItsRest(double value, double minimum, double maximum, double step, bool up, double expected)
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new NumericUpDown { LoopValues = true, DecimalPlaces = 2, Minimum = minimum, Maximum = maximum, Increment = step, Value = value };
            var host = new Border { Child = box };

            host.Measure(new Size(120, 30));
            host.Arrange(new Rect(0, 0, 120, 30));
            host.UpdateLayout();

            ((ButtonBase)box.Template.FindName(up ? "PART_IncreaseButton" : "PART_DecreaseButton", box)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            Assert.AreEqual(expected, box.Value, 0.001);
        });
    }
}
