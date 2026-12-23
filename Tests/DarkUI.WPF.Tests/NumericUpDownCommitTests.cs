using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// When <see cref="NumericUpDown"/> reads its text back into its value: only after an edit. The text can show fewer digits than the value has, so a box that is only passed through must
/// not round the value.
/// </summary>
[TestClass]
public class NumericUpDownCommitTests
{
    private const double MetasequoiaScale = 1.0 / 1024.0;

    [TestMethod]
    public void LeavingABoxThatNobodyEdited_KeepsTheDigitsThatItDoesNotShow()
    {
        DarkUiTestHost.Run(() =>
        {
            NumericUpDown box = Create(MetasequoiaScale, "F4");

            Leave(box);

            Assert.AreEqual(MetasequoiaScale, box.Value);
        });
    }

    [TestMethod]
    public void LeavingABoxThatNobodyEdited_DoesNotWriteToTheSourceOfItsBinding()
    {
        DarkUiTestHost.Run(() =>
        {
            var source = new Holder { Number = 0.126 };
            var box = new NumericUpDown { DecimalPlaces = 2 };

            BindingOperations.SetBinding(box, NumericUpDown.ValueProperty, new Binding(nameof(Holder.Number)) { Source = source, Mode = BindingMode.TwoWay });
            Arrange(box);

            Leave(box);

            Assert.AreEqual(0.126, source.Number);
        });
    }

    [TestMethod]
    public void AnEditedText_IsCommittedOnce_AndNotRoundedAfterwards()
    {
        DarkUiTestHost.Run(() =>
        {
            NumericUpDown box = Create(1.0, "F2");

            box.TextBox!.Text = 0.125.ToString(CultureInfo.CurrentCulture);
            Press(box, Key.Enter);

            Assert.AreEqual(0.125, box.Value, "Enter commits the edit.");
            Assert.AreEqual(0.125.ToString("F2", CultureInfo.CurrentCulture), box.TextBox.Text);

            Press(box, Key.Enter);
            Leave(box);

            Assert.AreEqual(0.125, box.Value, "The shown text is not read back.");
        });
    }

    [TestMethod]
    public void Escape_IsTakenOnlyWhileThereIsAnEditToRevert()
    {
        DarkUiTestHost.Run(() =>
        {
            NumericUpDown box = Create(0.125, "F2");

            Assert.IsFalse(Press(box, Key.Escape), "Nothing is edited, so Escape goes on to the dialog.");

            box.TextBox!.Text = "7";

            Assert.IsTrue(Press(box, Key.Escape), "The edit is reverted.");
            Assert.AreEqual(0.125, box.Value);
            Assert.IsFalse(Press(box, Key.Escape));
        });
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Escape_WithAnEdit_RevertsIt_AndGoesOnOnlyToACancelButton(bool hasCancelButton)
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new NumericUpDown { FormatString = "F2", Value = 0.125 };

            var window = new Window
            {
                Content = new StackPanel { Children = { box, new Button { IsCancel = hasCancelButton } } },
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
                window.Show();
                window.UpdateLayout();
                box.TextBox!.Text = "7";

                Assert.AreEqual(!hasCancelButton, Press(box, Key.Escape));
                Assert.AreEqual(0.125, box.Value);
                Assert.AreNotEqual("7", box.TextBox.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static NumericUpDown Create(double value, string format)
    {
        var box = new NumericUpDown { FormatString = format, Value = value };

        Arrange(box);

        return box;
    }

    // A number box needs a layout pass to have its template.
    private static void Arrange(NumericUpDown box)
    {
        var host = new Border { Child = box };

        host.Measure(new Size(120, 30));
        host.Arrange(new Rect(0, 0, 120, 30));
        host.UpdateLayout();

        Assert.IsNotNull(box.TextBox);
    }

    private static void Leave(NumericUpDown box)
        => box.TextBox!.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent, box.TextBox));

    // Raises a key on the text box, first the preview and then, when nothing took it, the key itself; says whether the preview was taken.
    private static bool Press(NumericUpDown box, Key key)
    {
        using var source = new HwndSource(0, 0, 0, 0, 0, string.Empty, IntPtr.Zero);
        var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent };

        box.TextBox!.RaiseEvent(preview);

        if (!preview.Handled)
            box.TextBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = UIElement.KeyDownEvent });

        return preview.Handled;
    }

    private sealed class Holder
    {
        public double Number { get; set; }
    }
}
