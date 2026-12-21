using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Threading;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Settings;

namespace WadTool.Tests.Characterization;

/// <summary>
/// A <see cref="WadToolClass"/> without a window: the synchronization context that <c>WadToolClass.RaiseEvent</c> needs, a default
/// configuration (never loaded from or saved to the user settings), and the events that the operations raise and the messages posted to the notifications of the main
/// window, collected for assertions. The operations of the main window (<see cref="Shell"/>) and the content operations of the commands (<see cref="Content"/>) run over it
/// as the commands run them, with dialogs that fail when asked.
/// </summary>
internal sealed class ToolScope : IDisposable
{
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private WadHistory? _history;
    private WadToolShell? _shell;
    private WadContentService? _content;

    public ToolScope()
    {
        SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
        Settings = WadToolSettingsSession.CreateDetached(new Configuration());
        Tool = new WadToolClass(Configuration);
        Tool.EditorEventRaised += OnEditorEvent;
        Notifications.Posted += OnNotificationPosted;
    }

    public WadToolClass Tool { get; }

    /// <summary>Gets the settings session of the scope, which keeps its configuration in memory only.</summary>
    public WadToolSettingsSession Settings { get; }

    /// <summary>Gets the configuration that the operations of the scope read.</summary>
    public Configuration Configuration => Settings.Configuration;

    /// <summary>Gets the notifications of the main window, whose messages <see cref="Messages"/> collects.</summary>
    public NotificationService Notifications { get; } = new();

    /// <summary>
    /// Gets the operations of the main window over the tool object, made at the first use: each change of the wad is recorded in a history of the scope, and a dialog that an
    /// operation opens fails the case.
    /// </summary>
    public WadToolShell Shell
    {
        get
        {
            _shell ??= new WadToolShell(Tool, Settings, Notifications, new TestWadToolDialogs { Strict = true }, History, new UserRunActivity());

            return _shell;
        }
    }

    /// <summary>Gets the content operations of the commands over the tool object, made at the first use; they record each change of the wad in the history of the scope.</summary>
    public WadContentService Content
    {
        get
        {
            _content ??= new WadContentService(Tool, History, Configuration);

            return _content;
        }
    }

    /// <summary>Gets the owner to pass to the operations that take one: a window that does not exist (handle zero). No dialog opens for it.</summary>
    public IWindowOwner Owner { get; } = new NoWindowOwner();

    /// <summary>Gets the messages that the operations posted to the notifications of the main window, as "Type: text".</summary>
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

    /// <summary>Gets the undo history of the scope, made at the first use, which records the changes of <see cref="Shell"/> and <see cref="Content"/>.</summary>
    private WadHistory History
    {
        get
        {
            _history ??= new WadHistory(Tool, new UndoTracker(), new WadHistoryOptions(), new LocalizationService());

            return _history;
        }
    }

    public void Dispose()
    {
        _shell?.Dispose();
        _history?.Dispose();
        Tool.EditorEventRaised -= OnEditorEvent;
        Notifications.Posted -= OnNotificationPosted;
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    }

    private void OnEditorEvent(IEditorEvent editorEvent)
    {
        if (editorEvent is WadToolClass.DestinationWadChangedEvent)
            DestinationChanges++;
    }

    private void OnNotificationPosted(Notification notification)
        => Messages.Add(notification.Type + ": " + notification.Text);

    private sealed class NoWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}
