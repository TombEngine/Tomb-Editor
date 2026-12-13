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
    internal const string WindowName = "TombIDE.Wpf.Views.ShellWindow";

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
        // The fixture folders have fixed names (the shell shows them), so two runs at the same time would delete each other's folders; the second waits for the first.
        using var turn = new Mutex(initiallyOwned: false, @"Local\ViewRender-fixtures");

        try
        {
            _ = turn.WaitOne(TimeSpan.FromMinutes(30));
        }
        catch (AbandonedMutexException)
        {
            // The run that held it ended without releasing it; the folders it left are emptied by the numbers that are used again.
        }

        try
        {
            return RenderScenarios(options, folder);
        }
        finally
        {
            turn.ReleaseMutex();
        }
    }

    private static List<ManifestRow> RenderScenarios(RenderOptions options, string folder)
    {
        var rows = new List<ManifestRow>();
        var entry = new ViewEntry(WindowName, HostKind.Ide, typeof(ShellWindow));

        // The scenarios copy a few files of the repository into their fixture (the launcher, the icons) and read two folders in place; a file there that git does not track would reach
        // the pictures, and make them differ from checkout to checkout.
        try
        {
            if (FixtureSources.FindUntracked() is { Count: > 0 } untracked)
            {
                rows.Add(ManifestRow.Missing(WindowName + "@fixture-sources", HostKind.Ide, "failed", "files that git does not track in the folders that the fixture reads: " + string.Join(", ", untracked.Take(5))));

                return rows;
            }
        }
        catch (InvalidOperationException exception)
        {
            rows.Add(ManifestRow.Missing(WindowName + "@fixture-sources", HostKind.Ide, "failed", exception.Message));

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

            WaitForShell(parts, session);

            DockPanel host = CreateHost(new ShellWindow(parts.Shell));

            foreach ((string name, string pageId) in s_pages)
                rows.Add(DrawPage(options, folder, entry, host, "page-" + name, () =>
                {
                    bool reached = session.NavigateTo(pageId);

                    // A page that is made again for each visit is waited for too.
                    WaitForShell(parts, session);

                    return reached;
                }));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            rows.Add(ManifestRow.Missing(WindowName + "@pages", HostKind.Ide, "failed", reason.GetType().Name + ": " + reason.Message));
        }

        // The pages and parts that the scenarios above draw empty, with data (ShellDataScenarios.cs).
        rows.AddRange(ShellDataScenarios.Render(options, folder, entry));

        DeleteFixtureFolder();

        return rows;
    }

    // What the workspaces left (a folder that a scanner held for a moment): the run removes its fixtures when it is done.
    private static void DeleteFixtureFolder()
    {
        try
        {
            Directory.Delete(Path.Combine(Path.GetTempPath(), "ViewRender-fixtures"), recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The system cleans the temporary folder; the next run empties the numbers it uses.
        }
    }

    private static ManifestRow Draw(RenderOptions options, string folder, ViewEntry entry, string scenario, Func<ShellParts, Task> reach)
    {
        try
        {
            RenderHost.ResetEditor();

            using var parts = new ShellParts(static self => self.StandardPages());

            Await(reach(parts));
            WaitForShell(parts, null);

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
    internal static DockPanel CreateHost(ShellWindow window, double? height = null)
    {
        var host = new DockPanel { Width = window.Width, Height = height ?? window.Height, Background = window.Background, UseLayoutRounding = true };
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

    internal static ManifestRow DrawPage(RenderOptions options, string folder, ViewEntry entry, DockPanel window, string scenario, Func<bool> navigate)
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

    // The shell starts work on the thread pool and does not wait for it: the Game page reads and measures the pictures of the project, the engine status reads the installed version and the
    // latest package (the status bar and the notices of every page show it), the Level Manager and the Plugin Manager list their items, the start page and the switcher read the recent
    // projects. What a picture shows depends on whether that work has finished, which is a matter of time, so every task that the view models expose is awaited, twice because the
    // answer of one can start another.
    internal static void WaitForShell(ShellParts parts, ProjectSessionViewModel? session)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            Await(parts.StartPage.Refreshed);
            Await(parts.Switcher.RecentsRefreshed);

            if (session is not null)
            {
                Await(parts.EngineStatus.For(session).RefreshAsync(force: false));

                foreach ((_, string pageId) in s_pages)
                {
                    if (session.GetPage(pageId) is { } reusable)
                        AwaitLoaded(reusable);
                }

                if (session.CurrentPage is { } current)
                    AwaitLoaded(current);
            }

            RenderHost.Quiesce();
        }
    }

    // A page that starts its own work exposes it as a public Loaded task.
    private static void AwaitLoaded(object page)
    {
        if (page.GetType().GetProperty("Loaded")?.GetValue(page) is Task loaded)
            Await(loaded);
    }

    // The continuations of the shell need the dispatcher of this thread, so a wait runs it.
    internal static T Await<T>(Task<T> task)
    {
        Pump(task);

        return task.GetAwaiter().GetResult();
    }

    internal static void Await(Task task)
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
