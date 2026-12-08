using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The title bar icon of <c>CustomWindowStyle</c> (round 4, F52): it is drawn at full strength. The half opacity it had was the look of a disabled icon, on an icon that is not disabled.
/// </summary>
[TestClass]
public class WindowTitleIconTests
{
    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    public void TheTitleBarIcon_IsDrawnAtFullOpacity(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            var pixel = new WriteableBitmap(1, 1, 96.0, 96.0, PixelFormats.Bgra32, null);
            var window = new Window
            {
                Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
                Icon = pixel,
                Title = "Keyboard Shortcuts",
                Content = new Border(),
                Width = 260,
                Height = 120,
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

                Image icon = Find<Image>(window, "titleIcon");

                Assert.AreEqual(1.0, icon.Opacity, "The title bar icon is not dimmed.");
                Assert.IsTrue(icon.IsVisible, "The icon is shown when the window has one.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static T Find<T>(Window window, string name)
        where T : FrameworkElement
    {
        return window.Template.FindName(name, window) as T ?? throw new AssertFailedException("No " + name + " in the template of the window.");
    }
}
