using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF;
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
    public void TheOptOut_StillWins_WhenTheAppTurnsWheelOnHoverOn()
    {
        StaTest.Run(() =>
        {
            bool before = WheelBehavior.RequireFocus;

            try
            {
                WheelBehavior.RequireFocus = false;

                var box = new ComboBox();

                box.Items.Add("a");
                box.Items.Add("b");
                box.SelectedIndex = 0;

                // The node editor opts its combo boxes out; the app-wide hover setting of Tomb Editor does not bring the wheel back.
                ComboBoxWheel.SetIsEnabled(box, true);
                ComboBoxWheelHandler.SetIsEnabled(box, false);

                var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = box };

                box.RaiseEvent(args);

                Assert.IsFalse(args.Handled);
                Assert.AreEqual(0, box.SelectedIndex);
            }
            finally
            {
                WheelBehavior.RequireFocus = before;
            }
        });
    }

    [TestMethod]
    public void Install_DoesNothing_AndCanBeCalledAnyNumberOfTimes()
    {
        ComboBoxWheelHandler.Install();
        ComboBoxWheelHandler.Install();
    }
}
