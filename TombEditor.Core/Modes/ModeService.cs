using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.Modes;

/// <summary>
/// The mode, the tool, the action and the highlighted split of the editor, kept as one immutable state that a change replaces, so a reader on another thread always sees values
/// that belong together.
/// </summary>
public sealed class ModeService : IModeService, IDisposable
{
    private readonly IMessenger _messenger;
    private readonly ISettings _settings;
    private readonly INotificationService _notifications;
    private readonly ILevelSessionHost _sessions;
    private readonly LastToolPerMode _lastTools;

    private State _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModeService"/> class in the geometry mode, with the tool that the geometry mode used last, no action and no split.
    /// </summary>
    /// <param name="messenger">The messenger of the program, on which the changes are announced and an apply of the settings is heard.</param>
    /// <param name="settings">The settings, which keep the tool of each mode and tell whether a switch of the mode discards the selected sectors.</param>
    /// <param name="notifications">The notifications, whose message a switch between the 2D map and a 3D mode clears.</param>
    /// <param name="sessions">The level sessions, whose current selection a switch of the mode and a change of the tool change.</param>
    public ModeService(IMessenger messenger, ISettings settings, INotificationService notifications, ILevelSessionHost sessions)
    {
        _messenger = messenger;
        _settings = settings;
        _notifications = notifications;
        _sessions = sessions;
        _lastTools = new LastToolPerMode(settings);
        _state = new State(EditorMode.Geometry, _lastTools.For(EditorMode.Geometry), null, 0);

        _messenger.Register<ModeService, SettingsAppliedMessage>(this, static (service, _) => service.RestoreToolOfSettings());
    }

    /// <inheritdoc/>
    public EditorMode Mode => Volatile.Read(ref _state).Mode;

    /// <inheritdoc/>
    public EditorTool Tool => Volatile.Read(ref _state).Tool;

    /// <inheritdoc/>
    public IEditorAction? Action => Volatile.Read(ref _state).Action;

    /// <inheritdoc/>
    public int HighlightedSplit => Volatile.Read(ref _state).HighlightedSplit;

    /// <inheritdoc/>
    public void SwitchMode(EditorMode mode)
    {
        State previous = _state;

        if (mode == previous.Mode)
            return;

        Volatile.Write(ref _state, previous with { Mode = mode });

        // The message shown over the 3D view means nothing on the 2D map, and the other way round.
        if ((previous.Mode == EditorMode.Map2D) != (mode == EditorMode.Map2D))
            _notifications.Clear();

        if (_settings.Get(InterfaceSettings.DiscardSelectionOnModeSwitch))
            CurrentSelection()?.ClearSectors();

        RestoreTool(mode);
        EndSectorHighlight();

        _messenger.SendThroughSession(new ModeChangedMessage(previous.Mode, mode), _sessions.Current);
    }

    /// <inheritdoc/>
    public void SelectTool(EditorTool tool)
    {
        State previous = _state;

        if (tool == previous.Tool && tool.GridSize == previous.Tool.GridSize)
            return;

        Volatile.Write(ref _state, previous with { Tool = tool });

        // The extension may be off at the next start.
        if (tool.ExtensionTool is null)
            _lastTools.Remember(previous.Mode, tool);

        EndSectorHighlight();

        _messenger.Send(new ToolChangedMessage(previous.Tool, tool));
    }

    /// <inheritdoc/>
    public void RestoreTool(EditorMode mode)
        => SelectTool(_lastTools.For(mode));

    /// <summary>Stops hearing the settings; the service ends with the program.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    /// <inheritdoc/>
    public void SetAction(IEditorAction? action)
    {
        State previous = _state;

        if (Equals(action, previous.Action))
            return;

        Volatile.Write(ref _state, previous with { Action = action });
        _messenger.Send(new ActionChangedMessage(previous.Action, action));
    }

    /// <inheritdoc/>
    public void HighlightSplit(int split)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(split);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(split, IModeService.MaxSplit);

        State previous = _state;

        if (split == previous.HighlightedSplit)
            return;

        Volatile.Write(ref _state, previous with { HighlightedSplit = split });
        _messenger.Send(new HighlightedSplitChangedMessage(previous.HighlightedSplit, split));
    }

    // Applied settings may keep another tool: the geometry mode takes the tool that they keep for it, and every other mode the one that they keep for the texturing modes.
    private void RestoreToolOfSettings()
    {
        // The settings know nothing of the tools of the extensions, so one of these stays.
        if (Tool.ExtensionTool is null)
            RestoreTool(Mode == EditorMode.Geometry ? EditorMode.Geometry : EditorMode.FaceEdit);
    }

    // A sector stays highlighted until the pointer moves again, so a change of the mode or the tool, which changes what the pointer would do, ends it.
    private void EndSectorHighlight()
        => CurrentSelection()?.HighlightSectors(SectorSelection.None);

    // The selection of the level that is open; there is none before the first level.
    private ISelectionService? CurrentSelection()
        => _sessions.Current?.Services.GetRequiredService<ISelectionService>();

    private sealed record State(EditorMode Mode, EditorTool Tool, IEditorAction? Action, int HighlightedSplit);
}
