using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.UserPipes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Composition;
using WadTool.Features.Dialogs;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Selection;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Settings;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests;

/// <summary>
/// The composition root of WadTool over fake dialogs and message boxes and settings in memory, with the file of the key bindings and the agent settings of the suite in a folder of
/// its own. The dialog host of TombLib.WPF is registered as <c>WPFInitializer</c> registers it, over a catalog of the views that a test gives (the views of the program with
/// <c>realDialogs</c>).
/// It must be built on the UI thread of the test application (<c>StaUiThread</c>), where the command host takes its dispatcher.
/// </summary>
internal sealed class WadToolTestHost : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wadtool-host-test-" + Guid.NewGuid().ToString("N"));
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;

    public WadToolTestHost(
        WadToolSettingsSession? session = null,
        WadHistoryOptions? history = null,
        string? agentBridgeName = null,
        bool useRealPrompt = false,
        bool agentEnabled = false,
        string? agentSettingsFile = null,
        bool realDialogs = false,
        TombEngineReferenceWad? referenceWad = null,
        Action<DialogCatalog>? registerDialogs = null)
    {
        Directory.CreateDirectory(_folder);

        AgentSettingsFile = agentSettingsFile ?? Path.Combine(_folder, "AgentSettings.json");

        if (agentEnabled)
        {
            using var seed = new SuiteAgentSettingsStore(AgentSettingsFile);

            seed.Load();
            _ = seed.Update(AgentTools.WadToolId, static current => current with { Enabled = true });
        }

        // The program sets the synchronization context of the UI thread before it builds the container, and the services that post to it find it there.
        SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());

        Session = session ?? WadToolSettingsSession.CreateDetached(new Configuration());
        KeyBindingsFile = Path.Combine(_folder, "WadToolKeyBindings.json");

        var services = new ServiceCollection();

        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(new CapturingLoggerProvider(LogLines)));
        services.AddSingleton<IMessageService>(Messages);
        services.AddSingleton<IMessageBoxService>(Messages);
        services.AddDialogHost(registerDialogs ?? (realDialogs ? WadToolDialogCatalog.Register : null));
        if (!realDialogs)
        {
            services.AddSingleton<IWadToolDialogs>(Dialogs);
            services.AddSingleton<IWadFilePrompts>(Dialogs);
            services.AddSingleton<IWadObjectPrompts>(Dialogs);
            services.AddSingleton<IEditorLauncher>(Editors);
        }

        services.AddSingleton<IPreviewPanelFactory, TestPreviewPanelFactory>();
        services.AddTransient<ILocalizationService, LocalizationService>();
        if (!useRealPrompt)
            services.AddSingleton<IAgentApprovalPrompt>(Prompt);

        AgentBridgeName = agentBridgeName ?? "t" + Guid.NewGuid().ToString("N")[..20];

        if (history is not null)
            services.AddSingleton(history);

        if (referenceWad is not null)
            services.AddSingleton(referenceWad);

        services.AddWadTool(Session, KeyBindingsFile, AgentBridgeName, AgentSettingsFile);

        // A dependency cycle through the factories of the program throws with its path instead of hanging the test run, as it hangs the start of the program.
        services.GuardFactoryCycles();

        Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        Wads = new TestWads(Provider);
    }

    /// <summary>The lines that the bridge and the library logged, as "Level: message". Read it through <see cref="LogSnapshot"/>: the bridge logs from its own threads.</summary>
    public List<string> LogLines { get; } = [];

    /// <summary>Copies the logged lines under the lock of the list.</summary>
    /// <returns>The lines so far.</returns>
    public string[] LogSnapshot()
    {
        lock (LogLines)
            return [.. LogLines];
    }

    public TestWadToolDialogs Dialogs { get; } = new();

    /// <summary>Gets the launcher of the editors, which plays the editors that a test opens (the real one with <c>realDialogs</c>).</summary>
    public TestEditorLauncher Editors { get; } = new();

    public TestMessages Messages { get; } = new();

    public WadToolSettingsSession Session { get; }

    public FakeAgentPrompt Prompt { get; } = new();

    /// <summary>The name of the agent bridge, which is unique for every host of a test, so no test touches the pipe of a running program.</summary>
    public string AgentBridgeName { get; }

    /// <summary>The name of the pipe of the agent bridge.</summary>
    public string PipeName => UserPipeOperations.PipeName("nmcp", AgentBridgeName);

    /// <summary>Gets the undo history of the destination wad.</summary>
    public Nickelony.Toolkit.Undo.UndoHistory History => WadHistory.History;

    /// <summary>Gets the history service of the session of the destination wad; a test opens a destination first.</summary>
    public WadHistory WadHistory => WadHistory.Of(Workspace.Destination ?? throw new InvalidOperationException("The test has not opened a destination wad."));

    public IWadWorkspace Workspace => Provider.GetRequiredService<IWadWorkspace>();

    /// <summary>Opens an editor session on an object of the destination wad, as the launcher opens one for the editor of the object; a test opens the wad first.</summary>
    public EditorSession OpenEditor(IWadObjectId id)
    {
        var destination = Workspace.Destination ?? throw new InvalidOperationException("The test has not opened a destination wad.");

        return WadEditorSessions.Of(destination).Open(new WadObjectTarget(destination, id));
    }

    /// <summary>Selects objects in the tree of a wad, as the tree of the main window reports what the user selected; a test opens the wad first.</summary>
    /// <param name="area">The tree.</param>
    /// <param name="ids">The ids, in the order of the tree.</param>
    public void SelectInTree(WadArea area, IEnumerable<IWadObjectId> ids)
        => WadTreeSelection.Of(Workspace.Get(area) ?? throw new InvalidOperationException("The test has not opened a wad in the " + area + " role.")).Set(ids);

    public string KeyBindingsFile { get; }

    /// <summary>The agent settings of the suite of this host; a test that plays two windows of one user gives both the same file.</summary>
    public string AgentSettingsFile { get; }

    public SuiteAgentSettingsStore AgentSettings => Provider.GetRequiredService<SuiteAgentSettingsStore>();

    public AgentToolController AgentController => Provider.GetRequiredService<AgentToolController>();

    public ServiceProvider Provider { get; }

    /// <summary>Gets the open wads of the host by role, with the unsaved mark of the destination.</summary>
    public TestWads Wads { get; }

    /// <summary>Gets the notifications of the main window, whose messages the window shows.</summary>
    public NotificationService Notifications => Provider.GetRequiredService<NotificationService>();

    public CommandHost Host => Provider.GetRequiredService<CommandHost>();

    public void Dispose()
    {
        Provider.Dispose();
        SynchronizationContext.SetSynchronizationContext(_previousContext);

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}

internal sealed class CapturingLoggerProvider(List<string> lines) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName)
        => new CapturingLogger(lines);

    public void Dispose() { }

    private sealed class CapturingLogger(List<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel)
            => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (lines)
                lines.Add($"{logLevel}: {formatter(state, exception)}" + (exception is null ? string.Empty : " | " + exception.Message));
        }
    }
}
