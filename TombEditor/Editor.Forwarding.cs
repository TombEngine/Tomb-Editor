#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.AutoSave;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.FileWatching;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor;

// The state, the notices and the events that moved out of the editor into services: the ones of the level session (the level document with the change notices of the level,
// the watcher of the level files, the selection with its repair, the picks, the undo history, the statistics and the lighting of the rooms), and the opener of levels, the hub
// of the legacy events, the notifications, the mode and tool, the state of the 3D view and the autosave of the program; and the requests to the 3D view and the main window,
// which the views carry out through request services. The editor holds no state of its own: its fields are the services that it was given and the services of the session
// that it took. The members here forward to the service (of the current session, for the state of a level) for the callers that still reach it through the editor, and the
// messages of the services are raised again as the events of the hub for the subscribers that listen there. A message type is either raised from the messenger as an event
// here or sent from an event (a change of the configuration, a compile), never both, so no change comes back as an echo. A request to the main window, and a flight or a
// preview of the camera, made through the editor is also raised as its legacy event, for the subscribers that still hear it there; made on its service it is not. A reset of
// the camera is announced by its service, so it is raised as its legacy event wherever it was asked for.
public partial class Editor
{
    private ILevelDocument? _document;
    private LevelFileWatcher? _files;
    private ISelectionService? _selection;
    private IPickService? _picks;
    private EditorUndoManager? _undo;
    private ILevelStatistics? _statistics;
    private ILevelLighting? _lighting;

    /// <summary>Gets or sets the selected sectors of the selected room, as <see cref="ISelectionService.Sectors"/> of the current level session holds them.</summary>
    public SectorSelection SelectedSectors
    {
        get => Selection.Sectors;
        set => Selection.SelectSectors(value);
    }

    /// <summary>Occurs when an event is raised on the hub of the legacy events (<see cref="IEditorEvents.Raised"/>), which every subscriber of the editor shares.</summary>
    public event Action<IEditorEvent> EditorEventRaised
    {
        add => _events.Raised += value;
        remove => _events.Raised -= value;
    }

    /// <summary>
    /// Raises an event on the hub of the legacy events (<see cref="IEditorEvents.Raise"/>), on the thread of the editor. An event that the services hear as a message (a change
    /// of the configuration, a compile) is sent as that message first.
    /// </summary>
    /// <param name="eventObj">The event.</param>
    public void RaiseEvent(IEditorEvent eventObj)
    {
        SynchronizationContext.Send(_ =>
        {
            SendMessageOf(eventObj);
            _events.Raise(eventObj);
        }, null);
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
    /// Gets the level of the current level session, or <see langword="null"/> before the first level; setting another level makes it the open level (<see cref="ILevelOpener.Open"/>),
    /// which raises the legacy events of a new level.
    /// </summary>
    public Level Level
    {
        get => _sessions.Current?.Level;
        set => _opener.Open(value);
    }

    /// <summary>
    /// Gets or sets whether the level has changes that were not saved (<see cref="ILevelDocument.HasUnsavedChanges"/> of the current level session); setting it marks the level as
    /// changed (<see cref="ILevelDocument.MarkChanged"/>) or as saved (<see cref="ILevelDocument.MarkSaved"/>).
    /// </summary>
    public bool HasUnsavedChanges
    {
        get => _document?.HasUnsavedChanges ?? false;
        set
        {
            if (value)
                Document.MarkChanged();
            else
                Document.MarkSaved();
        }
    }

    // The change notices of the editor (RoomGeometryChange and the others) announce their change through the level document of the current level session, which marks the level
    // and sends the message; the message comes back here as the legacy event. A notice from another thread is announced on the thread of the editor, where the legacy events
    // were raised. Nothing is announced before the first level.
    private void AnnounceChange<TChange>(TChange change) where TChange : class, ILevelChange
        => SynchronizationContext.Send(_ => _document?.Announce(change), null);

    /// <summary>Applies new settings to the level (<see cref="ILevelDocument.UpdateLevelSettings"/> of the current level session); nothing happens before the first level.</summary>
    /// <param name="newSettings">The settings, or <see langword="null"/> to apply nothing.</param>
    public void UpdateLevelSettings(LevelSettings newSettings)
    {
        if (newSettings is not null)
            _document?.UpdateLevelSettings(newSettings);
    }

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

    /// <summary>Gets the room that was selected before the selected one (<see cref="ISelectionService.PreviousRoom"/> of the current level session).</summary>
    public Room PreviousRoom
        => _selection?.PreviousRoom;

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

    /// <summary>
    /// Gets or sets the flyby sequence that the flyby timeline shows, which pasted flyby cameras join (<see cref="IPickService.FlybySequence"/> of the current level session), or
    /// <see langword="null"/> for none.
    /// </summary>
    public ushort? SelectedFlybySequence
    {
        get => _picks?.FlybySequence;
        set => Picks.SelectFlybySequence(value);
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

    /// <summary>Gets a value that tells whether the step height of the settings applies to the level (<see cref="ILevelDocument.IsPreciseGeometryAllowed"/> of the current level session).</summary>
    public bool IsPreciseGeometryAllowed
        => Document.IsPreciseGeometryAllowed;

    /// <summary>Gets the height of one step of a move, a raise or a lower, in level units (<see cref="ILevelDocument.IncrementReference"/> of the current level session).</summary>
    public int IncrementReference
        => Document.IncrementReference;

    /// <summary>Gets a value that tells whether a change of a room asks for its lighting to be computed at once: the lighting mode (<see cref="ModeServiceExtensions.ShouldRelight"/>).</summary>
    public bool ShouldRelight
        => _modes.ShouldRelight();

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

    /// <summary>Gets a value that tells whether the camera of the 3D view flies (<see cref="IViewportService.FlyMode"/>).</summary>
    public bool FlyMode
        => _viewport.FlyMode;

    /// <summary>Gets what the camera preview of the 3D view shows (<see cref="IViewportService.CameraPreview"/>).</summary>
    public CameraPreviewType CameraPreviewMode
        => _viewport.CameraPreview;

    /// <summary>Gets a value that tells whether the 3D view hides the outline of the selected object while a color is picked (<see cref="IViewportService.SelectionHidden"/>).</summary>
    public bool HiddenSelection
        => _viewport.SelectionHidden;

    /// <summary>Hides or shows the outline of the selected object while a color is picked (<see cref="IViewportService.HideSelection"/>).</summary>
    /// <param name="state"><see langword="true"/> to hide it.</param>
    public void ToggleHiddenSelection(bool state)
        => _viewport.HideSelection(state);

    /// <summary>Gets the colors and the order of the kinds of sector that the views draw sectors with (<see cref="ISectorColoring.Info"/>).</summary>
    public SectorColoringInfo SectorColoringInfo
        => _coloring.Info;

    /// <summary>Brings the color of a kind of sector forward, with an animation (<see cref="ISectorColoring.SetPriority"/>).</summary>
    /// <param name="type">The kind of sector.</param>
    public void SetSectorColoringPriority(SectorColoringType type)
        => _coloring.SetPriority(type);

    /// <summary>Gets the camera of the 3D view (<see cref="ICameraRequests.ViewCamera"/>), or <see langword="null"/> when no view is attached.</summary>
    public Camera? ViewportCamera
        => _camera.ViewCamera;

    /// <summary>
    /// Frames a room with the camera of the 3D view (<see cref="ICameraRequests.ResetCamera"/>), whose announcement (<see cref="CameraResetMessage"/>) raises
    /// <see cref="ResetCameraEvent"/>.
    /// </summary>
    /// <param name="newCamera"><see langword="true"/> to jump with a new camera at the default angles.</param>
    /// <param name="room">The room, or <see langword="null"/> for the selected room.</param>
    public void ResetCamera(bool newCamera = false, Room? room = null)
        => _camera.ResetCamera(newCamera, room);

    /// <summary>Points the camera of the 3D view at a sector of the selected room (<see cref="ICameraRequests.MoveCameraToSector"/>).</summary>
    /// <param name="sector">The sector, in the coordinates of the selected room.</param>
    public void MoveCameraToSector(VectorInt2 sector)
        => _camera.MoveCameraToSector(sector);

    /// <summary>Lets the camera of the 3D view fly or ends the flight (<see cref="ICameraRequests.ToggleFlyMode"/>), then raises <see cref="ToggleFlyModeEvent"/>.</summary>
    /// <param name="state"><see langword="true"/> to fly.</param>
    public void ToggleFlyMode(bool state)
    {
        _camera.ToggleFlyMode(state);
        RaiseEvent(new ToggleFlyModeEvent { FlyModeState = state });
    }

    /// <summary>
    /// Starts or ends the preview of a camera in the 3D view (<see cref="ICameraRequests.ToggleCameraPreview"/>), then raises <see cref="ToggleCameraPreviewEvent"/>, on which the
    /// flyby timeline plays the sequence of a flyby camera after the view did its part.
    /// </summary>
    /// <param name="state"><see langword="true"/> to start the preview.</param>
    /// <param name="obj">The camera whose view to show, or <see langword="null"/> for a preview that its caller feeds frame by frame.</param>
    public void ToggleCameraPreview(bool state, PositionBasedObjectInstance? obj = null)
    {
        _camera.ToggleCameraPreview(state, obj);
        RaiseEvent(new ToggleCameraPreviewEvent { PreviewState = state, Object = obj });
    }

    // The requests to the main window raise their legacy event first and then reach the window, which heard them last when it was a subscriber of the events.

    /// <summary>Raises <see cref="EditorQuitEvent"/>, then closes the main window (<see cref="IShellCommands.Quit"/>).</summary>
    public void Quit()
    {
        RaiseEvent(new EditorQuitEvent());
        _shell.Quit();
    }

    /// <summary>Raises <see cref="ToolWindowToggleEvent"/>, then shows or hides a tool window (<see cref="IShellCommands.ToggleToolWindow"/>).</summary>
    /// <param name="name">The logical name of the tool window, such as <c>TexturePanel</c>.</param>
    public void ToggleToolWindow(string name)
    {
        RaiseEvent(new ToolWindowToggleEvent { Name = name });
        _shell.ToggleToolWindow(name);
    }

    /// <summary>Raises <see cref="SwitchLayoutEvent"/>, then arranges the panels as a saved layout (<see cref="IShellCommands.SwitchLayout"/>).</summary>
    /// <param name="layoutIndex">The index of the saved layout, or <c>-1</c> for the default layout.</param>
    public void SwitchLayout(int layoutIndex)
    {
        RaiseEvent(new SwitchLayoutEvent { LayoutIndex = layoutIndex });
        _shell.SwitchLayout(layoutIndex);
    }

    /// <summary>Raises <see cref="DefaultControlActivationEvent"/>, then gives the focus to the default control of a panel (<see cref="IShellCommands.ActivateDefaultControl"/>).</summary>
    /// <param name="containerName">The logical name of the panel.</param>
    public void ActivateDefaultControl(string containerName)
    {
        RaiseEvent(new DefaultControlActivationEvent { ContainerName = containerName });
        _shell.ActivateDefaultControl(containerName);
    }

    /// <summary>Raises <see cref="CommandPaletteRequestedEvent"/>, then opens the command palette (<see cref="IShellCommands.ShowCommandPalette"/>).</summary>
    public void RequestCommandPalette()
    {
        RaiseEvent(new CommandPaletteRequestedEvent());
        _shell.ShowCommandPalette();
    }

    /// <summary>Raises <see cref="SuspendRenderingEvent"/>, then stops drawing the 3D view while its geometry is rebuilt (<see cref="IShellCommands.SuspendRendering"/>).</summary>
    public void SuspendRendering()
        => _shell.SuspendRendering(this);

    /// <summary>Raises <see cref="ResumeRenderingEvent"/>, then draws the 3D view again (<see cref="IShellCommands.ResumeRendering"/>).</summary>
    public void ResumeRendering()
        => _shell.ResumeRendering(this);

    /// <summary>Shows a texture area in the texture panel and brings the panel forward (<see cref="IShellCommands.ShowTexture"/>).</summary>
    /// <param name="texture">The texture area.</param>
    public void SelectTextureAndCenterView(TextureArea texture)
        => _shell.ShowTexture(texture);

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

    /// <summary>
    /// Marks the lighting of a room as outdated, or computes it at once in the lighting mode (<see cref="ILevelLighting.UpdateRoom"/> of the current level session), on the
    /// thread of the editor.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="room"/> is <see langword="null"/>.</exception>
    public void UpdateRoomLighting(Room? room)
    {
        ArgumentNullException.ThrowIfNull(room);
        SynchronizationContext.Send(_ => Lighting.UpdateRoom(room), null);
    }

    /// <summary>
    /// Marks the lighting of rooms as outdated, or computes it at once in the lighting mode, each room once (<see cref="ILevelLighting.UpdateRooms"/> of the current level
    /// session), on the thread of the editor. A <see langword="null"/> room is skipped.
    /// </summary>
    /// <param name="rooms">The rooms.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rooms"/> is <see langword="null"/>.</exception>
    public void UpdateRoomsLighting(IEnumerable<Room?>? rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        Room[] given = [.. rooms.OfType<Room>()];

        SynchronizationContext.Send(_ => Lighting.UpdateRooms(given), null);
    }

    /// <summary>
    /// Computes the lighting of rooms now, whatever the mode, each room once (<see cref="ILevelLighting.Relight"/> of the current level session), on the thread of the editor.
    /// </summary>
    /// <param name="rooms">The rooms.</param>
    public void RelightRooms(IEnumerable<Room> rooms)
    {
        Room[] given = [.. rooms];

        SynchronizationContext.Send(_ => Lighting.Relight(given), null);
    }

    // The configuration may have changed the quality of the light preview, which the lighting of the session follows (on the thread of the editor).
    private void FollowLightPreviewQuality()
        => SynchronizationContext.Send(_ => _lighting?.FollowPreviewQuality(), null);

    /// <summary>Gets the statistics of the level of the current session (<see cref="ILevelStatistics.Current"/>), or <see cref="LevelStatistics.Empty"/> before the first level.</summary>
    public LevelStatistics Stats
        => _statistics?.Current ?? LevelStatistics.Empty;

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

    private ILevelDocument Document
        => _document ?? throw new InvalidOperationException("The editor has no level yet.");

    private ISelectionService Selection
        => _selection ?? throw new InvalidOperationException("The editor has no level yet.");

    private IPickService Picks
        => _picks ?? throw new InvalidOperationException("The editor has no level yet.");

    private EditorUndoManager UndoHistory
        => _undo ?? throw new InvalidOperationException("The editor has no level yet.");

    private ILevelLighting Lighting
        => _lighting ?? throw new InvalidOperationException("The editor has no level yet.");

    /// <summary>Shows the user a message in a popup, which is no dialog, through <see cref="INotificationService"/>.</summary>
    /// <param name="message">The text, or an empty text to remove the message that is shown.</param>
    /// <param name="type">The kind of the message.</param>
    /// <param name="force">Whether the message is shown in the main window even when another window is active.</param>
    public void SendMessage(string message = "", PopupType type = PopupType.None, bool force = false)
        => _notifications.NotifyOrClear(message, type, force);

    private void RegisterServiceMessages()
    {
        _messenger.Register<Editor, LevelSessionChangedMessage>(this, static (editor, message) => editor.TakeSession(message.Current));

        _messenger.Register<Editor, LevelOpenedMessage>(this, static (editor, message) => editor.RaiseLevelOpenedEvents(message));

        _messenger.Register<Editor, UnsavedChangesChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new HasUnsavedChangesChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, LevelSettingsAppliedMessage>(this, static (editor, message) => editor.RaiseLevelSettingsAppliedEvents(message));

        _messenger.Register<Editor, LevelSettingsReplacedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new LevelSettingsReplacedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, LevelFileReloadedMessage>(this, static (editor, message) => editor.RaiseLevelFileReloadedEvent(message.Kind));

        RegisterChangeMessages();

        _messenger.Register<Editor, RoomSelectionChangedMessage>(this, static (editor, message) => editor.RaiseRoomSelectionEvent(message.Previous, message.Current));

        _messenger.Register<Editor, ObjectSelectionChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new SelectedObjectChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SectorSelectionChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new SelectedSectorsChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SectorHighlightChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new HighlightedSectorChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SelectedTextureChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new SelectedTexturesChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, ChosenItemsChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new ChosenItemsChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, BookmarkChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new BookmarkedObjectChanged { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, ModeChangedMessage>(this, static (editor, message) => editor.RaiseModeEvent(message.Previous, message.Current));

        _messenger.Register<Editor, ToolChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new ToolChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, ActionChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new ActionChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, HighlightedSplitChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new HighlightedSplitChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SelectionHiddenChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new HideSelectionEvent { HideSelection = message.Current }));

        _messenger.Register<Editor, CameraResetMessage>(this, static (editor, message) => editor.RaiseEvent(new ResetCameraEvent { NewCamera = message.NewCamera, Room = message.Room }));

        _messenger.Register<Editor, SectorColoringChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new SectorColoringManager.ChangeSectorColoringInfoEvent()));

        _messenger.Register<Editor, ShellActivatedMessage>(this, static (editor, _) => editor.RaiseEvent(new EditorFocusedEvent()));

        _messenger.Register<Editor, NotificationPostedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new MessageEvent { Message = message.Text, Type = message.Type, ForceInMainWindow = message.ShowWhileInactive }));

        _messenger.Register<Editor, NotificationsClearedMessage>(this, static (editor, _)
            => editor.RaiseEvent(new MessageEvent { Message = string.Empty, Type = PopupType.None }));

        _messenger.Register<Editor, UndoStackChangedMessage>(this, static (editor, message) => editor.RaiseUndoStackEvent(message));

        _messenger.Register<Editor, RoomsRelitMessage>(this, static (editor, message) => editor.RaiseRoomsRelitEvents(message.Rooms));

        _messenger.Register<Editor, LevelStatisticsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new StatisticsChangedEvent()));

        _messenger.Register<Editor, AutoSaveCompletedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new AutosaveEvent { Exception = message.Error, FileName = message.FileName, Time = message.Time }));

        // A host that already has a session (one that another editor opened for the same level) sends no message for this editor, so the editor takes the services of that
        // session now.
        if (_sessions.Current is { } session)
            TakeSession(session);
    }

    // The changes of the level that the level document announces, raised as their legacy events. The services of the session heard each of them on its channel before.
    private void RegisterChangeMessages()
    {
        _messenger.Register<Editor, RoomGeometryChangedMessage>(this, static (editor, message) => editor.RaiseEvent(new RoomGeometryChangedEvent { Room = message.Room }));
        _messenger.Register<Editor, RoomTextureChangedMessage>(this, static (editor, message) => editor.RaiseEvent(new RoomTextureChangedEvent { Room = message.Room }));
        _messenger.Register<Editor, RoomPositionChangedMessage>(this, static (editor, message) => editor.RaiseEvent(new RoomPositionChangedEvent { Room = message.Room }));
        _messenger.Register<Editor, RoomPropertiesChangedMessage>(this, static (editor, message) => editor.RaiseEvent(new RoomPropertiesChangedEvent { Room = message.Room }));

        _messenger.Register<Editor, RoomSectorPropertiesChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new RoomSectorPropertiesChangedEvent { Room = message.Room }));

        _messenger.Register<Editor, RoomListChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new RoomListChangedEvent()));

        _messenger.Register<Editor, ObjectChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new ObjectChangedEvent { Room = message.Room, Object = message.Object, ChangeType = message.ChangeType }));

        _messenger.Register<Editor, LoadedWadsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new LoadedWadsChangedEvent()));
        _messenger.Register<Editor, LoadedSoundCatalogsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new LoadedSoundsCatalogsChangedEvent()));

        _messenger.Register<Editor, LoadedTexturesChangedMessage>(this, static (editor, message)
            => editor.RaiseEvent(new LoadedTexturesChangedEvent { NewToSelect = message.TextureToSelect }));

        _messenger.Register<Editor, LoadedImportedGeometriesChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new LoadedImportedGeometriesChangedEvent()));
        _messenger.Register<Editor, LoadedScriptsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new LoadedScriptsChangedEvent()));
        _messenger.Register<Editor, AnimatedTexturesChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new AnimatedTexturesChangedEvent()));
        _messenger.Register<Editor, EventSetsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new EventSetsChangedEvent()));
        _messenger.Register<Editor, MergedStaticsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new MergedStaticsChangedEvent()));
        _messenger.Register<Editor, TextureSoundsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new TextureSoundsChangedEvent()));
        _messenger.Register<Editor, BumpmapsChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new BumpmapsChangedEvent()));
        _messenger.Register<Editor, GameVersionChangedMessage>(this, static (editor, _) => editor.RaiseEvent(new GameVersionChangedEvent()));
    }

    // Binds the forwarders to the services of the session, and raises the legacy events of the object and the picks that differ from those of the previous session, and then the
    // one of the undo history of the new session, as the editor did when it reset them for a new level. The level and the rooms are announced when the level was opened, after the
    // previous session ended. The repair of the selection starts to follow the changes of the new level, and the watcher of the level files starts to watch its files. The undo
    // history announces what it restored through the change notices of the editor, which the editor binds to the session before the history is made.
    private void TakeSession(LevelSession session)
    {
        ISelectionService? previousSelection = _selection;
        IPickService? previousPicks = _picks;
        var selection = session.Services.GetRequiredService<ISelectionService>();
        var picks = session.Services.GetRequiredService<IPickService>();

        session.Services.GetRequiredService<EditorChangesSlot>().Bind(this);

        _ = session.Services.GetRequiredService<SelectionRepair>();
        _document = session.Services.GetRequiredService<ILevelDocument>();
        _files = session.Services.GetRequiredService<LevelFileWatcher>();
        _selection = selection;
        _picks = picks;
        _undo = session.Services.GetRequiredService<EditorUndoManager>();
        _statistics = session.Services.GetRequiredService<ILevelStatistics>();
        _lighting = session.Services.GetRequiredService<ILevelLighting>();

        if (previousSelection is not null && !ReferenceEquals(previousSelection.Object, selection.Object))
            RaiseEvent(new SelectedObjectChangedEvent { Previous = previousSelection.Object, Current = selection.Object });

        if (previousPicks is null)
            return;

        if (!previousPicks.ChosenItems.SequenceEqual(picks.ChosenItems))
            RaiseEvent(new ChosenItemsChangedEvent { Previous = previousPicks.ChosenItems, Current = picks.ChosenItems });

        if (previousPicks.Texture != picks.Texture)
            RaiseEvent(new SelectedTexturesChangedEvent { Previous = previousPicks.Texture, Current = picks.Texture });

        if (!ReferenceEquals(previousPicks.Bookmark, picks.Bookmark))
            RaiseEvent(new BookmarkedObjectChanged { Previous = previousPicks.Bookmark, Current = picks.Bookmark });

        // The history of the new level is empty, as the clear of the history of the old level left it.
        RaiseUndoStackEvent(_undo.CreateStackMessage());
    }

    // Raises the legacy events of a new level in their order: the level (raised at once, not through the synchronization context), the selected room, the room list, the camera
    // that frames the new room, the resource lists and the file name. Views rebuild their room lists on the event of the level, before they hear of the selected room. The room
    // list and the resource lists are announced as changes through the document of the new level, which the opener marks as saved after them.
    private void RaiseLevelOpenedEvents(LevelOpenedMessage message)
    {
        _events.Raise(new LevelChangedEvent { Previous = message.PreviousLevel, Current = message.Session.Level });
        RaiseRoomSelectionEvent(message.PreviousRooms, SelectedRooms);
        RoomListChange();
        ResetCamera(true);
        LoadedWadsChange(false);
        LoadedSoundsCatalogsChange(false);
        LoadedTexturesChange(null, false);
        LoadedImportedGeometriesChange(false);
        LevelFileNameChange();
    }

    // Announces what an apply of level settings changed, in its order: the objects that the apply changed, then the resource lists, the animated textures, the merged statics
    // (through the level document, as changes of the level), the file name and the game version. A change of the light quality relights the rooms when the light preview is
    // of high quality.
    private void RaiseLevelSettingsAppliedEvents(LevelSettingsAppliedMessage message)
    {
        LevelSettingsChanges changes = message.Changes;

        foreach (ObjectInstance instance in message.ChangedObjects)
            ObjectChange(instance, ObjectChangeType.Change);

        if (changes.ImportedGeometries)
            LoadedImportedGeometriesChange(false);

        if (changes.Textures)
            LoadedTexturesChange(null, false);

        if (changes.Wads)
            LoadedWadsChange(false);

        if (changes.SoundCatalogs)
            LoadedSoundsCatalogsChange(false);

        if (changes.AnimatedTextures)
            AnimatedTexturesChange();

        if (changes.MergedStatics)
            MergedStaticsChange();

        if (changes.LevelFile)
            LevelFileNameChange();

        if (changes.GameVersion)
            GameVersionChange();

        if (changes.LightQuality && Settings.Get(ViewportSettings.HighQualityLightPreview) && Level is { } level)
            UpdateRoomsLighting(level.ExistingRooms);
    }

    // Announces the change of the list of a reloaded file of the level. A reload of imported geometry also makes the watcher follow the files of the level again, as its textures
    // may differ.
    private void RaiseLevelFileReloadedEvent(LevelFileKind kind)
    {
        switch (kind)
        {
            case LevelFileKind.Texture:
                LoadedTexturesChange(null, false);
                break;
            case LevelFileKind.Wad:
                LoadedWadsChange(false);
                break;
            case LevelFileKind.SoundCatalog:
                LoadedSoundsCatalogsChange(false);
                break;
            case LevelFileKind.ImportedGeometry:
                LoadedImportedGeometriesChange(true);
                break;
        }
    }

    // The legacy events that services hear as messages, sent before the hub delivers the event, so those services follow before the subscribers of the event hear it: applied
    // settings (the mode service selects the tool that they keep, the statistics count again, as the statistics bar may have been turned on) and a compile (the statistics take
    // what it made). These messages are never raised as legacy events, so nothing comes back as an echo.
    private void SendMessageOf(IEditorEvent eventObj)
    {
        switch (eventObj)
        {
            case ConfigurationChangedEvent configuration:
                _messenger.SendThroughSession(
                    new SettingsAppliedMessage(configuration.UpdateKeyboardShortcuts, configuration.UpdateLayout, configuration.UpdateToolbarLayout),
                    _sessions.Current);

                break;

            case LevelCompilationCompletedEvent compiled:
                _messenger.SendThroughSession(
                    new LevelCompiledMessage(new CompiledLevelCounts(compiled.BoxCount, compiled.OverlapCount, compiled.TextureCount)),
                    _sessions.Current);

                break;
        }
    }

    private void RaiseUndoStackEvent(UndoStackChangedMessage stack)
    {
        RaiseEvent(new UndoStackChangedEvent
        {
            UndoPossible = stack.UndoPossible,
            RedoPossible = stack.RedoPossible,
            UndoReversible = stack.UndoReversible,
            RedoReversible = stack.RedoReversible
        });
    }

    // Raises the legacy event of a change of the selected rooms: SelectedRoomChangedEvent when the selected room changed, else SelectedRoomsChangedEvent.
    private void RaiseRoomSelectionEvent(IReadOnlyList<Room>? previous, IReadOnlyList<Room> current)
    {
        IReadOnlyList<Room>? legacyPrevious = previous is { Count: > 0 } ? previous : null;

        if (legacyPrevious is null || legacyPrevious[0] != current[0])
            RaiseEvent(new SelectedRoomChangedEvent(legacyPrevious, current));
        else
            RaiseEvent(new SelectedRoomsChangedEvent { Previous = legacyPrevious, Current = current });
    }

    // Raises the legacy event of a switch of the mode. A switch to the lighting mode first relights the rooms whose lighting waits for it (the lighting of the session announces
    // them, and their legacy events are raised then), as the views that hear the switch draw the light.
    private void RaiseModeEvent(EditorMode previous, EditorMode current)
    {
        if (current == EditorMode.Lighting)
            _lighting?.RelightPending();

        RaiseEvent(new ModeChangedEvent { Previous = previous, Current = current });
    }

    // Raises the legacy event of a change of the lighting for each room that the lighting of the session lit, in its order.
    private void RaiseRoomsRelitEvents(IReadOnlyList<Room> rooms)
    {
        foreach (Room room in rooms)
            RaiseEvent(new RoomLightingChangedEvent { Room = room });
    }
}
