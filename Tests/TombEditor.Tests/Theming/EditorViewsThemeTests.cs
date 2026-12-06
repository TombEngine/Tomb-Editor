using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.Panel3D.ToolPalette;
using TombEditor.Features.StatisticsBar;
using TombLib.LevelData;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombEditor.Tests.Theming;

[TestClass]
[DoNotParallelize]
public class EditorViewsThemeTests
{
    [TestCleanup]
    public void RestoreDark()
        => UiThread.Run(() => ThemeManager.Apply(Theme.Dark));

    [TestMethod]
    public void TheViewsOfTheEditorLoadTheirXamlOnEveryTheme()
    {
        UiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            // The toolbox resolves its localization from the service locator.
            ServiceLocator.Configure(new ServiceCollection().AddSingleton<ILocalizationService>(_ => new LocalizationService()).BuildServiceProvider());

            using var editor = new Editor(new ImmediateSynchronizationContext(), new Configuration(), Level.CreateSimpleLevel());

            var previous = Editor.Instance;
            Editor.Instance = editor;

            try
            {
                foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.Black, Theme.WinRoomEdit })
                {
                    ThemeManager.Apply(theme);

                    var statistics = new StatisticsBarView();
                    var contentBrowser = new ContentBrowserView();
                    var nodeEditor = new NodeEditorView();

                    foreach (UIElement view in new UIElement[] { statistics, contentBrowser, new LevelScriptView(), nodeEditor })
                    {
                        view.Measure(new Size(600, 400));
                        view.Arrange(new Rect(0, 0, 600, 400));
                        view.UpdateLayout();
                    }

                    // The search field of the content browser is the DarkUI search box.
                    Assert.AreEqual(1, Descendants<SearchBox>(contentBrowser).Count(), theme + " search box");

                    // The textures of the node editor take the border colours of the theme, so they show on a light surface too.
                    Assert.AreEqual(TokenColor("Brush_Border"), ((SolidColorBrush)((GeometryDrawing)((DrawingBrush)nodeEditor.Resources["GripStripBrush"]).Drawing).Brush).Color, theme + " grip dots");
                    Assert.AreEqual(TokenColor("Brush_Border_Subtle"), ((SolidColorBrush)((GeometryDrawing)((DrawingBrush)nodeEditor.Resources["LockedHatchBrush"]).Drawing).Pen.Brush).Color, theme + " locked hatch");

                    AssertTheGridLinesShowOnTheCanvas(nodeEditor, theme);

                    statistics.Cleanup();

                    AssertTheToolboxIsMadeOfToolBarParts(editor, theme);
                }
            }
            finally
            {
                Editor.Instance = previous;
            }
        });
    }

    // A grid line (the strong border colour at its opacity) over the canvas is a colour that a person tells from the canvas, which a lighter step of the canvas colour is not on Light and Black.
    private static void AssertTheGridLinesShowOnTheCanvas(NodeEditorView nodeEditor, Theme theme)
    {
        nodeEditor.UpdateGridBrush(16.0);

        var canvas = ((SolidColorBrush)nodeEditor.rootCanvas.Background).Color;
        var line = ((SolidColorBrush)((GeometryDrawing)((DrawingBrush)nodeEditor.gridRectangle.Fill).Drawing).Pen.Brush);
        var over = Color.FromRgb(
            Blend(canvas.R, line.Color.R, line.Opacity),
            Blend(canvas.G, line.Color.G, line.Opacity),
            Blend(canvas.B, line.Color.B, line.Opacity));

        Assert.AreEqual(TokenColor("Brush_Surface_Sunken"), canvas, theme + " canvas");
        Assert.IsTrue(nodeEditor.rootCanvas.Background.IsFrozen && line.IsFrozen, theme + " frozen brushes");
        Assert.IsTrue(ColorContrast.GetRatio(canvas, over) >= 1.3, theme + " grid line contrast " + ColorContrast.GetRatio(canvas, over));
    }

    private static byte Blend(byte under, byte over, double opacity)
        => (byte)Math.Round((under * (1.0 - opacity)) + (over * opacity));

    private static void AssertTheToolboxIsMadeOfToolBarParts(Editor editor, Theme theme)
    {
        editor.Mode = EditorMode.ObjectPlacement;

        var toolbox = new ToolboxView();

        toolbox.Measure(new Size(40, 600));
        toolbox.Arrange(new Rect(0, 0, 40, 600));
        toolbox.UpdateLayout();

        var radios = Descendants<RadioButton>(toolbox).Where(radio => radio.Visibility == Visibility.Visible && radio.ActualWidth > 0).ToList();
        var separators = Descendants<Separator>(toolbox).Where(separator => separator.Visibility == Visibility.Visible && separator.ActualHeight > 0).ToList();

        Assert.IsTrue(radios.Count > 0, theme + " tools");
        Assert.IsTrue(separators.Count > 0, theme + " separators");

        // The tool buttons keep their size, and a separator is one line that fills the column.
        Assert.IsTrue(radios.All(radio => radio.ActualWidth == 26 && radio.ActualHeight == 22), theme + " tool size");
        Assert.IsTrue(separators.All(separator => separator.ActualHeight == 1 && separator.ActualWidth > 20), theme + " separator size");

        toolbox.Cleanup();
    }

    private static Color TokenColor(string key)
        => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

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

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
            => d(state);

        public override void Send(SendOrPostCallback d, object? state)
            => d(state);
    }
}
