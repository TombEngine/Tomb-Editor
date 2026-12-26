using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF;
using TestSupport;
using TombEditor.Features.StatusBar;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Theming;

[TestClass]
[DoNotParallelize]
public class StatusBarViewThemeTests
{
    [TestCleanup]
    public void RestoreDark()
        => StaUiThread.Run(() => ThemeManager.Apply(Theme.Dark));

    [TestMethod]
    public void TheBandAndTheTextsComeFromTheStatusBarTokensOnEveryTheme()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());

            var previous = Editor.Instance;
            Editor.Instance = editor;

            try
            {
                foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.Black, Theme.WinRoomEdit })
                {
                    ThemeManager.Apply(theme);

                    // A view outside a window does not follow a theme change, so each theme gets its own view.
                    var view = new StatusBarView();

                    TestPanels.Of(editor).Attach(view);

                    var band = ((SolidColorBrush)Application.Current.FindResource("Brush_StatusBar_Background")).Color;
                    var text = ((SolidColorBrush)Application.Current.FindResource("Brush_StatusBar_Text")).Color;

                    view.Measure(new Size(400, 40));
                    view.Arrange(new Rect(0, 0, 400, view.DesiredSize.Height));
                    view.UpdateLayout();

                    // The right end of the band holds no text, below the top rule.
                    Assert.AreEqual(band, PixelAt(view, 390, (int)view.DesiredSize.Height - 3), theme + " band");

                    var texts = Descendants<TextBlock>(view).ToList();

                    Assert.IsTrue(texts.Count >= 4, theme + " texts");
                    Assert.IsTrue(texts.All(textBlock => ((SolidColorBrush)textBlock.Foreground).Color == text), theme + " text colour");

                    view.Cleanup();
                }
            }
            finally
            {
                Editor.Instance = previous;
            }
        });
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            if (child is T match)
                yield return match;

            foreach (var nested in Descendants<T>(child))
                yield return nested;
        }
    }

    private static Color PixelAt(FrameworkElement element, int x, int y)
    {
        var bitmap = new RenderTargetBitmap(400, (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(element);

        var pixel = new byte[4];

        bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);

        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
            => d(state);

        public override void Send(SendOrPostCallback d, object? state)
            => d(state);
    }
}
