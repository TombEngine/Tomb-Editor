using System.Windows;
using System.Windows.Controls;
using Nickelony.Toolkit.QuickPick;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Palette;

namespace TombLib.Workbench.Tests.Palette;

[TestClass]
public class WorkbenchPalettePresenterTests
{
    [TestMethod]
    public void ThePopupFollowsTheSessionAndAModeThatWasAddedAfterwards()
    {
        WpfTestHost.Run(() =>
        {
            using var commands = new CommandHost();
            using var palette = new PaletteHost(commands);
            var content = new Grid();
            Window window = CreateWindow(content);

            try
            {
                using var presenter = new WorkbenchPalettePresenter(palette, content);

                Assert.IsFalse(presenter.IsOpen);

                palette.Open(PaletteModes.Commands);
                WpfTestHost.WaitUntil(() => presenter.IsOpen, "the popup to open with the session");

                palette.Dismiss();
                WpfTestHost.WaitUntil(() => !presenter.IsOpen, "the popup to close with the session");

                using IDisposable handle = palette.AddMode(PaletteModes.Line, new LineProvider());

                palette.Open(PaletteModes.Line);
                WpfTestHost.WaitUntil(() => presenter.IsOpen, "the popup to open for the mode that was added after the presenter");
                Assert.IsNotNull(presenter.Box);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Window CreateWindow(UIElement content)
    {
        var window = new Window
        {
            Content = content,
            Width = 640,
            Height = 360,
            Left = -10000,
            Top = -10000,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        window.Show();

        return window;
    }

    private sealed class LineProvider : IQuickPickProvider
    {
        public string Prefix => ":";

        public string Name => "Go to Line";

        public string Placeholder => "Type a line";

        public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<QuickPickItem>>([]);

        public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
