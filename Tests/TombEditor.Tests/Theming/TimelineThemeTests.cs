using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF;
using TestSupport;
using TombEditor.Features.FlybyTimeline.UI;

namespace TombEditor.Tests.Theming;

[TestClass]
[DoNotParallelize]
public class TimelineThemeTests
{
    [TestCleanup]
    public void RestoreDark()
        => StaUiThread.Run(() => ThemeManager.Apply(Theme.Dark));

    [TestMethod]
    public void TheDarkPaletteKeepsTheLookOfTheFormerLiterals()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var palette = FlybyTimelinePalette.Create();

            // These tokens equal the literal that stood here before (#6897BB marker, #313335 track, #B2B2B2 outline, alpha 60, 64, 153).
            Assert.AreEqual(Color.FromRgb(0x68, 0x97, 0xBB), ColorOf(palette.Marker));
            Assert.AreEqual(Color.FromRgb(0x31, 0x33, 0x35), ColorOf(palette.Track));
            Assert.AreEqual(Color.FromRgb(0xB2, 0xB2, 0xB2), ColorOf(palette.MarkerOutline.Brush));
            Assert.AreEqual(Color.FromArgb(60, 0x68, 0x97, 0xBB), ColorOf(palette.Selection));
            Assert.AreEqual(Color.FromArgb(64, 0x68, 0x97, 0xBB), ColorOf(palette.SpeedCurveFill));
            Assert.AreEqual(Color.FromArgb(153, 0xB2, 0xB2, 0xB2), ColorOf(palette.Playhead.Brush));
            Assert.AreEqual(Color.FromArgb(100, 0xB2, 0xB2, 0xB2), ColorOf(palette.CursorLine.Brush));
            Assert.AreEqual(Color.FromArgb(160, 0x5F, 0x65, 0x66), ColorOf(palette.GhostMarker));
        });
    }

    [TestMethod]
    public void ThePaletteFollowsTheTheme()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var dark = FlybyTimelinePalette.Create();

            ThemeManager.Apply(Theme.Light);

            var light = FlybyTimelinePalette.Create();

            Assert.AreNotEqual(ColorOf(dark.Track), ColorOf(light.Track));
            Assert.AreEqual(ColorOf(ThemeTokens.Brush("Brush_Surface_Sunken")), ColorOf(light.Track));
            Assert.AreEqual(ColorOf(ThemeTokens.Brush("Brush_Focus")), ColorOf(light.Marker));
        });
    }

    [TestMethod]
    public void TheControlResolvesItsPaletteAgainOnlyWhileLoaded()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var control = new FlybyTimelineControl();

            control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            var before = PaletteOf(control);

            ThemeManager.Apply(Theme.Light);

            var whileLoaded = PaletteOf(control);

            Assert.AreNotSame(before, whileLoaded);
            Assert.AreEqual(ColorOf(ThemeTokens.Brush("Brush_Surface_Sunken")), ColorOf(whileLoaded.Track));

            control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            ThemeManager.Apply(Theme.Dark);

            // An unloaded control is no longer subscribed to the static event, so a closed control is not kept alive by it.
            Assert.AreSame(whileLoaded, PaletteOf(control));
        });
    }

    [TestMethod]
    public void TheControlDrawsItsTrackAndRulerInTheColoursOfTheTheme()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var control = new FlybyTimelineControl();

            control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            foreach (var theme in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(theme);

                var track = ColorOf(ThemeTokens.Brush("Brush_Surface_Sunken"));
                var ruler = ColorOf(ThemeTokens.Brush("Brush_Surface_Header"));

                Assert.AreEqual(track, PixelAt(control, 7, 90), theme + " track");
                Assert.AreEqual(ruler, PixelAt(control, 7, 3), theme + " ruler");
            }

            control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        });
    }

    private static Color PixelAt(FlybyTimelineControl control, int x, int y)
    {
        control.Measure(new Size(300, 120));
        control.Arrange(new Rect(0, 0, 300, 120));
        control.UpdateLayout();

        var bitmap = new RenderTargetBitmap(300, 120, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(control);

        var pixel = new byte[4];

        bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);

        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }

    private static Color ColorOf(Brush brush)
        => ((SolidColorBrush)brush).Color;

    private static FlybyTimelinePalette PaletteOf(FlybyTimelineControl control)
    {
        var field = typeof(FlybyTimelineControl).GetField("_palette", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FlybyTimelineControl has no _palette field.");

        return (FlybyTimelinePalette)(field.GetValue(control) ?? throw new InvalidOperationException("The palette of the timeline is not created."));
    }
}
