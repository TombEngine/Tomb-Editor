using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="ComboBoxWheel"/>: a closed, enabled combo box that has the focus steps through its items by one per notch and takes the wheel, an unfocused one leaves the wheel to its
/// page unless the app opted into wheel-on-hover (<see cref="WheelBehavior.RequireFocus"/>), an open list scrolls as usual, and a combo box can opt out. The implicit styles of the combo box and of
/// the searchable combo box turn it on.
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
    public void TheSmallTurnsOfATouchpad_StepOnceTheyAreANotch_AndDoNotScrollThePage()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = Create(selected: -1);

            for (int i = 0; i < 7; i++)
                Assert.IsTrue(Wheel(box, -15), "A part of a step is taken too.");

            Assert.AreEqual(-1, box.SelectedIndex);

            Wheel(box, -15);
            Assert.AreEqual(0, box.SelectedIndex);

            for (int i = 0; i < 8; i++)
                Wheel(box, -15);

            Assert.AreEqual(1, box.SelectedIndex);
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

    [TestMethod]
    public void AnUnfocusedCombo_LeavesTheWheelToItsPage_ByDefault()
    {
        DarkUiTestHost.Run(() =>
        {
            Assert.IsTrue(WheelBehavior.RequireFocus, "The default of the app-wide setting.");

            ComboBox box = CreateUnfocused(selected: 1);

            Assert.IsNull(ComboBoxWheel.GetRequireFocus(box));
            Assert.IsFalse(Wheel(box, -120), "the wheel is not taken");
            Assert.AreEqual(1, box.SelectedIndex);
        });
    }

    [TestMethod]
    public void AnUnfocusedCombo_InAScrollViewer_LetsTheWheelScrollTheViewer()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = CreateUnfocused(selected: 1);
            var panel = new StackPanel();

            panel.Children.Add(box);
            panel.Children.Add(new Border { Height = 1000 });

            var viewer = new ScrollViewer { Content = panel, Width = 200, Height = 100 };

            viewer.Measure(new Size(200, 100));
            viewer.Arrange(new Rect(0, 0, 200, 100));
            viewer.UpdateLayout();

            Assert.IsTrue(viewer.ScrollableHeight > 0, "The page scrolls.");

            WheelThroughTheTree(box, -120);
            viewer.UpdateLayout();

            Assert.AreEqual(1, box.SelectedIndex, "The combo box keeps its item.");
            Assert.IsTrue(viewer.VerticalOffset > 0, "The viewer scrolled.");
        });
    }

    [TestMethod]
    public void TheAppWideSetting_LetsAnUnfocusedComboStepOnHover_AndTheComboBoxPropertyWins()
    {
        DarkUiTestHost.Run(() =>
        {
            bool before = WheelBehavior.RequireFocus;

            try
            {
                WheelBehavior.RequireFocus = false;

                ComboBox box = CreateUnfocused(selected: 0);

                Assert.IsTrue(Wheel(box, -120), "on hover");
                Assert.AreEqual(1, box.SelectedIndex);

                ComboBoxWheel.SetRequireFocus(box, true);

                Assert.IsFalse(Wheel(box, -120), "the combo box that requires the focus wins over the app");
                Assert.AreEqual(1, box.SelectedIndex);

                WheelBehavior.RequireFocus = true;
                ComboBoxWheel.SetRequireFocus(box, false);

                Assert.IsTrue(Wheel(box, -120), "and the combo box that reacts on hover wins over the default");
                Assert.AreEqual(2, box.SelectedIndex);
            }
            finally
            {
                WheelBehavior.RequireFocus = before;
            }
        });
    }

    [TestMethod]
    public void ASearchableCombo_FollowsTheSameRule_WithTheWheelStartingInsideItsTemplate()
    {
        DarkUiTestHost.Run(() =>
        {
            bool before = WheelBehavior.RequireFocus;

            try
            {
                var box = new SearchableComboBox();

                box.BeginInit();
                box.EndInit();

                for (int i = 0; i < 3; i++)
                    box.Items.Add("item " + i);

                box.SelectedIndex = 0;

                Assert.IsNotNull(Inner(box), "The template has a face.");
                Assert.AreNotSame(box, Inner(box), "The wheel starts on a part of the template, not on the box.");
                Assert.IsFalse(Wheel(box, -120), "Unfocused, the searchable box leaves the wheel to the page.");
                Assert.AreEqual(0, box.SelectedIndex);

                WheelBehavior.RequireFocus = false;

                Assert.IsTrue(Wheel(box, -120), "On hover when the app asks for it.");
                Assert.AreEqual(1, box.SelectedIndex);
            }
            finally
            {
                WheelBehavior.RequireFocus = before;
            }
        });
    }

    [TestMethod]
    public void AFocusedClosedCombo_StepsWithTheWheel_ByDefault()
    {
        DarkUiTestHost.Run(() =>
        {
            ComboBox box = CreateUnfocused(selected: 0);
            var window = new Window
            {
                Content = box,
                Width = 200,
                Height = 100,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false
            };

            try
            {
                window.Show();
                window.Activate();
                box.Focus();

                Assert.IsTrue(box.IsKeyboardFocusWithin, "The combo box has the keyboard focus.");
                Assert.IsTrue(Wheel(box, -120), "a focused combo box takes the wheel");
                Assert.AreEqual(1, box.SelectedIndex);
            }
            finally
            {
                window.Close();
            }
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

        // The stepping tests do not depend on the focus, so the combo box reacts on hover; the focus rules have tests of their own.
        ComboBoxWheel.SetRequireFocus(box, false);

        return box;
    }

    private static ComboBox CreateUnfocused(int selected)
    {
        ComboBox box = Create(selected);

        box.ClearValue(ComboBoxWheel.RequireFocusProperty);

        return box;
    }

    // Raises a wheel notch the way the input system does, tunneling first and bubbling when nothing took it, so that the ScrollViewer around the combo box can react.
    private static void WheelThroughTheTree(ComboBox box, int delta)
    {
        if (Wheel(box, delta))
            return;

        UIElement source = Inner(box);

        source.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = source });
    }

    // The pointer is over the closed face of the combo box, not over the box itself: the toggle button of its template (or its content), which is where the wheel starts.
    private static UIElement Inner(ComboBox box)
    {
        box.ApplyTemplate();

        return Descendants<ToggleButton>(box).FirstOrDefault() ?? Descendants<ContentPresenter>(box).FirstOrDefault() ?? (UIElement)box;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                yield return match;

            foreach (T inner in Descendants<T>(child))
                yield return inner;
        }
    }

    // Raises a wheel notch on the combo box and says whether the handler took it.
    private static bool Wheel(ComboBox box, int delta)
    {
        UIElement source = Inner(box);
        var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = source };

        source.RaiseEvent(args);

        return args.Handled;
    }
}
