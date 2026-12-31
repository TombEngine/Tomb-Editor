using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.References;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace ViewRender.StudioViews;

/// <summary>
/// The Scripting Studio composed the way the studio tests compose it (a real root, a project scope over a project on a scratch folder, the startup steps run), and the views of its panes
/// and dialogs made from it. The views that the tool draws without these (the Find in Files pane, the Output, Problems and References panes, the Script Catalog, the string table
/// editor, the Theme page of the options, the review of a proposed change) need the view models and the services of a running studio. Nothing is shown: no window, no focus.
/// </summary>
public sealed class StudioScenes : IDisposable
{
    private const string ViewsNamespace = "TombIDE.ScriptingStudio.";

    private const string English = "; header comment\r\n[Strings]\r\nOne\r\nTwo ; keep me\r\nThree\r\n\r\n[PSXStrings]\r\nFour\r\nFive\r\n[PCStrings]\r\nSix\r\n[ExtraNG]\r\n0: Zero\r\n1: One\r\n2: Two\r\n";

    private static readonly string[] s_sceneNames =
    [
        ViewsNamespace + "Features.ChangeReview.ChangeReviewWindow",
        ViewsNamespace + "Features.ChangeReview.ChangeReviewWindow@no-description",
        ViewsNamespace + "Features.ChangeReview.ChangeReviewWindow@save",
        ViewsNamespace + "Features.FindInFiles.FindInFilesView",
        ViewsNamespace + "Features.FindInFiles.FindInFilesView@open",
        ViewsNamespace + "Features.Output.OutputView",
        ViewsNamespace + "Features.Problems.ProblemsView",
        ViewsNamespace + "Features.References.ReferencesView",
        ViewsNamespace + "Features.ScriptCatalog.ScriptCatalogView",
        ViewsNamespace + "Languages.IrisScript.StringTable.StringTableEditorView",
        ViewsNamespace + "Languages.IrisScript.StringTable.StringTableEditorView@extra-ng",
        ViewsNamespace + "Settings.ThemeOptionsView"
    ];

    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;
    private readonly Action<Task> _wait;
    private readonly string _root;
    private readonly string _scratch;
    private readonly Mutex _turn;

    private OptionsViewModel? _options;
    private ThemeOptionsPage? _themePage;
    private StringTableEditor? _table;

    private StudioScenes(ServiceProvider provider, AsyncServiceScope scope, Action<Task> wait, string root, string scratch, Mutex turn)
    {
        _provider = provider;
        _scope = scope;
        _wait = wait;
        _root = root;
        _scratch = scratch;
        _turn = turn;
    }

    /// <summary>Gets the names of the scenes: the full name of the view, and <c>@scenario</c> after it for a view in another state.</summary>
    public static IReadOnlyList<string> Names => s_sceneNames;

    /// <summary>Composes the studio of one project on a scratch folder and runs its startup steps.</summary>
    /// <param name="host">The services of the host application, which has the theme service.</param>
    /// <param name="scratch">A folder that the studio may fill: the project and the user data of the studio. Its name is the same in every run, because the studio shows paths of the project, and two renders of one build must draw the same text; it is emptied first.</param>
    /// <param name="wait">Waits for a task while the dispatcher of the calling thread runs.</param>
    /// <returns>The studio.</returns>
    public static StudioScenes Start(IServiceProvider host, string scratch, Action<Task> wait)
    {
        // Two runs at the same time would empty each other's folder, so the second waits for the first.
        var turn = new Mutex(initiallyOwned: false, @"Local\ViewRender-studio");

        try
        {
            _ = turn.WaitOne(TimeSpan.FromMinutes(30));
        }
        catch (AbandonedMutexException)
        {
            // The run that held it ended without releasing it; its folder is emptied below.
        }

        if (Directory.Exists(scratch))
            Directory.Delete(scratch, recursive: true);

        string root = Path.Combine(scratch, "project");
        string script = Path.Combine(root, "Script");
        string user = Path.Combine(scratch, "user");

        _ = Directory.CreateDirectory(script);
        _ = Directory.CreateDirectory(Path.Combine(root, "Engine"));

        File.WriteAllText(Path.Combine(script, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
        File.WriteAllText(Path.Combine(script, "English.txt"), English);
        File.WriteAllText(Path.Combine(root, "Notes.txt"), "some notes\r\n");

        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton(host.GetRequiredService<AppThemeService>());
        services.AddSingleton(new StudioSettingsOptions(Path.Combine(user, "settings.json"), Path.Combine(user, "agents.json")));
        services.AddSingleton(new StudioWorkbenchOptions(Path.Combine(user, "keys.json"), Path.Combine(user, "layouts.json")));
        services.AddSingleton(new StudioDocumentOptions(Path.Combine(user, "drafts"), TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50))
        {
            WatchRootRetry = TimeSpan.FromMilliseconds(200)
        });
        services.AddScriptingStudio();

        ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        AsyncServiceScope scope = provider.CreateAsyncScope();
        var source = new SceneProjectSource(root, script, Path.Combine(root, "Engine"), Path.Combine(script, "Script.txt"), Path.Combine(script, "English.txt"));

        scope.ServiceProvider.GetRequiredService<ProjectScope>().Initialize(source);

        foreach (IStudioStartupStep step in StudioSteps.Order(scope.ServiceProvider.GetServices<IStudioStartupStep>()))
            wait(step.StartAsync(CancellationToken.None));

        return new StudioScenes(provider, scope, wait, root, scratch, turn);
    }

    /// <summary>Makes a fresh copy of a view in the state of its scene.</summary>
    /// <param name="scene">The name of the scene, one of <see cref="Names"/>.</param>
    /// <param name="dataContext">Receives the type name of the data context of the view, or <c>-</c>.</param>
    /// <returns>The view, which has no parent.</returns>
    public FrameworkElement Create(string scene, out string dataContext)
    {
        FrameworkElement view = scene[(scene.StartsWith(ViewsNamespace, StringComparison.Ordinal) ? ViewsNamespace.Length : 0)..] switch
        {
            "Features.ChangeReview.ChangeReviewWindow" => CreateReview(describe: true),
            "Features.ChangeReview.ChangeReviewWindow@no-description" => CreateReview(describe: false),
            "Features.ChangeReview.ChangeReviewWindow@save" => CreateReview(describe: true, offerToSave: true),
            "Features.FindInFiles.FindInFilesView" => CreateFind(open: false),
            "Features.FindInFiles.FindInFilesView@open" => CreateFind(open: true),
            "Features.Output.OutputView" => CreatePane(StudioPaneIds.Output),
            "Features.Problems.ProblemsView" => CreatePane(StudioPaneIds.Problems),
            "Features.References.ReferencesView" => CreateReferences(),
            "Features.ScriptCatalog.ScriptCatalogView" => CreateCatalog(),
            "Languages.IrisScript.StringTable.StringTableEditorView" => CreateStringTable(extraNg: false),
            "Languages.IrisScript.StringTable.StringTableEditorView@extra-ng" => CreateStringTable(extraNg: true),
            "Settings.ThemeOptionsView" => CreateThemePage(),
            _ => throw new ArgumentException("No scene is called " + scene + ".", nameof(scene))
        };

        dataContext = view.DataContext?.GetType().Name ?? "-";

        return view;
    }

    /// <summary>Ends the studio: the services that write in the background finish, and the scratch folder of the project goes with the process.</summary>
    public void Dispose()
    {
        _options?.Dispose();
        _wait(_scope.DisposeAsync().AsTask());
        _wait(_provider.DisposeAsync().AsTask());

        try
        {
            Directory.Delete(_scratch, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file that a scanner holds for a moment; the next run empties the folder.
        }

        _turn.ReleaseMutex();
        _turn.Dispose();
    }

    private FrameworkElement CreatePane(string paneId)
        => (FrameworkElement)_scope.ServiceProvider.GetServices<IStudioPaneContributor>().First(contributor => contributor.PaneId == paneId).CreateContent();

    // The header names the symbol and counts its places.
    private FrameworkElement CreateReferences()
    {
        var model = _scope.ServiceProvider.GetRequiredService<ReferencesViewModel>();

        model.Symbol = "Ammo";
        model.Status = "3 references in 2 files";

        return CreatePane(StudioPaneIds.References);
    }

    // The catalog of the engine, loaded: the footer counts the rows and the hint names the column that Ctrl+C copies.
    private FrameworkElement CreateCatalog()
    {
        var model = _scope.ServiceProvider.GetRequiredService<ScriptCatalogViewModel>();

        if (model.Categories.Count == 0)
            _wait(model.LoadAsync());

        return CreatePane(StudioPaneIds.ScriptCatalog);
    }

    // The find box with the replace row, the details row and a search that runs, which show every part of the pane; the closed pane is the other state.
    private FrameworkElement CreateFind(bool open)
    {
        var model = _scope.ServiceProvider.GetRequiredService<FindInFilesViewModel>();

        model.ShowReplace = open;
        model.ShowFilters = open;
        model.IsSearching = open;
        model.FindText = open ? "Strings" : string.Empty;
        model.ReplaceText = open ? "Texts" : string.Empty;
        model.IncludeText = open ? "*.txt" : string.Empty;

        return CreatePane(StudioPaneIds.FindInFiles);
    }

    private FrameworkElement CreateStringTable(bool extraNg)
    {
        if (_table is null)
        {
            var documents = _scope.ServiceProvider.GetRequiredService<DocumentSession>();
            Task<EditorTab?> opening = documents.OpenAsync(Path.Combine(_root, "Script", "English.txt"));

            _wait(opening);

            EditorTab tab = opening.Result ?? throw new InvalidOperationException("The language file did not open.");

            _table = (StringTableEditor)(DocumentSession.EditorOf(tab) ?? throw new InvalidOperationException("The tab has no editor."));
        }

        StringTableViewModel model = _table.ViewModel;

        // The ExtraNG section is the last one; it is the one whose toolbar has the Add and Remove buttons.
        model.SelectedSection = extraNg ? model.Sections[^1] : model.Sections[0];

        return new StringTableEditorView(model);
    }

    private FrameworkElement CreateThemePage()
    {
        if (_themePage is null)
        {
            WorkbenchKeyBindings keys = Wait(_provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync(CancellationToken.None));

            _options = _scope.ServiceProvider.GetRequiredService<OptionsService>().CreateModel(keys);
            _themePage = _options.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single();
        }

        FrameworkElement view = _themePage.CreateContent(_options ?? throw new InvalidOperationException("The options were not made."));

        // The previews colorize their code on the dispatcher after their first layout, which a view that is not shown gets from the tool only when it draws it; the layout is made here and
        // the dispatcher runs for a while, so that the colors are there when the picture is taken, whatever the load of the machine.
        view.Measure(new Size(800.0, 600.0));
        view.Arrange(new Rect(0.0, 0.0, 800.0, 600.0));
        view.UpdateLayout();
        _wait(Task.Delay(1000));

        return view;
    }

    // A proposed change that two far apart edits make into two hunks of one document, with its description or without one.
    private static DockPanel CreateReview(bool describe, bool offerToSave = false)
    {
        const string before = "line 1\r\nline 2\r\nline 3\r\nline 4\r\nline 5\r\nline 6\r\nline 7\r\nline 8\r\nline 9\r\nline 10\r\n";
        string after = before.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal).Replace("line 9\r\n", "NINE\r\nNINE AND A HALF\r\n", StringComparison.Ordinal);
        var change = DocumentChange.Create(
            DocumentUri.FromLocalPath(@"C:\ViewRender\Script\Notes.txt"),
            "Notes.txt",
            before,
            after,
            static (first, removed, added) => $"Line {first}: {removed} removed, {added} added");
        var model = new ChangeReviewModel(
            new ChangeReviewTexts("Review the change of a formatter", "This change was proposed by a formatter. Every changed line is listed below; choose the changes to apply.", "Described by a formatter as:"),
            describe ? "Rename two lines and add one" : string.Empty,
            [change])
        {
            OffersToSave = offerToSave
        };

        return HostOf(new ChangeReviewWindow(model));
    }

    // A window that is not shown has no visual tree, so what is drawn is its content in a panel of its size, with its background, its data and its resources (the templates of the rows).
    private static DockPanel HostOf(Window window)
    {
        var content = (FrameworkElement)(window.Content ?? throw new InvalidOperationException("The window has no content."));

        window.Content = null;

        var host = new DockPanel { Width = window.Width, Height = window.Height, Background = window.Background, UseLayoutRounding = true, DataContext = window.DataContext };

        host.Resources.MergedDictionaries.Add(window.Resources);
        host.Children.Add(content);

        return host;
    }

    private T Wait<T>(Task<T> task)
    {
        _wait(task);

        return task.Result;
    }

    // The studio is composed from what the host application gives, and the files of the project are the studio's own scratch.
    private sealed class SceneProjectSource(string root, string script, string engine, string mainScript, string languageFile) : IScriptingStudioProjectSource
    {
        public string ProjectRoot => root;

        public string DisplayName => "Scene";

        public string ScriptFolder => script;

        public string EngineFolder => engine;

        public string? EngineExecutable => Path.Combine(engine, "tomb4.exe");

        public string EngineId => "trle";

        public string ScriptProfileId => "tr4";

        public Version? EngineVersion => null;

        public string? MainScriptFile => mainScript;

        public IReadOnlyList<string> GameLanguageNames => ["English"];

        public string? DefaultLanguageFile => languageFile;

        public string? PluginsFolder => null;

        public IReadOnlyList<ScriptingLevelInfo> Levels => [];
    }
}
