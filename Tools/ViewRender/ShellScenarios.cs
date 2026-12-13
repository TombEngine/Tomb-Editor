using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DarkUI.WPF;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace ViewRender;

/// <summary>
/// The TombIDE shell window over the fakes of the shell tests (<c>ShellParts</c>: the real session manager, the real pages, a fixture project on a scratch folder), in the
/// states that a person reaches: the start page, the new project page, and the pages of an open project (not the Import Level page, which needs the file that is imported). The views of the shell are drawn without data on their own; these
/// pictures show them with the data of a project, inside the title bar, the sidebar and the status bar.
/// </summary>
internal static class ShellScenarios
{
    private const string WindowName = "TombIDE.Wpf.Views.ShellWindow";

    // The scenarios whose picture changes from run to run for a reason that cannot be removed; none today (the fixture folder has a fixed name, see FixtureWorkspace.cs).
    private static readonly HashSet<string> s_volatile = [];

    private static readonly (string Name, string PageId)[] s_pages =
    [
        ("levels", ShellPageIds.Levels),
        ("levels-new", ShellPageIds.NewLevel),
        ("levels-publish", ShellPageIds.Publish),
        ("update-engine", ShellPageIds.UpdateEngine),
        ("script", ShellPageIds.Script),
        ("plugins", ShellPageIds.Plugins),
        ("game", ShellPageIds.Game)
    ];

    /// <summary>Draws the shell window in each scenario.</summary>
    /// <param name="options">The options of the run.</param>
    /// <param name="folder">The theme folder that receives the pictures.</param>
    /// <returns>One row for each picture, or for each scenario that failed.</returns>
    public static List<ManifestRow> Render(RenderOptions options, string folder)
    {
        var rows = new List<ManifestRow>();
        var entry = new ViewEntry(WindowName, HostKind.Ide, typeof(ShellWindow));

        // The scenarios copy a few files of the repository into their fixture (the launcher, the icons) and read two folders in place; a file there that git does not track would reach
        // the pictures, and make them differ from checkout to checkout.
        if (FixtureSources.FindUntracked() is { Count: > 0 } untracked)
        {
            rows.Add(ManifestRow.Missing(WindowName + "@fixture-sources", HostKind.Ide, "failed", "files that git does not track in the folders that the fixture reads: " + string.Join(", ", untracked.Take(5))));

            return rows;
        }

        // The start page and the new project page, over a shell with no project.
        rows.Add(Draw(options, folder, entry, "start-page", static _ => Task.CompletedTask));
        rows.Add(Draw(options, folder, entry, "new-project", static async parts =>
        {
            parts.ShipPackage(EngineIds.Ten);
            parts.Shell.ShowNewProject();

            var page = (NewProjectViewModel)(parts.Shell.StartPage.Current ?? throw new InvalidOperationException("No new project page."));

            await page.LoadAsync();

            page.ProjectName = "Verdant Temple";
        }));

        // Every page of one open project: the window stays, the page changes.
        try
        {
            RenderHost.ResetEditor();

            using var parts = new ShellParts(static self => self.StandardPages());

            ProjectSessionViewModel session = Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

            // The Game page reads and measures the pictures of the project on the thread pool, and reports how many problems they have to the status bar of every page. What the status bar
            // says depends on whether that work has finished, which is a matter of time (the first decode of a process is slow), so the scenarios wait for it.
            if (session.GetPage(ShellPageIds.Game) is GamePageViewModel game)
                Await(game.Loaded);
            DockPanel host = CreateHost(new ShellWindow(parts.Shell));

            foreach ((string name, string pageId) in s_pages)
                rows.Add(DrawPage(options, folder, entry, host, "page-" + name, () =>
                {
                    bool reached = session.NavigateTo(pageId);

                    // A page that is made again for each visit (the Game page is not reusable on every engine) is waited for too.
                    if (session.CurrentPage is GamePageViewModel visited)
                        Await(visited.Loaded);

                    return reached;
                }));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            rows.Add(ManifestRow.Missing(WindowName + "@pages", HostKind.Ide, "failed", reason.GetType().Name + ": " + reason.Message));
        }

        return rows;
    }

    private static ManifestRow Draw(RenderOptions options, string folder, ViewEntry entry, string scenario, Func<ShellParts, Task> reach)
    {
        try
        {
            RenderHost.ResetEditor();

            using var parts = new ShellParts(static self => self.StandardPages());

            Await(reach(parts));

            return DrawPage(options, folder, entry, CreateHost(new ShellWindow(parts.Shell)), scenario, () => true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            return ManifestRow.Missing(WindowName + "@" + scenario, HostKind.Ide, "failed", reason.GetType().Name + ": " + reason.Message);
        }
    }

    // A window that is not shown has no visual tree of its own, so the window is not drawn: its title bar and its content are, one under the other. The frame that the window style
    // draws around them (the border and the caption buttons) is not part of the picture.
    private static DockPanel CreateHost(ShellWindow window)
    {
        var host = new DockPanel { Width = window.Width, Height = window.Height, Background = window.Background, UseLayoutRounding = true };
        var titleBar = (FrameworkElement)(WindowOptions.GetTitleBarContent(window) ?? throw new InvalidOperationException("The window has no title bar."));
        var content = (FrameworkElement)(window.Content ?? throw new InvalidOperationException("The window has no content."));

        window.Content = null;
        titleBar.Height = WindowOptions.GetTitleBarHeight(window);
        DockPanel.SetDock(titleBar, Dock.Top);
        host.DataContext = window.DataContext;
        host.Children.Add(titleBar);
        host.Children.Add(content);

        return host;
    }

    private static ManifestRow DrawPage(RenderOptions options, string folder, ViewEntry entry, DockPanel window, string scenario, Func<bool> navigate)
    {
        string name = WindowName + "@" + scenario;

        try
        {
            _ = navigate();

            RenderHost.Quiesce();

            Picture picture = Renderer.Capture(window, entry, options);

            return ManifestRow.Save(folder, name, HostKind.Ide, picture, "ShellViewModel", s_volatile.Contains(scenario) ? ManifestRow.VolatileNote + " " + scenario : string.Empty);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            return ManifestRow.Missing(name, HostKind.Ide, "failed", reason.GetType().Name + ": " + reason.Message);
        }
    }

    // The continuations of the shell need the dispatcher of this thread, so a wait runs it.
    private static T Await<T>(Task<T> task)
    {
        Pump(task);

        return task.GetAwaiter().GetResult();
    }

    private static void Await(Task task)
    {
        Pump(task);
        task.GetAwaiter().GetResult();
    }

    private static void Pump(Task task)
    {
        if (task.IsCompleted)
            return;

        var frame = new DispatcherFrame();

        _ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
        Dispatcher.PushFrame(frame);
    }
}
