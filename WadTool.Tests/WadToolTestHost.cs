using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Threading;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Composition;
using WadTool.History;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Tests;

/// <summary>
/// The composition root of WadTool over fake dialogs and message boxes and settings in memory, with the file of the key bindings in a folder of its own.
/// It must be built on the UI thread of the test application (<c>StaUiThread</c>), where the command host takes its dispatcher.
/// </summary>
internal sealed class WadToolTestHost : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wadtool-host-test-" + Guid.NewGuid().ToString("N"));
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;

    public WadToolTestHost(WadToolSettingsSession? session = null, WadHistoryOptions? history = null)
    {
        Directory.CreateDirectory(_folder);

        // The tool object raises its events on the synchronization context of the thread, as the program sets one before it builds the tool object.
        SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());

        Session = session ?? WadToolSettingsSession.CreateDetached(new Configuration());
        KeyBindingsFile = Path.Combine(_folder, "WadToolKeyBindings.json");

        var services = new ServiceCollection();

        services.AddSingleton<IMessageService>(Messages);
        services.AddSingleton<IWadToolDialogs>(Dialogs);
        services.AddSingleton<IPreviewPanelFactory, TestPreviewPanelFactory>();
        services.AddTransient<ILocalizationService, LocalizationService>();

        if (history is not null)
            services.AddSingleton(history);

        services.AddWadTool(Session, KeyBindingsFile);

        Provider = services.BuildServiceProvider();

        // The history follows the tool object from its construction, so it exists before the first test step and no test depends on who resolved it first.
        _ = Provider.GetRequiredService<WadHistory>();
    }

    public TestWadToolDialogs Dialogs { get; } = new();

    public TestMessages Messages { get; } = new();

    public WadToolSettingsSession Session { get; }

    public Nickelony.Toolkit.Undo.UndoHistory History => WadHistory.History;

    public WadHistory WadHistory => Provider.GetRequiredService<WadHistory>();

    public string KeyBindingsFile { get; }

    public ServiceProvider Provider { get; }

    public WadToolClass Tool => Provider.GetRequiredService<WadToolClass>();

    public CommandHost Host => Provider.GetRequiredService<CommandHost>();

    public void Dispose()
    {
        Provider.Dispose();
        SynchronizationContext.SetSynchronizationContext(_previousContext);

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
