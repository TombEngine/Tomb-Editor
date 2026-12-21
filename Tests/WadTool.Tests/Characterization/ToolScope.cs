using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Threading;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Composition;
using WadTool.Features.Main;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Tests.Characterization;

/// <summary>
/// A <see cref="WadToolClass"/> without a window: the synchronization context that <c>WadToolClass.RaiseEvent</c> needs, a default
/// configuration (never loaded from or saved to the user settings) and the events that the operations raise, collected for assertions.
/// The operations of the main window (<see cref="Shell"/>) and the content operations of the commands (<see cref="Content"/>) run over it as the commands
/// run them, from the registrations of the program, with dialogs that fail when asked; each change of the destination is recorded in the history of its session.
/// </summary>
internal sealed class ToolScope : IDisposable
{
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private readonly ServiceProvider _services;

    public ToolScope()
    {
        SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());

        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService());
        services.AddSingleton(WadToolSettingsSession.CreateDetached(new Configuration()));
        services.AddSingleton<IWadToolDialogs>(new TestWadToolDialogs { Strict = true });
        services.AddSingleton<UserRunActivity>();
        services.AddWadToolCommandContributors();
        Registrations = [.. services];
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        Tool = _services.GetRequiredService<WadToolClass>();
        Tool.EditorEventRaised += OnEditorEvent;
    }

    public WadToolClass Tool { get; }

    /// <summary>Gets the registrations that <see cref="Services"/> was built from.</summary>
    public IReadOnlyList<ServiceDescriptor> Registrations { get; }

    /// <summary>Gets the services of the scope: the registrations of the program without its window.</summary>
    public IServiceProvider Services => _services;

    /// <summary>Gets the operations of the main window over the tool object, made at the first use; a dialog that an operation opens fails the case.</summary>
    public WadToolShell Shell => _services.GetRequiredService<WadToolShell>();

    /// <summary>Gets the content operations of the commands over the tool object, made at the first use.</summary>
    public WadContentService Content => _services.GetRequiredService<WadContentService>();

    /// <summary>Gets the owner to pass to the operations that take one: a window that does not exist (handle zero). No dialog opens for it.</summary>
    public IWindowOwner Owner { get; } = new NoWindowOwner();

    /// <summary>Gets the messages that the operations sent to the user, as "Type: text".</summary>
    public List<string> Messages { get; } = [];

    /// <summary>Gets the number of times that an operation reported a change of the destination wad.</summary>
    public int DestinationChanges { get; private set; }

    public Wad2 Destination
    {
        get => Tool.DestinationWad;
        set => Tool.DestinationWad = value;
    }

    public Wad2 Source
    {
        get => Tool.SourceWad;
        set => Tool.SourceWad = value;
    }

    public void Dispose()
    {
        _services.Dispose();
        Tool.EditorEventRaised -= OnEditorEvent;
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    }

    private void OnEditorEvent(IEditorEvent editorEvent)
    {
        switch (editorEvent)
        {
            case WadToolClass.MessageEvent message:
                Messages.Add(message.Type + ": " + message.Message);
                break;

            case WadToolClass.DestinationWadChangedEvent:
                DestinationChanges++;
                break;
        }
    }

    private sealed class NoWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}
