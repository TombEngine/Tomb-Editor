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

namespace TombEditor.Tests.Theming;

[TestClass]
[DoNotParallelize]
public class EditorViewsThemeTests
{
    [TestCleanup]
    public void RestoreDark()
        => WpfTestHost.Run(() => ThemeManager.Apply(Theme.Dark));

    [TestMethod]
    public void TheViewsOfTheEditorLoadTheirXamlOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            DarkUiTestApplication.Install(WpfTestHost.Application);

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
