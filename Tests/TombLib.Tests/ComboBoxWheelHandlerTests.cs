using System.Windows.Controls;
using DarkUI.WPF.Extensions;
using TombLib.Test;
using TombLib.WPF;

namespace TombLib.Tests;

/// <summary>
/// <c>ComboBoxWheelHandler</c> of TombLib.WPF is only a forwarder since the wheel behaviour moved into DarkUI.WPF (R8 plan, C9): its attached property writes the DarkUI property of the same
/// combo box, so the node editor that opts out with it keeps working, and <c>Install</c> does nothing.
/// </summary>
[TestClass]
public class ComboBoxWheelHandlerTests
{
    [TestMethod]
    public void TheOptOut_WritesTheDarkUiProperty()
    {
        StaTest.Run(() =>
        {
            var box = new ComboBox();

            ComboBoxWheel.SetIsEnabled(box, true);

            Assert.IsTrue(ComboBoxWheelHandler.GetIsEnabled(box), "The old property defaults to true.");

            ComboBoxWheelHandler.SetIsEnabled(box, false);

            Assert.IsFalse(ComboBoxWheel.GetIsEnabled(box), "The old opt-out turns the DarkUI behaviour off.");

            ComboBoxWheelHandler.SetIsEnabled(box, true);

            Assert.IsTrue(ComboBoxWheel.GetIsEnabled(box), "and on again");
        });
    }

    [TestMethod]
    public void Install_DoesNothing_AndCanBeCalledAnyNumberOfTimes()
    {
        ComboBoxWheelHandler.Install();
        ComboBoxWheelHandler.Install();
    }
}
