using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The wheel on <see cref="NumericUpDown"/>: by default only a number box that has the focus changes its value, so an unfocused one leaves the wheel to its page; the app-wide
/// <see cref="WheelBehavior.RequireFocus"/> switches wheel-on-hover on, and <see cref="NumericUpDown.RequireFocusForMouseWheel"/> on the control wins over it.
/// </summary>
[TestClass]
public class NumericUpDownWheelTests
{
    [TestMethod]
    public void AnUnfocusedNumberBox_LeavesTheWheelToItsPage_ByDefault()
    {
        DarkUiTestHost.Run(() =>
        {
            Assert.IsTrue(WheelBehavior.RequireFocus);

            NumericUpDown box = Create();

            Assert.IsNull(box.RequireFocusForMouseWheel);
            Assert.IsFalse(Wheel(box, 120), "the wheel is not taken");
            Assert.AreEqual(5.0, box.Value);
        });
    }

    [TestMethod]
    public void AnUnfocusedNumberBox_InAScrollViewer_LetsTheWheelScrollTheViewer()
    {
        DarkUiTestHost.Run(() =>
        {
            NumericUpDown box = Create();
            var panel = new StackPanel();

            panel.Children.Add(box);
            panel.Children.Add(new Border { Height = 1000 });

            var viewer = new ScrollViewer { Content = panel, Width = 200, Height = 100 };

            viewer.Measure(new Size(200, 100));
            viewer.Arrange(new Rect(0, 0, 200, 100));
            viewer.UpdateLayout();

            if (!Wheel(box, -120))
                Inner(box).RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.MouseWheelEvent, Source = Inner(box) });

            viewer.UpdateLayout();

            Assert.AreEqual(5.0, box.Value, "The number box keeps its value.");
            Assert.IsTrue(viewer.VerticalOffset > 0, "The viewer scrolled.");
        });
    }

    [TestMethod]
    public void TheAppWideSetting_LetsAnUnfocusedNumberBoxChangeOnHover_AndTheControlPropertyWins()
    {
        DarkUiTestHost.Run(() =>
        {
            bool before = WheelBehavior.RequireFocus;

            try
            {
                WheelBehavior.RequireFocus = false;

                NumericUpDown box = Create();

                Assert.IsTrue(Wheel(box, 120), "on hover");
                Assert.AreEqual(6.0, box.Value);

                box.RequireFocusForMouseWheel = true;

                Assert.IsFalse(Wheel(box, 120), "the number box that requires the focus wins over the app");
                Assert.AreEqual(6.0, box.Value);

                WheelBehavior.RequireFocus = true;
                box.RequireFocusForMouseWheel = false;

                Assert.IsTrue(Wheel(box, 120), "and the number box that reacts on hover wins over the default");
                Assert.AreEqual(7.0, box.Value);
            }
            finally
            {
                WheelBehavior.RequireFocus = before;
            }
        });
    }

    [TestMethod]
    public void TheSmallTurnsOfATouchpad_ChangeTheNumberOnceTheyAreANotch()
    {
        DarkUiTestHost.Run(() =>
        {
            NumericUpDown box = Create();

            box.RequireFocusForMouseWheel = false;

            for (int i = 0; i < 15; i++)
                Assert.IsTrue(Wheel(box, 15), "A part of a step is taken too.");

            Assert.AreEqual(6.0, box.Value);

            Wheel(box, 15);
            Assert.AreEqual(7.0, box.Value);

            Wheel(box, -120);
            Assert.AreEqual(6.0, box.Value);
        });
    }

    [TestMethod]
    public void AFocusedNumberBox_ChangesWithTheWheel_ByDefault()
    {
        DarkUiTestHost.Run(() =>
        {
            NumericUpDown box = Create();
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
                window.UpdateLayout();

                // The text box inside the number box takes the keyboard focus.
                Assert.IsTrue(box.Focus() || FindTextBox(box)?.Focus() == true, "The focus moved into the number box.");

                Assert.IsTrue(box.IsKeyboardFocusWithin, "The number box has the keyboard focus.");
                Assert.IsTrue(Wheel(box, 120), "a focused number box takes the wheel");
                Assert.AreEqual(6.0, box.Value);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static TextBox? FindTextBox(DependencyObject root)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

            if (child is TextBox textBox)
                return textBox;

            if (FindTextBox(child) is { } found)
                return found;
        }

        return null;
    }

    private static NumericUpDown Create()
        => new() { Minimum = 0, Maximum = 10, Increment = 1, Value = 5 };

    // The pointer is over the text box inside the number box (PART_TextBox), so that is where the wheel starts.
    private static UIElement Inner(NumericUpDown box)
    {
        // A number box needs a layout pass to have its template: a bare one is put in a host and measured.
        if (box.Parent is null)
        {
            var host = new Border { Child = box };

            host.Measure(new Size(120, 30));
            host.Arrange(new Rect(0, 0, 120, 30));
        }

        box.ApplyTemplate();

        return box.TextBox ?? FindTextBox(box) ?? throw new InvalidOperationException("The template has no text box.");
    }

    // Raises a wheel notch on the text box of the number box and says whether the number box took it.
    private static bool Wheel(NumericUpDown box, int delta)
    {
        UIElement source = Inner(box);
        var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = source };

        source.RaiseEvent(args);

        return args.Handled;
    }
}
