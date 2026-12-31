using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace ViewRender;

/// <summary>
/// The shell scenarios that show what <see cref="ShellScenarios"/> draws empty: the Level Manager with a selected level, with its resources, after a build and during one, with a level
/// that has a problem, with a search and with no levels; the Plugin Manager of a project that has plugins; the Game page at its full height; the start page with recent projects; and the
/// status bar with all its items. A view that is drawn without data proves nothing about its templates, so the lanes that change the spacing of a template draw it through these.
/// </summary>
internal static class ShellDataScenarios
{
    // The Game page is a scroll viewer; its sections are all drawn when the window is as tall as the picture can be.
    private const double TallHeight = 3000.0;

    private static readonly DateTime s_fileTime = new(2020, 3, 4, 10, 5, 0, DateTimeKind.Local);

    private static Dispatcher? s_dispatcher;

    /// <summary>Draws the scenarios.</summary>
    /// <param name="options">The options of the run.</param>
    /// <param name="folder">The theme folder that receives the pictures.</param>
    /// <param name="entry">The entry of the shell window.</param>
    /// <returns>One row for each scenario.</returns>
    public static List<ManifestRow> Render(RenderOptions options, string folder, ViewEntry entry)
    {
        var rows = new List<ManifestRow>();

        s_dispatcher = Dispatcher.CurrentDispatcher;

        // The Level Manager of a Tomb Engine project with three levels.
        rows.Add(Draw(options, folder, entry, "page-levels-selected", EngineIds.Ten, null, SelectLevel));
        rows.Add(Draw(options, folder, entry, "page-levels-resources", EngineIds.Ten, null, ShowResources));
        rows.Add(Draw(options, folder, entry, "page-levels-built", EngineIds.Ten, null, BuildAll));
        rows.Add(Draw(options, folder, entry, "page-levels-building", EngineIds.Ten, null, HoldBuild, cleanup: ReleaseBuild));
        rows.Add(Draw(options, folder, entry, "page-levels-problem", EngineIds.Ten, null, LoseLevelFolder));
        rows.Add(Draw(options, folder, entry, "page-levels-filtered", EngineIds.Ten, null, FilterLevels));
        rows.Add(Draw(options, folder, entry, "page-levels-empty", EngineIds.Ten, null, DeleteLevels));

        // The status bar with every item, and an engine that has an update.
        rows.Add(Draw(options, folder, entry, "page-levels-status", EngineIds.Ten, UpdateAvailable, ShowStatus));

        // The Plugin Manager of a Tomb Raider Next Generation project with plugins.
        rows.Add(Draw(options, folder, entry, "page-plugins-list", EngineIds.Trng, null, ShowPlugins));
        rows.Add(Draw(options, folder, entry, "page-plugins-selected", EngineIds.Trng, null, ShowPlugins, then: SelectPlugin));
        rows.Add(Draw(options, folder, entry, "page-plugins-installing", EngineIds.Trng, null, HoldInstall, cleanup: ReleaseInstall));
        rows.Add(Draw(options, folder, entry, "page-plugins-empty", EngineIds.Trng, null, ShowEmptyPlugins));

        // The Game page, all of it.
        rows.Add(Draw(options, folder, entry, "page-game-tall", EngineIds.Ten, null, ShowGame, TallHeight));

        // The start page with recent projects, and the Close Projects review.
        rows.Add(DrawWithoutProject(options, folder, entry, "start-page-recents", AddRecentProjects));

        return rows;
    }

    private static ManifestRow Draw(
        RenderOptions options,
        string folder,
        ViewEntry entry,
        string scenario,
        string engineId,
        Action<ShellParts>? prepare,
        Func<ShellParts, ProjectSessionViewModel, Task> arrange,
        double? height = null,
        Action<ShellParts>? cleanup = null,
        Func<ShellParts, ProjectSessionViewModel, Task>? then = null)
    {
        try
        {
            RenderHost.ResetEditor();

            using var parts = new ShellParts(static self => self.StandardPages());

            try
            {
                prepare?.Invoke(parts);

                // A Tomb Raider Next Generation project keeps its plugins in a folder of the installation.
                _ = Directory.CreateDirectory(parts.Workspace.PathOf("ide/NGC"));

                ProjectSessionViewModel session = ShellScenarios.Await(parts.OpenAsync(engineId == EngineIds.Trng ? "Sunken Archive" : "Verdant Temple", engineId));

                // Settling creates the pages, and a Plugin Manager that was made reads the folder of the plugins as it was, so the plugins are written first.
                if (engineId != EngineIds.Trng)
                    ShellScenarios.WaitForShell(parts, session);

                ShellScenarios.Await(OnDispatcher(() => arrange(parts, session)));
                ShellScenarios.WaitForShell(parts, session);

                // What needs the lists that the shell filled meanwhile (a selected row).
                if (then is not null)
                {
                    ShellScenarios.Await(OnDispatcher(() => then(parts, session)));
                    ShellScenarios.WaitForShell(parts, session);
                }

                return ShellScenarios.DrawPage(options, folder, entry, ShellScenarios.CreateHost(new ShellWindow(parts.Shell, new AgentStatusList()), height), scenario, () => true);
            }
            finally
            {
                cleanup?.Invoke(parts);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            return ManifestRow.Missing(ShellScenarios.WindowName + "@" + scenario, HostKind.Ide, "failed", reason.GetType().Name + ": " + reason.Message);
        }
    }

    private static ManifestRow DrawWithoutProject(RenderOptions options, string folder, ViewEntry entry, string scenario, Func<ShellParts, Task> arrange)
    {
        try
        {
            RenderHost.ResetEditor();

            using var parts = new ShellParts(static self => self.StandardPages());

            ShellScenarios.Await(OnDispatcher(() => arrange(parts)));
            ShellScenarios.WaitForShell(parts, null);

            return ShellScenarios.DrawPage(options, folder, entry, ShellScenarios.CreateHost(new ShellWindow(parts.Shell, new AgentStatusList())), scenario, () => true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            return ManifestRow.Missing(ShellScenarios.WindowName + "@" + scenario, HostKind.Ide, "failed", reason.GetType().Name + ": " + reason.Message);
        }
    }

    // A command that a view is bound to raises CanExecuteChanged when its task ends, on the thread that the task continues on; the arrangement starts its commands on the dispatcher, so
    // that its awaits come back to it, as they do in the application. The dispatcher runs while the scenario waits (ShellScenarios.Await).
    private static Task OnDispatcher(Func<Task> work)
    {
        Task? started = null;

        (s_dispatcher ?? throw new InvalidOperationException("No dispatcher.")).Invoke(() => started = work());

        return started ?? Task.CompletedTask;
    }

    // ---- The Level Manager.

    private static async Task<LevelManagerPageViewModel> LevelPageAsync(ProjectSessionViewModel session)
    {
        var page = (LevelManagerPageViewModel)(session.CurrentPage ?? throw new InvalidOperationException("No page."));

        await page.Loaded;

        // The date of a file is part of the grid of its level; a fixed date in the past is the same text in every run.
        foreach (LevelRowViewModel row in page.List.AllRows)
        {
            foreach (string file in Directory.EnumerateFiles(row.Level.Directory, "*.prj2"))
                File.SetLastWriteTime(file, s_fileTime);
        }

        return page;
    }

    private static async Task SelectLevel(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        page.List.SelectedRow = page.List.Items[0];
    }

    private static async Task ShowResources(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        page.List.SelectedRow = page.List.Items[0];
        page.Details.IsResourcesTab = true;

        WaitUntil(() => !page.Details.IsLoadingResources);

        // The fixture levels name no resources, so the groups of a level that does are made here.
        string folder = page.List.Items[0].Level.Directory;

        SetResources(page.Details,
        [
            new LevelResourceGroupViewModel("Textures", [new(Path.Combine(folder, "Textures", "stone.png"), LevelResourceKind.Texture, true, "Textures"), new(Path.Combine(folder, "Textures", "moss.png"), LevelResourceKind.Texture, false, "File not found")]),
            new LevelResourceGroupViewModel("Wads", [new(Path.Combine(folder, "garden.wad"), LevelResourceKind.Wad, true, "..")]),
            new LevelResourceGroupViewModel("Imported geometry", [new(Path.Combine(folder, "Geometry", "arch.obj"), LevelResourceKind.Geometry, true, "Geometry")])
        ]);
    }

    private static void SetResources(LevelDetailsViewModel details, IEnumerable<LevelResourceGroupViewModel> groups)
    {
        // The view model fills the groups itself when a level names resources; this reaches the same members.
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        var list = (ObservableCollection<LevelResourceGroupViewModel>)(typeof(LevelDetailsViewModel).GetField("_groups", Flags)?.GetValue(details)
            ?? throw new InvalidOperationException("No _groups."));

        list.Clear();

        foreach (LevelResourceGroupViewModel group in groups)
            list.Add(group);

        typeof(LevelDetailsViewModel).GetProperty(nameof(LevelDetailsViewModel.HasResources))?.SetValue(details, true);
    }

    private static async Task BuildAll(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        // One level fails, so that the output has a line with its level actions.
        _ = parts.Builder.FailingFiles.Add("Salt Cellar.prj2");

        await page.RebuildAllLevelsCommand.ExecuteAsync(null);
        await page.Build.WhenIdleAsync();

        // The lines name the seconds that a level took, which differ from run to run.
        foreach (BuildOutputLine line in page.Build.Lines)
            line.Text = Regex.Replace(line.Text, @"\|\d[\d.E+\-]*\|", "|0|");

        page.List.SelectedRow = page.List.Items[1];
    }

    private static async Task HoldBuild(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = page.RebuildAllLevelsCommand.ExecuteAsync(null);

        WaitUntil(() => page.Build.IsBuilding && page.Build.Progress > 0.0);
    }

    private static void ReleaseBuild(ShellParts parts)
    {
        parts.Builder.Gate?.TrySetResult();

        if (parts.Shell.ActiveSession?.CurrentPage is LevelManagerPageViewModel page)
            ShellScenarios.Await(page.Build.WhenIdleAsync());
    }

    private static async Task LoseLevelFolder(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        Directory.Delete(page.List.Items[1].Level.Directory, recursive: true);

        await page.List.ReloadAsync();

        page.List.SelectedRow = page.List.Items[1];
    }

    private static async Task FilterLevels(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        page.List.SearchText = "Cellar";
        page.List.SelectedRow = page.List.Items[0];
    }

    private static async Task DeleteLevels(ShellParts parts, ProjectSessionViewModel session)
    {
        LevelManagerPageViewModel page = await LevelPageAsync(session);

        foreach (LevelRowViewModel row in page.List.Items.ToArray())
        {
            page.List.SelectedRow = row;

            parts.Prompts.ConfirmAnswer = true;

            await page.List.DeleteCommand.ExecuteAsync(null);
        }
    }

    // ---- The status bar.

    private static void UpdateAvailable(ShellParts parts)
        => parts.EngineUpdates.Status = static project => new EngineUpdateStatus(
            project.Engine,
            Version.Parse("1.9.1.0"),
            Version.Parse("2.0.2.0"),
            EngineUpdateState.Available,
            BlockReason: null,
            new EnginePackage { Engine = project.Engine.Id, Version = Version.Parse("2.0.2.0"), FilePath = "TEN.zip", SourceName = "Bundled", SizeBytes = 7 * 1048576 },
            ["Engine/Bin/"]);

    private static async Task ShowStatus(ShellParts parts, ProjectSessionViewModel session)
    {
        _ = await LevelPageAsync(session);

        parts.StatusBar.Report("Moss Garden was removed from the project.", "Undo", static () => { });
        parts.StatusBar.ReportProgress(0.4, "1 failed");
        parts.StatusBar.ReportPageProblems(session, 3, null);
    }

    // ---- The Plugin Manager.

    private static string WritePlugin(ProjectSessionViewModel session, string name, string? displayName = null, string? description = null, string? markdown = null)
    {
        string folder = Path.Combine(session.Session.Project.PluginsDirectory ?? throw new InvalidOperationException("No plugins folder."), name);

        _ = FixtureProjects.WriteText(folder, name + ".dll", "dll of " + name);

        if (displayName is not null)
            _ = FixtureProjects.WriteText(folder, name + ".btn", "NAME#" + displayName);

        if (description is not null)
            _ = FixtureProjects.WriteText(folder, name + ".txt", description);

        if (markdown is not null)
            _ = FixtureProjects.WriteText(folder, name + ".md", markdown);

        return folder;
    }

    private static async Task<PluginManagerPageViewModel> PluginPageAsync(ProjectSessionViewModel session)
    {
        _ = WritePlugin(session, "plugin_lanterns", "Lantern Light Effects", "Adds lanterns that light the rooms around them.\r\nSet them up in the script.");
        _ = WritePlugin(session, "plugin_plain");
        _ = WritePlugin(session, "plugin_zebra", "Zebra Crossing", markdown: "# Zebra Crossing\r\n\r\nPaints stripes on **any** floor.\r\n\r\n* Stripes\r\n* Crossings\r\n");

        if (!session.NavigateTo(ShellPageIds.Plugins))
            throw new InvalidOperationException("The page was not reached.");

        var page = (PluginManagerPageViewModel)(session.CurrentPage ?? throw new InvalidOperationException("No page."));

        await page.Loaded;

        return page;
    }

    private static async Task ShowPlugins(ShellParts parts, ProjectSessionViewModel session)
        => _ = await PluginPageAsync(session);

    private static async Task SelectPlugin(ShellParts parts, ProjectSessionViewModel session)
    {
        var page = (PluginManagerPageViewModel)(session.CurrentPage ?? throw new InvalidOperationException("No page."));

        await page.Loaded;

        page.List.SelectedRow = page.List.Items[0];
    }

    private static async Task HoldInstall(ShellParts parts, ProjectSessionViewModel session)
    {
        PluginManagerPageViewModel page = await PluginPageAsync(session);
        string zip = Zips.Write(parts.Workspace.PathOf("zips/plugin_lanterns2.zip"), [("plugin_lanterns2.dll", "library"), ("plugin_lanterns2.btn", "NAME#Lantern Light Effects"), ("plugin_lanterns2.script", "script")]);
        var gated = new GatedPluginService(parts.Plugins.Inner);

        parts.Plugins.Inner = gated;
        parts.Dialogs.PickedFile = zip;

        _ = page.List.InstallArchiveCommand.ExecuteAsync(null);

        ShellScenarios.Await(gated.Started.Task);

        s_gate = gated;
    }

    private static GatedPluginService? s_gate;

    private static void ReleaseInstall(ShellParts parts)
    {
        s_gate?.Gate.TrySetResult();
        s_gate = null;

        RenderHost.Quiesce();
    }

    private static async Task ShowEmptyPlugins(ShellParts parts, ProjectSessionViewModel session)
    {
        if (!session.NavigateTo(ShellPageIds.Plugins))
            throw new InvalidOperationException("The page was not reached.");

        await ((PluginManagerPageViewModel)(session.CurrentPage ?? throw new InvalidOperationException("No page."))).Loaded;
    }

    // ---- The Game page and the start page.

    private static async Task ShowGame(ShellParts parts, ProjectSessionViewModel session)
    {
        if (!session.NavigateTo(ShellPageIds.Game))
            throw new InvalidOperationException("The page was not reached.");

        await ((GamePageViewModel)(session.CurrentPage ?? throw new InvalidOperationException("No page."))).Loaded;
    }

    private static async Task AddRecentProjects(ShellParts parts)
    {
        _ = await parts.Recents.AddAsync(parts.CreateProject("Verdant Temple", EngineIds.Ten));
        _ = await parts.Recents.AddAsync(parts.CreateProject("Sunken Archive", EngineIds.Trng));
        _ = await parts.Recents.AddAsync(parts.CreateProject("Salt Cellar", EngineIds.Trle));
    }

    // A condition that a view model reaches on a pool thread; the dispatcher runs in between, and the wait ends when it is true.
    private static void WaitUntil(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            RenderHost.Settle();
            Thread.Sleep(25);
        }

        if (!condition())
            throw new InvalidOperationException("The state of the scenario was not reached.");
    }
}
