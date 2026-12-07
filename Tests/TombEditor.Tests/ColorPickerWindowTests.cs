using DarkUI.WPF;
using Nickelony.Toolkit.ColorPicker.Wpf;
using Nickelony.Toolkit.ColorSpaces;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TestSupport;
using TombLib.WPF.Features.ColorPicker;

namespace TombEditor.Tests;

/// <summary>
/// The colour picker dialog (R9 slice X3, T6): its size, and what it hosts. The dialog is a <c>DialogView</c> of width 390 that the window of the dialog service sizes
/// to its content, so the golden is the height that the view takes in a window of that width.
/// </summary>
/// <remarks>
/// The golden was recorded with the picker of DarkUI.WPF (507 px) before the dialog hosted the picker of the Toolkit. The switch makes the dialog 71 px
/// shorter on purpose: the picker has its own OK and Cancel buttons and its custom colors are a palette in the picker, so the dialog loses the group
/// box, the swatch list and its own button row, and the square is 140 px high where the old surface was 190. The width is unchanged. The value below
/// is the one of the Toolkit picker.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class ColorPickerWindowTests
{
    // The window of the dialog service is 390 wide, which leaves 376 for the content (the frame of the window), and its height follows the
    // content (SizeToContent.Height). The view is laid out at that width without a window, so the frame of the system does not matter.
    private const double ContentWidth = 376.0;

    // The height that the view takes at that width, in Dark and in Light (the same): 507 with the DarkUI.WPF picker, 435.92 with the Toolkit picker.
    private const double ExpectedViewHeight = 435.92;

    [TestMethod]
    public void TheColourPickerWindowKeepsItsSize_OnDarkAndLight()
    {
        StaUiThread.Run(() =>
        {
            try
            {
                foreach (Theme theme in new[] { Theme.Dark, Theme.Light })
                {
                    ThemeManager.Apply(theme);

                    var view = new ColorPickerWindow { DataContext = CreateViewModel() };

                    view.Measure(new Size(ContentWidth, double.PositiveInfinity));
                    view.Arrange(new Rect(0.0, 0.0, ContentWidth, view.DesiredSize.Height));
                    view.UpdateLayout();

                    Assert.AreEqual(ContentWidth, view.ActualWidth, 0.5, theme + ": the width of the view");
                    Assert.AreEqual(ExpectedViewHeight, view.ActualHeight, 1.0, theme + ": the height of the view");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheColourPickerWindow_HostsAnExpandedPickerWithoutAlpha_ThatFollowsTheViewModelLive()
    {
        StaUiThread.Run(() =>
        {
            var viewModel = CreateViewModel();
            var view = new ColorPickerWindow { DataContext = viewModel };

            view.Measure(new Size(ContentWidth, double.PositiveInfinity));
            view.Arrange(new Rect(0.0, 0.0, ContentWidth, view.DesiredSize.Height));
            view.UpdateLayout();

            var picker = (ColorPicker)view.FindName("Picker");
            ArgbColor blue = ArgbColor.FromRgb(0, 0, 255);
            ArgbColor green = ArgbColor.FromRgb(0, 255, 0);

            Assert.IsTrue(picker.IsExpanded, "the square, the sliders and the fields show");
            Assert.IsFalse(picker.IsAlphaEnabled, "the editors have no alpha");
            Assert.IsTrue(picker.UpdateColorLive, "the color follows every step of a drag");
            Assert.AreSame(viewModel.Labels, picker.Labels);
            CollectionAssert.AreEqual(new[] { viewModel.CustomColors }, picker.Palettes?.ToArray());
            Assert.AreEqual(viewModel.SelectedColor, picker.Color, "the picker opens on the color of the view model");

            viewModel.SelectedColor = blue;

            Assert.AreEqual(blue, picker.Color, "the view model reaches the picker");

            picker.Color = green;

            Assert.AreEqual(green, viewModel.SelectedColor, "the picker reaches the view model");
        });
    }

    [TestMethod]
    public void TheButtonsOfThePicker_EndTheDialog_AcceptedOrNot()
    {
        StaUiThread.Run(() =>
        {
            foreach (bool accept in new[] { true, false })
            {
                var viewModel = CreateViewModel();
                var view = new ColorPickerWindow { DataContext = viewModel };

                view.Measure(new Size(ContentWidth, double.PositiveInfinity));
                view.Arrange(new Rect(0.0, 0.0, ContentWidth, view.DesiredSize.Height));
                view.UpdateLayout();

                var picker = (ColorPicker)view.FindName("Picker");

                if (accept)
                    picker.Commit();
                else
                    picker.Cancel();

                Assert.AreEqual(accept, viewModel.DialogResult);
            }
        });
    }

    [TestMethod]
    public void SixHexDigitsWithoutAHash_AreTakenByTheHexFieldOfThePicker()
    {
        // P5 of the R8 plan. ArgbColor.TryParse alone wants the # (it is not changed upstream); the hex field of the picker adds it to what a user types or pastes.
        StaUiThread.Run(() =>
        {
            var viewModel = CreateViewModel();
            var view = new ColorPickerWindow { DataContext = viewModel };

            view.Measure(new Size(ContentWidth, double.PositiveInfinity));
            view.Arrange(new Rect(0.0, 0.0, ContentWidth, view.DesiredSize.Height));
            view.UpdateLayout();

            var picker = (ColorPicker)view.FindName("Picker");
            var field = (TextBox)picker.Template.FindName("PART_HexField", picker);

            field.Text = "FF8800";

            using var source = new HwndSource(new HwndSourceParameters());

            field.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = field });

            Assert.AreEqual(ArgbColor.FromRgb(0xFF, 0x88, 0x00), viewModel.SelectedColor, "the field applies the digits");
            Assert.IsFalse(ColorPicker.GetIsInvalid(field), "and does not mark them as invalid");
            Assert.AreEqual(true, viewModel.DialogResult, "Enter in the field commits");
        });
    }

    private static ColorPickerViewModel CreateViewModel()
        => new(ArgbColor.FromRgb(255, 0, 0), Enumerable.Repeat<ArgbColor?>(null, 16));
}
