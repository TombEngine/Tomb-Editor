using DarkUI.WPF;
using System.Windows;
using System.Windows.Media;
using TestSupport;
using TombLib.WPF.Features.ColorPicker;

namespace TombEditor.Tests;

/// <summary>
/// The size of the colour picker dialog (R9 slice X3, T6). The dialog is a <c>DialogView</c> of width 390 that the window of the dialog service sizes
/// to its content, so the golden is the height that the view takes in a window of that width. It was recorded with the picker of DarkUI.WPF, before
/// the dialog hosted the picker of the Toolkit, to show what the switch does to the size of the dialog.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ColorPickerWindowSizeTests
{
    // The window of the dialog service is 390 wide, which leaves 376 for the content (the frame of the window), and its height follows the
    // content (SizeToContent.Height). The view is laid out at that width without a window, so the frame of the system does not matter.
    private const double ContentWidth = 376.0;

    // The height that the view takes at that width, recorded on 2026-12-07 with the DarkUI.WPF picker, in Dark and in Light (the same).
    private const double ExpectedViewHeight = 507.0;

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
                    Assert.AreEqual(ExpectedViewHeight, view.ActualHeight, 0.5, theme + ": the height of the view");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static ColorPickerViewModel CreateViewModel()
        => new(Colors.Red, Enumerable.Repeat(Colors.White, 16));
}
