using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Toolbar;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The real main window of the editor over a fixture level, built without a graphics device and never shown, with the container of the editor behind it, a clipboard that a test sets, and
/// the old rules of the menu and the toolbar (<see cref="LegacyMenuStateOracle"/>, <see cref="LegacyToolbarOracle"/>) listening to the same messages.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is shown, so no popup opens: the menu items exist and carry their commands and state from the moment the window is constructed, and the toolbar is built by a call
/// (<see cref="EditorToolbarView.BuildToolbar"/>) instead of the event of the window that loads it. The test runs on the UI thread of the test project.
/// </para>
/// <para>
/// The window is never closed: closing the main window ends the application, which the tests of the project share.
/// </para>
/// </remarks>
internal sealed class SurfaceRig : IDisposable
{
    private readonly IServiceProvider? _previousProvider = ServiceLocator.Current;
    private static QueuedSynchronizationContext? s_context;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "te-surface-rig-" + Guid.NewGuid().ToString("N"));

    private SurfaceRig(FixtureKind kind, Action<IServiceCollection>? configure, Action<IServiceProvider>? start)
    {
        // The posted callbacks of the editor wait for the pump, as they do on the UI thread of the program: a callback that runs at once would let the statistics bar rebuild inside its own rebuild.
        s_context = Context = new QueuedSynchronizationContext();

        (Level level, Handles) = FixtureLevel.CreateLevel(kind);

        // The container holds the settings of the editor, as in the program, so the mode service reads the tools of the modes from them.
        ISettings settings = TestSettings.Quiet();
        var services = new ServiceCollection();

        services.AddSingleton(settings);
        services.AddDialogHost(EditorDialogCatalog.Register);
        services.AddSingleton<ILocalizationService>(static _ => new LocalizationService());
        services.AddSingleton(new Mock<IMessageService>().Object);
        services.AddSingleton(new Mock<IDialogService>().Object);
        services.AddSingleton(new Mock<IColorPickerService>().Object);
        services.AddSingleton<IClipboardQuery>(Clipboard);
        services.AddTombEditor(keyBindingsFile: Path.Combine(_folder, "TombEditorKeyBindings.json"));
        configure?.Invoke(services);

        Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        ServiceLocator.Configure(Provider);
        start?.Invoke(Provider);

        // The window and the 3D view share the services of the container with the test, as in the program.
        Workspace = new Workspace(Provider, level, Context);
        Workspace.Document.MarkSaved();

        Window = ActivatorUtilities.CreateInstance<MainWindow>(Provider, false);

        // The statistics bar is no subject of these tests, and its list of runs, which no control shows here, goes out of step with the view of its collection when the configuration changes often.
        Window.statisticsBarView.Cleanup();

        // The 3D view has no device here, so it has no camera either, which its handler of the configuration needs.
        ((TombEditor.Controls.Panel3D.Panel3D)Window.panel3DHost.Child).ResetCamera(forceNewCamera: true);

        EditorToolbarView toolbar = Window.editorAreaHost.Children.OfType<EditorToolbarView>().Single();

        // Every button of the registry, so the walk covers all of them.
        _ = Workspace.Settings.SetAsync(UiStateSettings.ToolbarButtons, [.. ToolbarButtonRegistry.AllTokens]).Result;
        toolbar.BuildToolbar();
        Toolbar = toolbar;

        Menu = [.. Window.mainMenu.Items.OfType<MenuItem>().SelectMany(static top => Flatten(top, [top.Header?.ToString() ?? string.Empty]))];

        MenuOracle = new LegacyMenuStateOracle(Workspace, Clipboard, Menu.Select(static entry => entry.Command).Distinct());
        ToolbarOracle = new LegacyToolbarOracle(Workspace, Clipboard);
    }

    /// <summary>Gets the services of the open level.</summary>
    public Workspace Workspace { get; }

    /// <summary>Gets the context of the editor, whose posted callbacks run when the test pumps.</summary>
    public QueuedSynchronizationContext Context { get; }

    /// <summary>Gets the objects of the fixture level.</summary>
    public FixtureHandles Handles { get; }

    /// <summary>Gets the clipboard that the rules of paste ask.</summary>
    public FakeClipboard Clipboard { get; } = new();

    /// <summary>Gets the container of the editor.</summary>
    public ServiceProvider Provider { get; }

    /// <summary>Gets the main window, which is never shown.</summary>
    public MainWindow Window { get; }

    /// <summary>Gets or sets the token of the undo block that a step holds, or <see langword="null"/>.</summary>
    public IDisposable? UndoBlock { get; set; }

    /// <summary>Gets the toolbar view of the window, built.</summary>
    public EditorToolbarView Toolbar { get; }

    /// <summary>Gets the items of the main menu that run a command, with the path of each, in the order of the menu.</summary>
    public IReadOnlyList<MenuEntry> Menu { get; }

    /// <summary>Gets the old rules of the menu.</summary>
    public LegacyMenuStateOracle MenuOracle { get; }

    /// <summary>Gets the old rules of the toolbar.</summary>
    public LegacyToolbarOracle ToolbarOracle { get; }

    /// <summary>Gets the host.</summary>
    public CommandHost Host => Provider.GetRequiredService<CommandHost>();

    /// <summary>Creates the rig.</summary>
    /// <param name="kind">The game version of the fixture level.</param>
    /// <param name="configure">Adds the services that a test needs besides, or <see langword="null"/>.</param>
    /// <param name="start">Does what the program does before it makes its window, or <see langword="null"/>.</param>
    public static SurfaceRig Create(FixtureKind kind = FixtureKind.TombEngine, Action<IServiceCollection>? configure = null, Action<IServiceProvider>? start = null)
        => new(kind, configure, start);

    /// <summary>Runs what the dispatcher has queued, so the notices of the relay reach the items.</summary>
    public static void Step(string text)
    {
        nint process = System.Diagnostics.Process.GetCurrentProcess().Handle;
        System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "steps.log"),
            $"{DateTime.UtcNow:HH:mm:ss.fff} gdi={GetGuiResources(process, 0)} user={GetGuiResources(process, 1)} mb={Environment.WorkingSet >> 20} sources={System.Windows.PresentationSource.CurrentSources.Cast<object>().Count()} {text}\n");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetGuiResources(nint process, int kind);

    public static void Pump([System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        if (file.Contains("ExtensionDock"))
            Step("pump from " + line);

        s_context?.RunPending(TimeSpan.Zero);

        var frame = new DispatcherFrame();

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    /// <summary>
    /// Runs everything that the dispatcher has queued, as a program that is left alone does. <see cref="Pump"/> leaves what waits for an idle program, such as the first view of the node editor, and
    /// that holds its window until it runs.
    /// </summary>
    public static void PumpUntilIdle()
    {
        Pump();

        var frame = new DispatcherFrame();

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    public void Dispose()
    {
        s_context = null;
        ToolbarOracle.Dispose();
        MenuOracle.Dispose();

        // The window is never closed, and a picture of its map that still waits would ask for the level.
        Window.panel2DMap.Dispose();

        Workspace.Dispose();
        Provider.Dispose();

        if (_previousProvider is not null)
            ServiceLocator.Configure(_previousProvider);
        else
            typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, null); // Configure takes no null, and a later test must not find the disposed container.

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    // Every menu item that runs a command, with the headers above it as its path.
    private static IEnumerable<MenuEntry> Flatten(MenuItem item, List<string> path)
    {
        foreach (MenuItem child in item.Items.OfType<MenuItem>())
        {
            if (EditorMenu.GetCommand(child) is { Length: > 0 } command)
                yield return new MenuEntry(string.Join(" > ", path), command, child);

            foreach (MenuEntry nested in Flatten(child, [.. path, child.Header?.ToString() ?? string.Empty]))
                yield return nested;
        }
    }

    /// <summary>A menu item that runs a command.</summary>
    /// <param name="Path">The headers of the menus above the item.</param>
    /// <param name="Command">The name of the command.</param>
    /// <param name="Item">The item of the real window.</param>
    internal sealed record MenuEntry(string Path, string Command, MenuItem Item);

    /// <summary>A clipboard that a test fills.</summary>
    internal sealed class FakeClipboard : IClipboardQuery
    {
        public bool Objects { get; set; }

        public bool Sectors { get; set; }

        public bool Rooms { get; set; }

        public bool CanPaste(bool roomMode, bool includeSectors)
            => roomMode ? Rooms : Objects || (includeSectors && Sectors);

        public bool HoldsSectors()
            => Sectors;
    }
}
