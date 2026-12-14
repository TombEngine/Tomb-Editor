using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace ViewRender;

/// <summary>
/// The views of TombIDE with the data of a project, one picture for each state that a person reaches (the views are drawn without data on their own, and a view model that needs a shell
/// is not made at all). A scene is a view over a view model that the fakes of the shell tests make (<c>ShellParts</c>), named <c>&lt;view&gt;@&lt;state&gt;</c>. It is a view like any other for
/// the renderer, so <c>--states collapse-all</c> draws it with each of its children collapsed too. The scenes share one shell and one fixture project, whose folders have fixed names, so the
/// paths that a view shows are the same in two runs.
/// </summary>
internal static class IdeScenes
{
    private static ShellParts? s_parts;
    private static ProjectSessionViewModel? s_session;
    private static FixtureProject? s_game;
    private static FixtureProject? s_legacyGame;
    private static FixtureProject? s_freshGame;
    private static FixtureProject? s_ambiguousGame;
    private static string? s_levelFile;
    private static bool s_shipped;

    /// <summary>Finds the scenes of the IDE host.</summary>
    /// <param name="filters">The words that a name must contain (any of them), or none.</param>
    /// <returns>The scenes, in a fixed order.</returns>
    public static List<ViewEntry> Entries(IReadOnlyList<string> filters)
    {
        (string Name, Type View, Func<FrameworkElement> Make)[] scenes =
        [
            ("LoadingView@steps", typeof(LoadingView), MakeLoading),
            ("ModePageView@heading", typeof(ModePageView), static () => MakeModePage(hasHeading: true)),
            ("ModePageView@bare", typeof(ModePageView), static () => MakeModePage(hasHeading: false)),
            ("EmptySessionPageView@project", typeof(EmptySessionPageView), static () => new EmptySessionPageView { DataContext = new EmptySessionPageViewModel(Session()) }),
            ("SubPageHeadingView@new-level", typeof(SubPageHeadingView), static () => new SubPageHeadingView { DataContext = Page<NewLevelPageViewModel>(ShellPageIds.NewLevel).Heading }),
            ("RenameDialogView@project", typeof(RenameDialogView), static () => MakeProjectRename("Sunken Vault")),
            ("RenameDialogView@project-error", typeof(RenameDialogView), static () => MakeProjectRename("Engine")),
            ("RenameDialogView@suffix", typeof(RenameDialogView), static () => new RenameDialogView { DataContext = new SuffixDialog(".exe") }),
            ("RenameDialogView@level", typeof(RenameDialogView), MakeLevelRename),
            ("NewProjectView@names", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Ten, step2: false, name: "Verdant Temple")),
            ("NewProjectView@errors", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Ten, step2: false, name: "Engine")),
            ("NewProjectView@settings-ten", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Ten, step2: true, name: "Verdant Temple")),
            ("NewProjectView@settings-trng", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Trng, step2: true, name: "Salt Caverns")),
            ("NewProjectView@settings-tr1x", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Tr1x, step2: true, name: "Salt Caverns")),
            ("NewProjectView@settings-tr2x", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Tr2x, step2: true, name: "Salt Caverns")),
            ("NewProjectView@settings-tr3x", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Tr3x, step2: true, name: "Salt Caverns")),
            ("NewProjectView@audio", typeof(NewProjectView), static () => MakeNewProject(EngineIds.Tr3x, step2: true, name: "Salt Caverns", audioFolder: "No such audio folder")),
            ("NewProjectView@busy", typeof(NewProjectView), static () => MakeBusy(MakeNewProject(EngineIds.Ten, step2: true, name: "Verdant Temple"))),
            ("ImportProjectView@import", typeof(ImportProjectView), static () => MakeImportProject(ImportKind.Issues)),
            ("ImportProjectView@errors", typeof(ImportProjectView), static () => MakeImportProject(ImportKind.Errors)),
            ("ImportProjectView@ambiguous", typeof(ImportProjectView), static () => MakeImportProject(ImportKind.Ambiguous)),
            ("ImportProjectView@legacy", typeof(ImportProjectView), static () => MakeImportProject(ImportKind.Legacy)),
            ("ImportProjectView@busy", typeof(ImportProjectView), static () => MakeBusy(MakeImportProject(ImportKind.Issues))),
            ("NewLevelView@form", typeof(NewLevelView), static () => MakeNewLevel(valid: true)),
            ("NewLevelView@errors", typeof(NewLevelView), static () => MakeNewLevel(valid: false)),
            ("NewLevelView@busy", typeof(NewLevelView), static () => MakeBusy(MakeNewLevel(valid: true))),
            ("ImportLevelView@files", typeof(ImportLevelView), static () => MakeImportLevel(keepInPlace: false)),
            ("ImportLevelView@keep", typeof(ImportLevelView), static () => MakeImportLevel(keepInPlace: true)),
            ("ImportLevelView@busy", typeof(ImportLevelView), static () => MakeBusy(MakeImportLevel(keepInPlace: false))),
            ("UpdateEngineView@offer", typeof(UpdateEngineView), static () => MakeUpdate(UpdateState.Offer)),
            ("UpdateEngineView@blocked", typeof(UpdateEngineView), static () => MakeUpdate(UpdateState.Blocked)),
            ("UpdateEngineView@working", typeof(UpdateEngineView), static () => MakeUpdate(UpdateState.Working)),
            ("UpdateEngineView@done", typeof(UpdateEngineView), static () => MakeUpdate(UpdateState.Done)),
            ("UpdateEngineView@failed", typeof(UpdateEngineView), static () => MakeUpdate(UpdateState.Failed)),
            ("PublishView@ready", typeof(PublishView), static () => MakePublish(done: false)),
            ("PublishView@done", typeof(PublishView), static () => MakePublish(done: true)),
            ("PublishView@busy", typeof(PublishView), static () => MakeBusy(MakePublish(done: false)))
        ];

        return
        [
            .. scenes
                .Where(scene => filters.Count == 0 || filters.Any(filter => ("TombIDE.Wpf.Views." + scene.Name).Contains(filter, StringComparison.OrdinalIgnoreCase)))
                .Select(scene => new ViewEntry("TombIDE.Wpf.Views." + scene.Name, HostKind.Ide, scene.View, Factory: scene.Make))
        ];
    }

    /// <summary>Releases the shell and the fixtures of the scenes; the next scene makes them again.</summary>
    public static void Release()
    {
        if (s_parts is not null)
        {
            ReleaseGates(s_parts);
            s_parts.Dispose();
        }

        s_parts = null;
        s_session = null;
        s_game = null;
        s_legacyGame = null;
        s_freshGame = null;
        s_ambiguousGame = null;
        s_levelFile = null;
        s_shipped = false;
    }

    private static ShellParts Parts()
    {
        // A command that a scene starts and does not wait for (an update held open) ends on the dispatcher, not on the pool, where its buttons would be asked from the wrong thread.
        if (SynchronizationContext.Current is null)
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));

        return s_parts ??= new ShellParts(static self => self.StandardPages());
    }

    private static ProjectSessionViewModel Session()
    {
        if (s_session is null)
        {
            ProjectSessionViewModel session = Await(Parts().OpenAsync("Verdant Temple", EngineIds.Ten));

            if (session.CurrentPage is { } page)
                AwaitLoaded(page);

            s_session = session;
        }

        return s_session;
    }

    private static FixtureProject Game()
        => s_game ??= Parts().Workspace.CreateProject(EngineIds.Ten, new FixtureOptions { WithExternalLevel = false }, "Amber Halls");

    // A page of the open project, made again for the visit.
    private static T Page<T>(string pageId, string? argument = null)
        where T : class
    {
        ProjectSessionViewModel session = Session();

        ReleaseGates(Parts());

        // A page whose operation was held open by an earlier scene (an update that waits for its gate) lets go once the gate is released.
        for (int attempt = 0; attempt < 100 && session.CurrentPage is { CanLeave: false }; attempt++)
            Await(Task.Delay(20));

        // A scene that made its page busy by hand (MakeBusy) leaves it so; the next scene starts from an idle shell.
        if (session.CurrentPage is OperationPageViewModelBase { IsBusy: true } busy)
            SetOperation(busy, "IsBusy", false);

        if (!session.NavigateTo(pageId, argument))
            throw new InvalidOperationException("The page " + pageId + " was not reached.");

        var page = (T)(object)(session.CurrentPage ?? throw new InvalidOperationException("No page."));

        AwaitLoaded(page);
        RenderHost.Quiesce();

        return page;
    }

    private static FrameworkElement MakeLoading()
    {
        string[] names = ["Check the project files", "Read the script", "Scan the levels", "Prepare the Game page", "Start the engine"];
        StartupStepViewModel[] steps =
        [
            .. names.Select(static (name, index) => new StartupStepViewModel("step" + index, name, index == 4 ? "Tomb Engine" : null))
        ];
        var model = new LoadingViewModel("Opening Verdant Temple", Game().Root + " (Tomb Engine)", Game().Absolute("PLAY.exe"), steps, "Scanning the levels...", static () => { });

        Invoke(model, "Begin", steps[0], "Checking...");
        Invoke(model, "Complete", steps[0], "12 files");
        Invoke(model, "Begin", steps[1], "Reading...");
        Invoke(model, "Complete", steps[1], null);
        Invoke(model, "Begin", steps[2], "Scanning the levels...");

        return new LoadingView { DataContext = model };
    }

    private static FrameworkElement MakeModePage(bool hasHeading)
        => new ModePageView
        {
            DataContext = new ModePageViewModel(Session(), "Plugins", "Misc/ide-script", "4 plugins", "Nothing here yet", "This page is built in a later step.") { HasHeading = hasHeading }
        };

    private static FrameworkElement MakeProjectRename(string name)
    {
        string file = Path.Combine(Game().Root, "Amber Halls.trproj");
        var dialog = new ProjectRenameDialogViewModel(Parts().Text, "Amber Halls", file) { Name = name };

        return new RenameDialogView { DataContext = dialog };
    }

    private static FrameworkElement MakeLevelRename()
    {
        var levels = Page<LevelManagerPageViewModel>(ShellPageIds.Levels);
        LevelRowViewModel row = levels.List.Items.FirstOrDefault(static item => item.Level.IsExternal) ?? levels.List.Items[0];
        var dialog = new LevelRenameDialogViewModel(Parts().Text, levels.Session.Session.Project, row.Level, new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false)) { Name = "Night Observatory" };

        return new RenameDialogView { DataContext = dialog };
    }

    private static FrameworkElement MakeNewProject(string engineId, bool step2, string name, string? audioFolder = null)
    {
        ShellParts parts = Parts();

        if (!s_shipped)
        {
            foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects))
                parts.ShipPackage(engine.Id);

            s_shipped = true;
        }

        NewProjectViewModel page = parts.CreateNewProjectPage();

        Await(page.LoadAsync());

        page.SelectedEngine = page.Engines.Single(row => row.Offer.Engine.Id == engineId);
        page.ProjectName = name;

        if (step2)
            page.NextCommand.Execute(null);

        // A folder without the audio files of the game: the row shows the error under its box.
        if (audioFolder is not null && page.Sheet is { } sheet)
            sheet.OriginalAudioPath = Path.Combine(Path.GetTempPath(), audioFolder);

        RenderHost.Quiesce();

        return new NewProjectView { DataContext = page };
    }

    private enum ImportKind
    {
        Issues,
        Errors,
        Ambiguous,
        Legacy
    }

    private static FrameworkElement MakeImportProject(ImportKind kind)
    {
        FixtureProject game;

        switch (kind)
        {
            case ImportKind.Legacy:
                game = s_legacyGame ??= Parts().Workspace.CreateProject(EngineIds.Ten, new FixtureOptions { WithExternalLevel = false }, "Amber Halls Legacy");

                break;

            case ImportKind.Ambiguous:
                if (s_ambiguousGame is null)
                {
                    s_ambiguousGame = Parts().Workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false }, "Dusk Court");
                    File.Delete(s_ambiguousGame.TrprojPath);
                }

                game = s_ambiguousGame;

                break;

            default:
                if (s_freshGame is null)
                {
                    s_freshGame = Parts().Workspace.CreateProject(EngineIds.Ten, new FixtureOptions { WithExternalLevel = false }, "Cedar Vault");
                    File.Delete(s_freshGame.TrprojPath);

                    // No script folder: the detection reports it, and the page shows the issue and the box of the script folder.
                    if (Directory.Exists(s_freshGame.Absolute(s_freshGame.ScriptFolder)))
                        Directory.Delete(s_freshGame.Absolute(s_freshGame.ScriptFolder), recursive: true);
                }

                game = s_freshGame;

                break;
        }

        ImportProjectViewModel page = Parts().CreateImportProjectPage();

        Await(page.LoadAsync(game.Absolute(game.LauncherPath ?? game.ExecutablePath)));

        if (kind == ImportKind.Errors && page.CanEditProject)
        {
            page.ProjectName = "Engine";
            page.LevelsFolder = Path.Combine(game.Root, "No such folder");
        }

        RenderHost.Quiesce();

        return new ImportProjectView { DataContext = page };
    }

    // The page while its operation runs (a progress bar and Cancel in the footer): the view model keeps these setters to itself, so the scene sets them as the operation would.
    private static FrameworkElement MakeBusy(FrameworkElement view)
    {
        object page = view.DataContext ?? throw new InvalidOperationException("The view has no page.");

        SetOperation(page, "IsBusy", true);
        SetOperation(page, "Progress", 0.65);
        SetOperation(page, "ProgressText", "Copying engine files... 65 %");
        RenderHost.Quiesce();

        return view;
    }

    private static void SetOperation(object page, string name, object value)
        => (typeof(OperationPageViewModelBase).GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("No " + name + ".")).SetValue(page, value);

    private static FrameworkElement MakeNewLevel(bool valid)
    {
        var page = Page<NewLevelPageViewModel>(ShellPageIds.NewLevel);

        page.LevelName = valid ? "Moss Garden" : "Bad?Name";

        if (!valid)
        {
            page.UseCustomFileName = true;
            page.FileNameText = "bad/name";
        }

        return new NewLevelView { DataContext = page };
    }

    private static FrameworkElement MakeImportLevel(bool keepInPlace)
    {
        if (s_levelFile is null)
        {
            string parent = Path.GetDirectoryName(Session().Session.Project.Root) ?? throw new InvalidOperationException("The project has no parent folder.");
            string folder = Path.Combine(parent, "Elsewhere", "Glass Observatory");

            _ = Directory.CreateDirectory(folder);

            foreach (string name in new[] { "Glass Observatory.prj2", "Glass Observatory night.prj2", "Glass Observatory.backup.prj2" })
            {
                string file = Path.Combine(folder, name);

                File.WriteAllText(file, "level project");

                // The page lists the time of each file, so it is a fixed one.
                File.SetLastWriteTime(file, new DateTime(2020, 1, 15, 10, 30, 0, DateTimeKind.Local));
            }

            s_levelFile = Path.Combine(folder, "Glass Observatory.prj2");
        }

        var page = Page<ImportLevelPageViewModel>(ShellPageIds.ImportLevel, s_levelFile);

        page.KeepInPlace = keepInPlace;

        return new ImportLevelView { DataContext = page };
    }

    private enum UpdateState
    {
        Offer,
        Blocked,
        Working,
        Done,
        Failed
    }

    private static FrameworkElement MakeUpdate(UpdateState state)
    {
        ShellParts parts = Parts();
        Session();

        ReleaseGates(parts);

        parts.EngineUpdates.Blockers.Clear();
        parts.EngineUpdates.Failure = null;
        parts.EngineUpdates.Status = static project => new EngineUpdateStatus(
            project.Engine,
            new Version(1, 9, 1, 0),
            new Version(2, 0, 2, 0),
            EngineUpdateState.Available,
            BlockReason: null,
            new EnginePackage { Engine = project.Engine.Id, Version = new Version(2, 0, 2, 0), FilePath = "TEN.zip", SourceName = "Bundled", SizeBytes = 7 * 1048576 },
            ["Engine/Bin/", "Engine/Shaders/"]);

        if (state == UpdateState.Blocked)
            parts.EngineUpdates.Blockers.Add(new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"));

        if (state == UpdateState.Failed)
            parts.EngineUpdates.Failure = new InvalidOperationException("The file is in use.");

        var page = Page<UpdateEnginePageViewModel>(ShellPageIds.UpdateEngine);

        if (state is UpdateState.Working)
        {
            parts.EngineUpdates.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = page.UpdateCommand.ExecuteAsync(null);
            RenderHost.Quiesce();
        }
        else if (state is UpdateState.Done or UpdateState.Failed)
        {
            Await(page.UpdateCommand.ExecuteAsync(null));
            RenderHost.Quiesce();
        }

        return new UpdateEngineView { DataContext = page };
    }

    private static FrameworkElement MakePublish(bool done)
    {
        var levels = Page<LevelManagerPageViewModel>(ShellPageIds.Levels);

        Await(levels.PublishCommand.ExecuteAsync(null));

        var page = (PublishPageViewModel)(Session().CurrentPage ?? throw new InvalidOperationException("No page."));

        AwaitLoaded(page);

        if (done)
            Await(page.GenerateCommand.ExecuteAsync(null));

        RenderHost.Quiesce();

        return new PublishView { DataContext = page };
    }

    private static void ReleaseGates(ShellParts parts)
    {
        if (parts.EngineUpdates.Gate is { Task.IsCompleted: false } gate)
            gate.TrySetResult();

        parts.EngineUpdates.Gate = null;
    }

    // The members of a view model that only the tests of the project can see.
    private static void Invoke(object target, string method, params object?[] arguments)
    {
        MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new InvalidOperationException(target.GetType().Name + " has no " + method + ".");

        _ = info.Invoke(target, arguments.Length < info.GetParameters().Length ? [.. arguments, .. new object?[info.GetParameters().Length - arguments.Length]] : arguments);
    }

    // A page that starts its own work exposes it as a public Loaded task.
    private static void AwaitLoaded(object page)
    {
        if (page.GetType().GetProperty("Loaded")?.GetValue(page) is Task loaded)
            Await(loaded);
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

    // A rename dialog that has a suffix after the name, as the one of a launcher has (.exe).
    private sealed class SuffixDialog : RenameDialogViewModel
    {
        public SuffixDialog(string suffix)
            : base(EchoLocalizer.Create(), "Rename", "Play", "The help line, which becomes the error.")
            => NameSuffix = suffix;

        protected override string? ValidateName(string name)
            => null;

        protected override void Refresh(string name, bool isValid)
        { }
    }
}
