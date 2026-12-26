using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The corner radius aware focus visual draws the same pixels as the global focus visual while the radius is 0. The adorner is not part of the
/// pixel goldens (nothing shows it offscreen), so this test draws the two templates directly.
/// </summary>
[TestClass]
public class FocusVisualPixelTests
{
    [DataTestMethod]
    [DataRow(Theme.Dark, "ControlFocusVisualStyle")]
    [DataRow(Theme.Light, "ControlFocusVisualStyle")]
    [DataRow(Theme.WinRoomEdit, "ControlFocusVisualStyle")]
    [DataRow(Theme.Dark, "InputFocusVisualStyle")]
    [DataRow(Theme.WinRoomEdit, "InputFocusVisualStyle")]
    [DataRow(Theme.Dark, "TabFocusVisualStyle")]
    [DataRow(Theme.WinRoomEdit, "TabFocusVisualStyle")]
    public void FamilyFocusVisualStyle_DrawsTheSamePixelsAsTheSystemFocusVisual(Theme theme, string styleKey)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            foreach (Size size in new Size[] { new(60, 24), new(40, 40), new(17, 9) })
            {
                byte[] expected = ImageFiles.ReadPixels(Render(SystemParameters.FocusVisualStyleKey, size));
                byte[] actual = ImageFiles.ReadPixels(Render(styleKey, size));

                CollectionAssert.AreEqual(expected, actual, $"{size}");
            }
        });
    }

    private static BitmapSource Render(object styleKey, Size size)
    {
        var style = (Style)Application.Current.FindResource(styleKey);
        var template = (ControlTemplate)style.Setters.OfType<Setter>().Single(static setter => setter.Property == Control.TemplateProperty).Value;
        var control = new Control { Template = template, Width = size.Width, Height = size.Height };
        var host = new Border { Width = size.Width + 8, Height = size.Height + 8, Padding = new Thickness(4), Child = control, Background = Brushes.Gray };
        var hostSize = new Size(host.Width, host.Height);

        host.Measure(hostSize);
        host.Arrange(new Rect(hostSize));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)host.Width, (int)host.Height, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(host);

        return bitmap;
    }
}
