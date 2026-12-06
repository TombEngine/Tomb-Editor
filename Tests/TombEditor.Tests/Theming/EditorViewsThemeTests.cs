using System.Windows;
using DarkUI.WPF;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.StatisticsBar;
using TombLib.LevelData;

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

            using var editor = new Editor(new ImmediateSynchronizationContext(), new Configuration(), Level.CreateSimpleLevel());

            var previous = Editor.Instance;
            Editor.Instance = editor;

            try
            {
                foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.Black, Theme.WinRoomEdit })
                {
                    ThemeManager.Apply(theme);

                    var statistics = new StatisticsBarView();

                    foreach (UIElement view in new UIElement[] { statistics, new ContentBrowserView(), new LevelScriptView(), new NodeEditorView() })
                    {
                        view.Measure(new Size(600, 400));
                        view.Arrange(new Rect(0, 0, 600, 400));
                        view.UpdateLayout();
                    }

                    statistics.Cleanup();
                }
            }
            finally
            {
                Editor.Instance = previous;
            }
        });
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
            => d(state);

        public override void Send(SendOrPostCallback d, object? state)
            => d(state);
    }
}
