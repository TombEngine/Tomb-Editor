using CommunityToolkit.Mvvm.Messaging;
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
using WadTool.Documents;
using WadTool.Features.Main;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool.Tests.Characterization;

/// <summary>
/// A <see cref="WadToolClass"/> without a window: a synchronization context for the test thread, a default
/// configuration (never loaded from or saved to the user settings), and the changes of the destination that the operations report and the messages posted to the notifications
/// of the main window, collected for assertions. The operations of the main window (<see cref="Shell"/>) and the content operations of the commands (<see cref="Content"/>) run over it
/// as the commands run them, from the registrations of the program, with dialogs and editors that fail when asked; each change of the destination is recorded in the history of its
/// session. An editor that a test drives runs in an editor session of the destination (<see cref="OpenEditor(IWadObjectId)"/>).
/// </summary>
internal sealed class ToolScope : IDisposable
{
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private readonly ServiceProvider _services;

    /// <param name="context">The synchronization context of the test thread while the scope lives, or <see langword="null"/> for one that runs
    /// every callback at once.</param>
    /// <param name="dialogs">The dialogs and prompts with the answers of the test, or <see langword="null"/> for ones that fail when asked.</param>
    public ToolScope(SynchronizationContext? context = null, TestWadToolDialogs? dialogs = null)
    {
        SynchronizationContext.SetSynchronizationContext(context ?? new SynchronizationContext());
        Settings = WadToolSettingsSession.CreateDetached(new Configuration());

        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService());
        services.AddSingleton(Settings);
        dialogs ??= new TestWadToolDialogs { Strict = true };

        services.AddSingleton<IWadToolDialogs>(dialogs);
        services.AddSingleton<IWadFilePrompts>(dialogs);
        services.AddSingleton<IWadObjectPrompts>(dialogs);
        services.AddSingleton<IEditorLauncher>(new TestEditorLauncher { Strict = true });
        services.AddSingleton<UserRunActivity>();
        services.AddWadToolCommandContributors();
        Registrations = [.. services];
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        Tool = _services.GetRequiredService<WadToolClass>();
        Notifications = _services.GetRequiredService<NotificationService>();
        Messenger = _services.GetRequiredService<IMessenger>();
        Messenger.Register<ToolScope, WadChangedMessage>(this, static (scope, message) => scope.OnWadChanged(message));
        Notifications.Posted += OnNotificationPosted;
    }

    public WadToolClass Tool { get; }

    /// <summary>Gets the registrations that <see cref="Services"/> was built from.</summary>
    public IReadOnlyList<ServiceDescriptor> Registrations { get; }

    /// <summary>Gets the services of the scope: the registrations of the program without its window.</summary>
    public IServiceProvider Services => _services;

    /// <summary>Gets the messenger of the scope, on which the services announce what changed.</summary>
    public IMessenger Messenger { get; }

    /// <summary>Gets the open wads of the scope.</summary>
    public IWadWorkspace Workspace => _services.GetRequiredService<IWadWorkspace>();

    /// <summary>Gets the settings session of the scope, which keeps its configuration in memory only.</summary>
    public WadToolSettingsSession Settings { get; }

    /// <summary>Gets the configuration that the operations of the scope read.</summary>
    public Configuration Configuration => Settings.Configuration;

    /// <summary>Gets the notifications of the main window, whose messages <see cref="Messages"/> collects.</summary>
    public NotificationService Notifications { get; }

    /// <summary>Gets the operations of the main window over the tool object, made at the first use; a dialog that an operation opens fails the case.</summary>
    public WadToolShell Shell => _services.GetRequiredService<WadToolShell>();

    /// <summary>Gets the content operations of the commands over the tool object, made at the first use.</summary>
    public WadContentService Content => _services.GetRequiredService<WadContentService>();

    /// <summary>Gets the owner to pass to the operations that take one: a window that does not exist (handle zero). No dialog opens for it.</summary>
    public IWindowOwner Owner { get; } = new NoWindowOwner();

    /// <summary>Gets the messages that the operations posted to the notifications of the main window, as "Type: text".</summary>
    public List<string> Messages { get; } = [];

    /// <summary>Gets the number of times that an operation reported a change of the content of the destination wad.</summary>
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

    /// <summary>Opens an editor session on an object of the destination wad, as the launcher opens one for the editor of the object.</summary>
    public EditorSession OpenEditor(IWadObjectId id)
        => WadEditorSessions.Of(DestinationSession).Open(new WadObjectTarget(DestinationSession, id));

    /// <summary>Opens an editor session on the whole destination wad, as the launcher opens one for the mesh editor.</summary>
    public EditorSession OpenEditor()
        => WadEditorSessions.Of(DestinationSession).Open(new WadTarget(DestinationSession));

    /// <summary>Makes the animation editor of a moveable of the destination wad in an editor session of its own, with the notifications of the main window unless others are given.</summary>
    public AnimationEditor EditAnimations(WadMoveableId id, INotificationService? notifications = null)
        => new(OpenEditor(id), Configuration, _services.GetRequiredService<IReferenceLevelService>(), notifications ?? Notifications, id);

    private WadSession DestinationSession => Workspace.Destination ?? throw new InvalidOperationException("The scope has no destination wad.");

    public void Dispose()
    {
        Messenger.UnregisterAll(this);
        _services.Dispose();
        Notifications.Posted -= OnNotificationPosted;
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    }

    private void OnWadChanged(WadChangedMessage message)
    {
        if (message.Session == Workspace.Destination)
            DestinationChanges++;
    }

    private void OnNotificationPosted(Notification notification)
        => Messages.Add(notification.Type + ": " + notification.Text);

    private sealed class NoWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}
