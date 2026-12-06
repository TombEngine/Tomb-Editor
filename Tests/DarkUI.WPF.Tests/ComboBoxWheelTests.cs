using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="ComboBoxWheel"/> (R8 plan, C9): a closed, enabled combo box steps through its items by one per notch and takes the wheel, an open list scrolls as usual, and a combo box can
/// opt out. The implicit styles of the combo box and of the searchable combo box turn it on.
/// </summary>
[TestClass]
public class ComboBoxWheelTests
{
    [TestMethod]
    public void TheImplicitStyles_TurnTheWheelOn_OnTheComboBoxAndTheSearchableComboBox()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (ComboBox box in new ComboBox[] { new ComboBox(), new SearchableComboBox() })
            {
                box.BeginInit();
                box.EndInit();

                Assert.IsTrue(ComboBoxWheel.GetIsEnabled(box), box.GetType().Name);
            }

            Assert.IsFalse(ComboBoxWheel.GetIsEnabled(new Border()), "The property is off by default.");
        });
    }

    [TestMethod]
    public void AClosedCombo_StepsByOnePerNotch_AndStopsAtBothEnds()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = Create(selected: 1);

            Assert.IsTrue(Wheel(box, delta: -120), "down takes the wheel");
            Assert.AreEqual(2, box.SelectedIndex);

            Assert.IsTrue(Wheel(box, -120), "at the last item the wheel is still taken");
            Assert.AreEqual(2, box.SelectedIndex, "stops at the last item");

            Assert.IsTrue(Wheel(box, 120));
            Assert.AreEqual(1, box.SelectedIndex, "up steps back");

            Wheel(box, 120);
            Wheel(box, 120);

            Assert.AreEqual(0, box.SelectedIndex, "stops at the first item");
        });
    }

    [TestMethod]
    public void AnOpenCombo_AnEmptyCombo_AndADisabledCombo_LeaveTheWheelAlone()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox open = Create(selected: 0);
            var window = new Window
            {
                Content = open,
                Width = 200,
                Height = 100,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            try
            {
                // A combo box that is not loaded cannot open, so the open case needs a window.
                window.Show();
                open.IsDropDownOpen = true;

                Assert.IsTrue(open.IsDropDownOpen, "The drop-down is open.");
                Assert.IsFalse(Wheel(open, -120), "open");
                Assert.AreEqual(0, open.SelectedIndex);
            }
            finally
            {
                window.Close();
            }

            ComboBox disabled = Create(selected: 0);


            disabled.IsEnabled = false;

            Assert.IsFalse(Wheel(disabled, -120), "disabled");
            Assert.AreEqual(0, disabled.SelectedIndex);

            var empty = new ComboBox();

            empty.BeginInit();
            empty.EndInit();

            Assert.IsFalse(Wheel(empty, -120), "no items");
        });
    }

    [TestMethod]
    public void AComboThatOptsOut_KeepsTheWheelForItsParent()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = Create(selected: 0);

            ComboBoxWheel.SetIsEnabled(box, false);

            Assert.IsFalse(Wheel(box, -120));
            Assert.AreEqual(0, box.SelectedIndex);

            ComboBoxWheel.SetIsEnabled(box, true);

            Assert.IsTrue(Wheel(box, -120), "and on again");
            Assert.AreEqual(1, box.SelectedIndex);
        });
    }

    [TestMethod]
    public void TurningTheWheelOnTwice_StepsOnlyOnce()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = Create(selected: 0);

            ComboBoxWheel.SetIsEnabled(box, false);
            ComboBoxWheel.SetIsEnabled(box, true);
            ComboBoxWheel.SetIsEnabled(box, true);

            Wheel(box, -120);

            Assert.AreEqual(1, box.SelectedIndex, "One notch is one step.");
        });
    }

    [TestMethod]
    public void AHandledWheel_IsNotTakenAgain()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = Create(selected: 0);
            var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = box, Handled = true };

            box.RaiseEvent(args);

            Assert.AreEqual(0, box.SelectedIndex);
        });
    }

    private static ComboBox Create(int selected)
    {
        var box = new ComboBox();

        box.BeginInit();
        box.EndInit();

        for (int i = 0; i < 3; i++)
            box.Items.Add("item " + i);

        box.SelectedIndex = selected;

        return box;
    }

    // Raises a wheel notch on the combo box and says whether the handler took it.
    private static bool Wheel(ComboBox box, int delta)
    {
        var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = box };

        box.RaiseEvent(args);

        return args.Handled;
    }
}
