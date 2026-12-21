#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Undo;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor;

// The state and the notices that moved out of the editor into services: the ones of the level session (the selection, the picks and the undo history), and the notifications
// and the mode and tool of the program. The members
// here forward to the service (of the current session, for the state of a level) for the callers that still reach it through the editor, and the messages of the services are
// raised again as the events of EditorEventRaised for the subscribers that listen there. A message type is only ever raised from the messenger to the events here, never the
// other way, so no change comes back as an echo.
public partial class Editor
{
    private ISelectionService? _selection;
    private IPickService? _picks;
    private EditorUndoManager? _undo;

    // The index, not the room: the room object of a deleted room would linger after a few deletions in a row on the 2D map.
    private int _previousRoom;

    /// <summary>Gets or sets the selected sectors of the selected room, as <see cref="ISelectionService.Sectors"/> of the current level session holds them.</summary>
    public SectorSelection SelectedSectors
    {
        get => Selection.Sectors;
        set => Selection.SelectSectors(value);
    }

    /// <summary>Gets or sets the sectors that the pointer highlights, as <see cref="ISelectionService.HighlightedSectors"/> of the current level session holds them.</summary>
    public SectorSelection HighlightedSectors
    {
        get => Selection.HighlightedSectors;
        set => Selection.HighlightSectors(value);
    }

    /// <summary>Gets what the user selected last, sectors or a spatial object (<see cref="ISelectionService.LastKind"/> of the current level session).</summary>
    public LastSelectionType LastSelection => Selection.LastKind;

    // The members of the selected rooms and object, of the picks and of the undo history are not annotated, as the editor's own members are not, so that their callers get no new nullable
    // warnings; the services that they forward to state which values may be null.
#nullable disable annotations

    /// <summary>
    /// Gets or sets the selected rooms of the current level session (<see cref="ISelectionService.Rooms"/>), the selected room first. Another list also selects no sectors.
    /// </summary>
    public IReadOnlyList<Room> SelectedRooms
    {
        get => _selection?.Rooms ?? [];
        set => Selection.SelectRooms(value);
    }

    /// <summary>Gets or sets the selected room, the first of <see cref="SelectedRooms"/>; setting another room selects that room alone.</summary>
    public Room SelectedRoom
    {
        get => _selection?.Room;
        set
        {
            if (value == SelectedRoom)
                return;

            SelectedRooms = [value];
        }
    }

    /// <summary>Gets the room that was selected before the selected one, or the first room of the level when that room is gone.</summary>
    public Room PreviousRoom
        => Level?.Rooms?[_previousRoom];

    /// <summary>Gets or sets the selected object of the current level session (<see cref="ISelectionService.Object"/>); it is inside a room of the level.</summary>
    /// <exception cref="ArgumentException">The object is not inside a room of the level.</exception>
    public ObjectInstance SelectedObject
    {
        get => _selection?.Object;
        set
        {
            if (value is { Room: { } room } && Array.IndexOf(Level.Rooms, room) == -1)
                throw new ArgumentException("The object to be selected is not part of the level.", nameof(value));

            Selection.SelectObject(value);
        }
    }

    /// <summary>Gets or sets the action that the user performs (<see cref="IModeService.Action"/>), or <see langword="null"/> for none.</summary>
    public IEditorAction Action
    {
        get => _modes.Action;
        set => _modes.SetAction(value);
    }

    /// <summary>Gets or sets the texture area that painting applies (<see cref="IPickService.Texture"/> of the current level session).</summary>
    public TextureArea SelectedTexture
    {
        get => _picks?.Texture ?? TextureArea.None;
        set => Picks.SelectTexture(value);
    }

    /// <summary>Gets or sets the items that the user chose in the browsers (<see cref="IPickService.ChosenItems"/> of the current level session); never <see langword="null"/>.</summary>
    public IReadOnlyList<IWadObject> ChosenItems
    {
        get => _picks?.ChosenItems ?? [];
        set => Picks.ChooseItems(value);
    }

    /// <summary>
    /// Gets or sets the bookmarked object (<see cref="IPickService.Bookmark"/> of the current level session). An object that is no longer in a room of the level reads as
    /// <see langword="null"/>.
    /// </summary>
    public ObjectInstance BookmarkedObject
    {
        get
        {
            ObjectInstance bookmark = _picks?.Bookmark;

            if (bookmark is null || Level is null || !Level.ExistingRooms.SelectMany(static room => room.AnyObjects).Contains(bookmark))
                return null;

            return bookmark;
        }
        set => Picks.SetBookmark(value);
    }

    /// <summary>Gets the undo history of the current level session, or <see langword="null"/> before the first level.</summary>
    public EditorUndoManager UndoManager
        => _undo;

#nullable enable annotations

    /// <summary>Gets or sets the mode of the editor (<see cref="IModeService.Mode"/>); another mode runs the reactions of <see cref="IModeService.SwitchMode"/>.</summary>
    public EditorMode Mode
    {
        get => _modes.Mode;
        set => _modes.SwitchMode(value);
    }

    /// <summary>Gets or sets the tool of the editor (<see cref="IModeService.Tool"/>); another tool is remembered for the mode (<see cref="IModeService.SelectTool"/>).</summary>
    public EditorTool Tool
    {
        get => _modes.Tool;
        set => _modes.SelectTool(value);
    }

    /// <summary>
    /// Gets or sets the highlighted split (<see cref="IModeService.HighlightedSplit"/>): 0 means that the keys QA WS ED RF act as usual, 1 to 9 make them act as if that number
    /// key was held down.
    /// </summary>
    public int HighlightedSplit
    {
        get => _modes.HighlightedSplit;
        set => _modes.HighlightSplit(value);
    }

    /// <summary>Applies new level settings and makes the change undoable (<see cref="EditorUndoManager.UpdateLevelSettingsWithUndo"/> of the current level session).</summary>
    /// <param name="newSettings">The settings to apply.</param>
    /// <param name="companions">Further undo steps of the same user action, which are pushed together with the settings step.</param>
    public void UpdateLevelSettingsWithUndo(LevelSettings newSettings, params UndoRedoInstance[] companions)
        => _undo?.UpdateLevelSettingsWithUndo(newSettings, companions);

    /// <summary>Returns whether a change of the level resources may start (<see cref="EditorUndoManager.EnsureNoResourceChangePending"/> of the current level session).</summary>
    public bool EnsureNoResourceChangePending()
        => _undo?.EnsureNoResourceChangePending() ?? true;

    /// <summary>Starts the undo step of a change of the level resources (<see cref="EditorUndoManager.BeginResourceChange"/> of the current level session).</summary>
    /// <param name="announceChange">Applies the change to a copy of the settings, so the step knows the resources that the change adds.</param>
    /// <param name="blockUndoReason">Blocks undo and redo with this message until the scope is disposed, for a change that is applied in the background.</param>
    /// <exception cref="InvalidOperationException">The editor has no level yet.</exception>
    public ResourceChangeScope BeginResourceChange(Action<LevelSettings>? announceChange = null, string? blockUndoReason = null)
        => UndoHistory.BeginResourceChange(announceChange, blockUndoReason);

    /// <summary>Gets the color that the user last used from the palette (<see cref="IPickService.PaletteColor"/> of the current level session).</summary>
    public ColorC LastUsedPaletteColor
        => _picks?.PaletteColor ?? PickService.DefaultPaletteColor;

    /// <summary>Records the color that the user last used from the palette (<see cref="IPickService.UsePaletteColor"/>).</summary>
    /// <param name="color">The color.</param>
    public void LastUsedPaletteColorChange(ColorC color)
        => Picks.UsePaletteColor(color);

    /// <summary>Determines whether a room is one of <see cref="SelectedRooms"/>.</summary>
    /// <param name="room">The room.</param>
    /// <returns><see langword="true"/> when the room is selected.</returns>
    public bool SelectedRoomsContains(Room room)
        => SelectedRooms.Contains(room);

    private ISelectionService Selection
        => _selection ?? throw new InvalidOperationException("The editor has no level yet.");

    private IPickService Picks
        => _picks ?? throw new InvalidOperationException("The editor has no level yet.");

    private EditorUndoManager UndoHistory
        => _undo ?? throw new InvalidOperationException("The editor has no level yet.");

    /// <summary>Shows the user a message in a popup, which is no dialog, through <see cref="INotificationService"/>.</summary>
    /// <param name="message">The text, or an empty text to remove the message that is shown.</param>
    /// <param name="type">The kind of the message.</param>
    /// <param name="force">Whether the message is shown in the main window even when another window is active.</param>
    public void SendMessage(string message = "", PopupType type = PopupType.None, bool force = false)
    {
        if (string.IsNullOrEmpty(message))
            _notifications.Clear();
        else
            _notifications.Notify(message, type, force);
    }

    private void RegisterServiceMessages()
    {
        _messenger.Register<Editor, LevelSessionChangedMessage>(this, static (editor, message) => editor.TakeSession(message.Current));

        _messenger.Register<Editor, RoomSelectionChangedMessage>(this, static (editor, message) => editor.RaiseRoomSelectionEvent(message.Previous, message.Current));

        _messenger.Register<Editor, ObjectSelectionChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new SelectedObjectChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SectorSelectionChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new SelectedSectorsChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SectorHighlightChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new HighlightedSectorChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SelectedTextureChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new SelectedTexturesChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, ChosenItemsChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new ChosenItemsChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, BookmarkChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new BookmarkedObjectChanged { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, ModeChangedMessage>(this, static (editor, message) => editor.RaiseModeEvent(message.Previous, message.Current));

        _messenger.Register<Editor, ToolChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new ToolChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, ActionChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new ActionChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, HighlightedSplitChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new HighlightedSplitChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, NotificationPostedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new MessageEvent { Message = message.Text, Type = message.Type, ForceInMainWindow = message.ShowWhileInactive }));

        _messenger.Register<Editor, NotificationsClearedMessage>(this, static (editor, _)
            => editor.RaiseBridgedEvent(new MessageEvent { Message = string.Empty, Type = PopupType.None }));

        _messenger.Register<Editor, UndoStackChangedMessage>(this, static (editor, message) => editor.RaiseUndoStackEvent(message));

        // A host that already has a session (one that another editor opened for the same level) sends no message for this editor, so the editor takes the services of that
        // session now.
        if (_sessions.Current is { } session)
            TakeSession(session);
    }

    // Binds the forwarders to the services of the session, and raises the legacy events of the object and the picks that differ from those of the previous session, and then the
    // one of the undo history of the new session, as the editor did when it reset them for a new level. The rooms are announced by the level setter, after the event of the
    // level. The undo history restores through the level document of the editor, which the editor binds to the session before the history is made.
    private void TakeSession(LevelSession session)
    {
        ISelectionService? previousSelection = _selection;
        IPickService? previousPicks = _picks;
        var selection = session.Services.GetRequiredService<ISelectionService>();
        var picks = session.Services.GetRequiredService<IPickService>();

        session.Services.GetRequiredService<LevelDocumentSlot>().Bind(this);

        _selection = selection;
        _picks = picks;
        _undo = session.Services.GetRequiredService<EditorUndoManager>();

        if (previousSelection is not null && !ReferenceEquals(previousSelection.Object, selection.Object))
            RaiseBridgedEvent(new SelectedObjectChangedEvent { Previous = previousSelection.Object, Current = selection.Object });

        if (previousPicks is null)
            return;

        if (!previousPicks.ChosenItems.SequenceEqual(picks.ChosenItems))
            RaiseBridgedEvent(new ChosenItemsChangedEvent { Previous = previousPicks.ChosenItems, Current = picks.ChosenItems });

        if (previousPicks.Texture != picks.Texture)
            RaiseBridgedEvent(new SelectedTexturesChangedEvent { Previous = previousPicks.Texture, Current = picks.Texture });

        if (!ReferenceEquals(previousPicks.Bookmark, picks.Bookmark))
            RaiseBridgedEvent(new BookmarkedObjectChanged { Previous = previousPicks.Bookmark, Current = picks.Bookmark });

        // The history of the new level is empty, as the clear of the history of the old level left it.
        RaiseUndoStackEvent(_undo.CreateStackMessage());
    }

    private void RaiseUndoStackEvent(UndoStackChangedMessage stack)
    {
        RaiseBridgedEvent(new UndoStackChangedEvent
        {
            UndoPossible = stack.UndoPossible,
            RedoPossible = stack.RedoPossible,
            UndoReversible = stack.UndoReversible,
            RedoReversible = stack.RedoReversible
        });
    }

    // Raises the legacy event of a change of the selected rooms: SelectedRoomChangedEvent when the selected room changed, else SelectedRoomsChangedEvent. The room selected
    // before is kept by its index, and the level settings keep the selected room for the next time the level is opened.
    private void RaiseRoomSelectionEvent(IReadOnlyList<Room>? previous, IReadOnlyList<Room> current)
    {
        Level? level = Level;
        IReadOnlyList<Room>? legacyPrevious = previous is { Count: > 0 } ? previous : null;

        _previousRoom = legacyPrevious is not null && level is not null ? Math.Max(Array.IndexOf(level.Rooms, legacyPrevious[0]), 0) : 0;

        if (legacyPrevious is null || legacyPrevious[0] != current[0])
            RaiseBridgedEvent(new SelectedRoomChangedEvent(legacyPrevious, current));
        else
            RaiseBridgedEvent(new SelectedRoomsChangedEvent { Previous = legacyPrevious, Current = current });

        if (level is not null)
            level.Settings.LastSelectedRoom = Array.IndexOf(level.Rooms, current[0]);
    }

    // Raises the legacy event of a switch of the mode. A switch to the lighting mode first relights the rooms whose lighting waits for it, as the views that hear the switch draw
    // the light.
    private void RaiseModeEvent(EditorMode previous, EditorMode current)
    {
        if (current == EditorMode.Lighting && Level is { } level)
            RelightRoomsCore([.. level.ExistingRooms.Where(static room => room.PendingRelight)]);

        RaiseBridgedEvent(new ModeChangedEvent { Previous = previous, Current = current });
    }

#if DEBUG
    // Chains deeper than this are logged: a subscriber of a raised event changed state through a service, whose message came back here, and so on (rule 5 of the bus in
    // docs/editor-state.md). Setters keep their equality check, so a chain ends; a deep one is worth reading.
    private const int DeepBridgeChain = 4;

    private int _bridgeDepth;
#endif

    private void RaiseBridgedEvent(IEditorEvent eventObj)
    {
#if DEBUG
        _bridgeDepth++;

        try
        {
            if (_bridgeDepth > DeepBridgeChain)
                logger.Debug("The message-to-event bridge of the editor is {Depth} events deep at {Event}.", _bridgeDepth, eventObj.GetType().Name);

            RaiseEvent(eventObj);
        }
        finally
        {
            _bridgeDepth--;
        }
#else
        RaiseEvent(eventObj);
#endif
    }
}
