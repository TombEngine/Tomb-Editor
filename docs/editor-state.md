# Moving state out of Editor.cs - design

Scope: `TombEditor/Editor.cs`, the god object reached through `Editor.Instance` (1,775 lines when this was written; now
about 530, most of them the classes of its events, and 500 lines of forwarders in `Editor.Forwarding.cs`). Paths are relative to
the repository root; line numbers are from when this was written. Counts are non-test `.cs` files (not `Tests/`, not
`.claude/`), matched as `editor.X`, `_editor.X`, `Editor.Instance.X` or `_editor.Current.X`, so they are rough.
Status: the level session (section 4, `TombEditor.Core/Sessions`), the selection (A and B, section 3,
`TombEditor.Core/Selection`), the other picks (C, `TombEditor.Core/Picks`), the notifications (G,
`TombEditor.Core/Notifications`, app-wide), the mode and tool (D, `TombEditor.Core/Modes`, app-wide), the view state and
camera requests (E, `TombEditor.Core/Viewport`, app-wide), the shell requests (F, `TombEditor.Core/Shell`, app-wide),
the undo history (I, a service of the level session, its message in `TombEditor.Core/Undo`), the level document (J part
1, `TombEditor.Core/Documents`: the opener of levels, the document of a session and the watcher of its files), the
change notices of the level (J part 2, messages that the document of a session announces, `TombEditor.Core/Documents`), the
statistics (L, a service of the level session, `TombEditor.Core/Statistics`), the autosave (L, app-wide,
`TombEditor/LevelAutoSave.cs`, its message and its backups in `TombEditor.Core/AutoSave`) and the lighting of the rooms
(K, a service of the level session, `TombEditor.Core/Lighting`) are built, all forwarded by
`TombEditor/Editor.Forwarding.cs`; the events (M) are the messages of these services, which every subscriber of the editor
hears by itself (`TombEditor/Events`, section 2); the settings (H) moved to `ISettings`. `Editor` is a forwarding wrapper that holds no
state of its own: its fields are the services that it was given, the services of the session that it took and the
subscribers of its events. What is left is in section 5, "What is left in Editor".
Consistent with the AGENTS.md rule in "Architecture and Composition" (no new
state, events or members on `Editor`, no new `Editor.Instance`; a change that reworks a slice moves it).

## 0. What already exists (build on it)

- Narrow interfaces that `Editor` implements (Editor.cs:69) in `TombEditor/Services/`: `ILevelContext`, `ISelection`,
  `IEditorMode` (fly mode and camera requests as the key gate reads them, forwarded to `IViewportService` and
  `ICameraRequests`; the mode, tool and action left it for `IModeService`), `IUndoService` (the history of the current
  session). `ILevelDocument` left for `TombEditor.Core/Documents`, where it is the level document of a session (the undo
  history takes it for the apply of level settings and announces on it what a step changed, with the methods of
  `LevelDocumentNotices`, and pauses the 3D view through `IShellCommands`). `IShellCommands` left for `TombEditor.Core/Shell`, where the main window implements it.
  They are views of the god object, live in the WPF project and mix slices (`ISelection.SelectRoomsAndResetCamera` is a
  camera request). They are the facade during the move, not the target.
- Composition root: `AddTombEditor` (TombEditor/Composition/TombEditorServiceCollectionExtensions.cs), one
  `AddTombEditor<Slice>` extension per slice in that folder (command host, command groups, surfaces, command palette,
  key bindings, agent bridge, dialog services), as the Scripting Studio composes its slices. Program.cs builds it before
  the single-instance check, with `ValidateOnBuild` and `ValidateScopes` in a Debug build; `new Editor(...)` comes later,
  and at exit the program disposes the editor, then the root (`ServiceProviderExit.DisposeAtExit` of TombLib.Workbench,
  which TombIDE uses too). `EditorAccessor` hands services the editor lazily; the root's remarks say the editor is
  deliberately not registered.
- Ratchets: `Tests/TombEditor.Core.Tests/Architecture/AmbientAccessRatchetTests.cs` counts, per top folder, the uses of
  `Editor.Instance`, the mentions of `EditorAccessor`, the uses of the service locator, the services that are looked up in
  a container outside of `Composition` and the mutable static members of TombEditor and TombEditor.Core. A count must
  equal its ceiling: a change that adds one fails, and a change that
  removes some lowers the ceiling in the same commit (the failure names the new value). Two more rows count the bridge of
  section 3: the services that are asked of the editor (`Editor.Service<T>()`) and the registrations of classes that still take
  the editor (`EditorSlot`). `SessionServiceAccessTests` beside it keeps any type from showing more than two services of a session.
- Command groups (SectorServices, RoomServices, NavigationServices, LevelFileServices, ...) take `EditorAccessor` and
  read `_editor.Current.X` per call (SectorServices.cs:38-55). The classes of the areas (`Rooms/`, `Objects/`, ...) are services of
  the level session that still take the `Editor` by constructor ([god-files.md](god-files.md); section 3, "The way from the
  editor to the services").
- `TombEditor.Core` (net10.0, no WPF) holds `SectorSelection`, `EditorTool`, `EditorMode` (EditorState.cs) and is
  covered by `Tests/TombEditor.Core.Tests` (net10.0, runs on Linux).
- TombIDE: one app-wide `StrongReferenceMessenger` (`AddTombIdeMessenger`, TombIDE/TombIDE/Hosting/
  TombIdeServiceCollectionExtensions.cs:164-169); messages are sealed records that carry the session
  (`SessionChangedMessage(ProjectSession Session)`); `ProjectSession` (TombIDE.Core/Sessions/ProjectSession.cs) is
  IAsyncDisposable and "nothing keeps a pointer to the current project"; `ProjectSessionViewModelFactory` builds a view
  model per session that unregisters from the messenger on dispose (ProjectSessionViewModel.cs:533);
  `SessionStudioFactory` makes a container per session and disposes it (SessionStudioFactory.cs:35-66).

## 1. Inventory of Editor.cs, by slice

| Slice | What (Editor.cs lines) | Users (occ / files) |
|---|---|---|
| A. Sector selection | `SelectedSectors` 384-400, `HighlightedSectors` 402-419, `LastSelection` 256 (set also by Panel3DMouseDown.cs:292, read by GeometryInteractiveCommands.cs) | 132/22 (Command.cs 25, Panel3DMouseUp 22, the static methods of the time 19, Panel3DMouseMove 14, Panel3DMouseDown 13, StatusBarViewModel 7); highlight 19/5, all Panel3D |
| B. Room/object selection | `SelectedRooms` 264-311 (validates, previous-room index, writes `Level.Settings.LastSelectedRoom`, resets sectors), `SelectedRoom` 318, `PreviousRoom` 335, `SelectedObject` 354-382 (validates against Level), `SelectRoom/SelectRooms/SelectRoomsAndResetCamera/ShowObject` 1010-1088; moved: `ISelectionService` (rooms, object and the sectors of A in one state, the room selected before by its place in the level, and the write of `LastSelectedRoom` on each change of the rooms and when the session starts), Editor forwards; the selection refuses an object of another level | SelectedRoom 201/40, SelectedRooms 50/16, SelectedObject 237/36 |
| C. Other picks | `SelectedTexture` 421, `ChosenItems` 171, `BookmarkedObject` 462, `LastUsedPaletteColor` 862; moved: `IPickService`, which reads a bookmark that left the level as none; Editor forwards | 53/10, 21/8, 7/3, 23/6 |
| D. Mode, tool, action | `Mode` 208, `Tool` 227 + last tool per mode 245-247, `Action` 149, `ObjectBrushSettingsChange` 251, `HighlightedSplit` 1753 (not level state: it outlives a level); moved: `IModeService` (app-wide: mode, tool, action, split; the reactions of a mode switch and a tool change run in it before its message), Editor forwards; the relight of a switch to the lighting mode is K, the opener of levels ends the action before the session changes; `ObjectBrushSettingsChange` stays (a notice of settings, not state) | Mode 50/14, Tool 182/27, Action 19/8 |
| E. View and camera | `ResetCamera`, `MoveCameraToSector`, fly mode, camera preview, `SelectedFlybySequence`, `GetViewportCamera` (set by Panel3D.cs:178), hidden selection, `SelectTextureAndCenterView`, `SectorColoringManager` 981 (783-897); moved: `IViewportService` (app-wide: fly mode, camera preview, hidden selection, one message each), `ICameraRequests` (reset, move to sector, fly mode, preview; the 3D view attaches itself to `CameraRequests` and answers its camera; a reset and a preview are announced, `CameraResetMessage` and `CameraPreviewToggledMessage`, wherever they were asked for; a focus of the camera and a frame of the preview are requests too), `ISectorColoring` (app-wide, no level data; `SectorColoringManager` implements it over a UI timer), the flyby sequence is `IPickService.FlybySequence` (session), `SelectTextureAndCenterView` is `IShellCommands.ShowTexture`; Editor forwards, a flight that is asked for through the editor also raises its legacy event | CameraPreviewMode 30/13, FlyMode 13/6 |
| F. Shell requests | `Quit`, `Focus`, `ToggleToolWindow`, `SwitchLayout`, `ActivateDefaultControl`, `RequestCommandPalette`, Suspend/ResumeRendering (911-962, 1616); moved: `IShellCommands` (app-wide; the main window implements it and attaches itself to `ShellCommands`), `Focus` became `ShellActivatedMessage` (`EditorFocusedEvent`); the pause of the 3D view is announced before the window acts (`RenderingSuspendedMessage`, `RenderingResumedMessage`), wherever it was asked for; Editor forwards and raises the legacy events of the other requests before the window acts, as the window was the last subscriber | few each |
| G. Notifications | `SendMessage` -> `MessageEvent` 898-908; moved: `INotificationService` (`Notify`, `Clear`) sends `NotificationPostedMessage` / `NotificationsClearedMessage`, Editor forwards (`MessageEvent`) | 92/29 |
| H. Configuration | `Configuration` 440-460, `ConfigurationChange` 983, config file watcher 1224-1254; moved: every reader takes `ISettings` (`Editor.Settings` forwards for the legacy callers), the configuration object, its forwarder, sync and bridge are deleted, the settings file watcher is `SettingsFileWatcher`, undo depth is followed by `EditorUndoManager`, autosave is `LevelAutoSave`, the last tool per mode is `LastToolPerMode`; `ConfigurationChange` and `ConfigurationChangedEvent` stay as the legacy notice of a change, and the level-settings watcher stays in Editor with J | 317/76 |
| I. Undo | `UndoManager` 965 (`new EditorUndoManager(this, ...)` in the ctor), `UndoStackChanged` 974, `UpdateLevelSettingsWithUndo` 1161, `BeginResourceChange` 1204; moved: `EditorUndoManager` is a service of the level session (`AddTombEditorUndo`), made by the scope with the session, the selection, the mode service, the settings, the notifications, the messenger, the level document (`ILevelDocument`, on which the steps also announce what they changed) and the requests to the main window; it sends `UndoStackChangedMessage` (Core, `UndoStackChangedEvent`); `UpdateLevelSettingsWithUndo`, `BeginResourceChange` and `EnsureNoResourceChangePending` moved into it and the blocks are `UndoBlocks` (Core); Editor forwards | 125/26 |
| J. Level document, change notices | `Level` 92-133, `HasUnsavedChanges` 497, `UpdateLevelSettings` 1091, `Loaded*Change`, `Room*Change`, `ObjectChange` 509-770, level settings watcher, `IncrementReference`/`ShouldRelight` 1768-1773; moved: `ILevelOpener` (app-wide: every replace of the level; it ends the action, opens the session, sends `LevelOpenedMessage`, announces the selected room, the list of rooms, the camera, the lists of resources and the file name in that order, then marks the level saved), `ILevelDocument` (session: the unsaved flag, `UpdateLevelSettings`, which announces what changed with the notices in a fixed order, the step height), `LevelFileWatcher` (session, TombEditor: the watcher of the level files, which follows the setting and announces a reload), Editor forwards; `ShouldRelight` forwards to the mode service; the change notices are messages (`RoomGeometryChangedMessage`, `ObjectChangedMessage`, `LoadedWadsChangedMessage` and the others, one per notice, with what it carries) that the document announces (`ILevelDocument.Announce`, which takes only these records, the implementers of `ILevelChange`: it marks the level, then sends the message on the channel of the session, `LevelSessionChannel`, then to every recipient), the `*Change` members forward to `LevelDocumentNotices`, extension methods of the document with the null checks and the split of a group into its objects, and the document announces on the UI thread; the marker interfaces are gone, the statistics, the watcher of the level files and the repair of the selection (`SelectionRepair`, M) hear the messages on the channel of the session | Level 425/83, ObjectChange 72/21, RoomSectorPropertiesChange 38/8 |
| K. Lighting | `UpdateRoomLighting`, `UpdateRoomsLighting`, `RelightRooms` 640-700, the relight of a change of the light preview quality (`ConfigurationChange`) and of a switch to the lighting mode; moved: `ILevelLighting` (`LevelLightingService`, a service of the level session: a change is lit at once in the lighting mode and marked as outdated otherwise, a relight lights whatever the mode, what waits for the lighting mode is lit when the service hears the mode on the channel of its session, before the views do, `FollowPreviewQuality` updates every room when the preview quality differs from the one the rooms were lit at, which starts as the setting when the session starts, and the announcer of applied settings (`ISettingsAnnouncer`) calls it after everybody heard the settings; it sends `RoomsRelitMessage` with the rooms it lit, which a subscriber hears as one `RoomLightingChangedEvent` per room, in order); the undo history takes it by constructor; Editor forwards (marshalled to its thread, as before) | 16/5 through the editor (the static methods of the time 6, LightServices 6) |
| L. Background work | statistics 1449-1600 (a Task reading `SelectedRoom` off the UI thread), autosave 1619-1700; moved: `ILevelStatistics` (`LevelStatisticsService`, a service of the level session: the objects of the rooms and the geometry of the selected room are counted on the UI thread, which is the one that changes them, the merged and imported meshes of that room on the pool (`RoomGeometryStatistics`), and `LevelStatisticsChangedMessage` is sent on the UI thread; it counts when its session starts, when the selected rooms change and on the change messages of J, which it hears on the channel of its session; it counts on `SettingsAppliedMessage`, which it hears on that channel too, and `CompilationCompleted` hands it a compile, which it announces with `LevelCompiledMessage` on the UI thread after it took the counts), the object counts are `ObjectCounts` (TombLib.Data, `LevelData/Analysis/Statistics`), `Editor.Stats` forwards; `LevelAutoSave` is app-wide (registered by `AddTombEditorAutoSave`, started by the program: it follows its two settings through `ISettings.Subscribe`, starts its timer on `UnsavedChangesChangedMessage` and reads the unsaved flag from the document of the current session), its backups are `AutoSaveBackups` (Core) and `AutoSaveCompletedMessage` is the `AutosaveEvent` | Stats 1/1 (the statistics bar) |
| M. Event hub | `EditorEventRaised` 72, `RaiseEvent` 75-78, the internal handler `Editor_EditorEventRaised`; 64 nested event classes + SectorColoringManager.cs:16; gone: each subscriber of `EditorEventRaised` is a recipient of its own on the messenger (`EditorEventSubscriptions`, TombEditor/Events), which hears the messages of the services as the events that they were (`EditorEventTranslations`; `IEditorEvent` moved to TombEditor.Core, the event classes stay nested in Editor as the payloads), and `RaiseEvent` sends the few events that no service announces to these subscribers; the reactions of the internal handler moved: the repair of the room selection with its camera reset and the deselection and unbookmarking of a removed object to `SelectionRepair` (session, on the channel), the restore of the tool on a change of the configuration to the mode service and the counts after a compile and a change of the configuration to the statistics, which hear `SettingsAppliedMessage` and `LevelCompiledMessage` first, on the channel of the session; the debug log of deep chains is in `EditorEventSubscriptions` | 82/40 (about 41 subscriber files); RaiseEvent from outside 14/7 |
| N. Singleton | `Editor.Instance` 1746, set in the ctor | 96/65 (incl. Tools/ViewRender 6, EditorAccessor 3) |

No clipboard state lives in Editor (ClipboardHelper.cs, *ClipboardData.cs, Commands/ClipboardQuery.cs). What the editor copies implements
`IClipboardData` and travels as bytes: .NET has no binary serializer for other types any more, so an object put on the
clipboard as itself cannot be pasted.

Cross-slice couplings (the hard part of each move):
- `Level` setter (92-133) resets B, C, `Action`, texture, clears I, raises a dozen J events, resets the camera; it
  raises `LevelChangedEvent` with `EditorEventRaised?.Invoke` directly, not through `RaiseEvent` (117). Callers that
  replace the level: LevelFileServices.cs:117 (new) and :141 (open), the import of a .prj (now `LevelFileDialogs`),
  BatchBuild/EditorLevelBuilder.cs:60, and the Editor ctor.
- `SelectedRooms` resets A after raising its own event (306-307) and writes J (310). `SelectedSectors` sets
  `LastSelection` even for an equal value (388). `SelectRoom` reads H and calls E (1010-1018).
- `Editor_EditorEventRaised` (subscribed first, so it runs before views): H changed -> save/watch config, autosave,
  level-settings watcher, coloring, undo depth, restore tool (1259-1299); many events -> statistics (1301-1336);
  mode changed -> clear message, discard A (`UI_DiscardSelectionOnModeSwitch`), restore tool, relight (1339-1360);
  tool changed -> store into H (1362-1381); mode/tool -> clear highlight (1384); room list -> repair B (1388-1403);
  `IEditorEventCausesUnsavedChanges` -> unsaved flag, autosave (1406); object removed -> deselect (1413-1432),
  bookmark reset (1440).
- Undo restores selection: Undo/RoomStructureUndoInstance.cs:56-57, 226-231; ObjectsDeletionUndoInstance.cs:107-119.

## 2. Change notifications

Before the messages, `RaiseEvent` did `SynchronizationContext.Send(... EditorEventRaised?.Invoke(e))`: synchronous, on the UI
thread (background callers such as statistics and autosave blocked until it ran), in subscription order, internal
handler first. Every subscriber got every event and switched by type (Panel3D.cs:238-310). Marker interfaces carried
meaning (`IEditorEventCausesUnsavedChanges`, `IEditorRoomChangedEvent`; the change messages of J replaced them;
`IEditorCameraEvent` is left).
`CommandStateRelay` batches per dispatcher turn because a drag raises many events.

Recommendation: one suite mechanism, the `IMessenger`, for notifications only. State is owned by injected services
(reads and edits go through the service, never the bus); every change is announced as a typed message on one
app-wide `StrongReferenceMessenger` registered as TombIDE does (`AddTombEditorMessenger`, TryAddSingleton). It gives
the suite one mechanism and keeps nested chains readable. `CommunityToolkit.Mvvm` has no WPF dependency, so
`TombEditor.Core` stays testable on Linux.

Rules that keep the bus healthy:
1. Notifications only: past-tense sealed records of values (`SectorSelectionChangedMessage(Previous, Current)`). No
   commands or queries: a query is a service method, a command is a command group. (TombIDE's `BuildRunningRequest`
   is a request message; do not copy it.)
2. The owning service commits its state, then sends. A recipient that needs the latest value reads the service;
   `Current` may be stale after a nested change.
3. Send on the UI thread only. State services are UI-thread-affine (debug check); background producers marshal first.
4. No order among recipients is promised. No recipient may depend on another having run: invariants that today rely
   on the internal handler running first (room change clears sectors, removed object deselected, unsaved flag) move
   into the owning service or one explicit coordinator method before the slice moves.
5. Re-entrancy: a recipient may change state through a service (nested, synchronous, as today); setters keep their
   equality check so chains converge; the subscribers of the editor count the depth and log deep chains.
6. Lifetime: the strong messenger keeps recipients alive. Register in the constructor, `UnregisterAll(this)` in
   `Dispose`; scoped services get `Dispose` from their scope (section 4). Nobody uses `Messenger.Default`.
7. Dispatch is by exact type, not interface: do not recreate the marker interfaces; "unsaved" becomes an explicit
   call on the document service.
   A change of the level of a session is announced by its document (`ILevelDocument.Announce`), which marks the level
   and then sends the message twice: on the channel of the session (`LevelSessionChannel`, the session id as the token
   of the messenger), where the services of the session that follow the level register, and then to every recipient.
   So the state of the session has followed a change before any view hears of it, without an order among the
   recipients of one send, and the services of another session never hear it. The other messages that a service of the
   session hears (the selected rooms, the mode, applied settings, a compile) go the same way (`SendThroughSession`).
   **A service of a session registers only on the channel of its session (`RegisterInSession`), never plainly.** The
   messenger gives the place of a recipient that left to the next one that registers, so a plain registration that ends
   with its level would leave a place before the views, and the next tool that opens would hear a change before them.
   `SessionServiceRegistrationTests` checks the rule for every service of a session.
8. High-frequency messages (hover highlight, camera frames) are separate types.
9. Tests use a real `StrongReferenceMessenger` and a recording recipient; assert one message per real change and
   none for an equal value.

Against it, plainly: no delivery order (rule 4), no polymorphic dispatch (rule 7), leaks when a recipient forgets to
unregister (rule 6), and listeners are found by searching `IRecipient<X>`. None is a blocker; rules 4 and 6 need
review on every slice. Typed C# events per service would give order, but two mechanisms are worse than one.

The subscribers of the editor and the recipients of the messages, side by side:
- `Editor.EditorEventRaised` keeps no list of its own that the editor calls. Each `+=` makes a recipient on the
  messenger, which hears the messages of all services and hands them to its handler as the old events; a change makes one
  event object, which all of them get. So a subscriber has its place among all recipients, by the time at which it
  subscribed, and a view that registers for the messages where its `+=` stood keeps that place.
- What one change announces in several steps (a new level, applied level settings, a reloaded file) is sent by the
  service that makes the change, one message for each step. Otherwise one view would hear all steps before the next view hears the
  first one.
- A handler that changes state while it hears sends a nested message, which everybody hears before the first one goes on.
  `ViewReactionTests` holds what the views of the window rely on.
- An exception of a handler goes to the dispatcher, as before, so the sender goes on.
- `RaiseEvent` is left for the events that no service announces: the start of the program, the flight of the camera and
  the requests to the main window.
- Messages are sent on the UI thread. What works in the background passes them on first: the notifications, the level document, the
  announcer of the settings and the statistics go to the UI thread through the `IUiDispatcher` of the container, when it has one
  (`UiThreadExtensions`). The sender waits until all heard.
- Forwarding members are the sanctioned exception to "do not add members to Editor"; each is deleted with its last
  caller.

## 3. Target pattern, worked for the selection slice

Project: `TombEditor.Core/Selection/` (namespace `TombEditor.Selection`), beside `SectorSelection` (and later
`SectorRegion` in TombLib, docs/selection-mask.md 2.1). No WPF, no Editor.

```
public sealed record RoomSelectionChangedMessage(IReadOnlyList<Room> Previous, IReadOnlyList<Room> Current);
public sealed record ObjectSelectionChangedMessage(ObjectInstance? Previous, ObjectInstance? Current);
public sealed record SectorSelectionChangedMessage(SectorSelection Previous, SectorSelection Current);
public sealed record SectorHighlightChangedMessage(SectorSelection Previous, SectorSelection Current);

public interface ISelectionService
{
    IReadOnlyList<Room> Rooms { get; }       // the selected room first; starts with the level's start room
    Room? Room { get; }
    ObjectInstance? Object { get; }          // a group for several objects
    IReadOnlyList<ObjectInstance> Objects { get; } // Object, then the objects selected with it that no group can hold
    SectorSelection Sectors { get; }         // immutable value; gains Region with the mask work
    SectorSelection HighlightedSectors { get; }
    LastSelectionType LastKind { get; }      // was Editor.LastSelection
    void SelectRooms(IReadOnlyList<Room> rooms);   // another list also clears the sectors, in the same step
    void SelectStartRoom();                  // the level's LastSelectedRoom, else its first room
    void SelectObject(ObjectInstance? instance);   // a spatial object becomes LastKind even if equal (parity)
    void SelectObjects(IReadOnlyList<ObjectInstance> instances); // the selection of several rows of the object list
    void Forget(ObjectInstance removed);     // a removed object leaves the selection (and a member its group)
    void NoteObjectSelected();               // a spatial object picked without selecting it
    void SelectSectors(SectorSelection selection); // LastKind = Sector when not None, even if equal (parity)
    void ClearSectors();
    void HighlightSectors(SectorSelection highlight);
}
public sealed class SelectionService(IMessenger messenger, LevelSession session) : ISelectionService, IDisposable { ... }
```

State shape: immutable values in one mutable cell, one message per change. Preferred over a mutable model with
property notifications: `SectorSelection` is already a value, the region will be immutable, undo captures a value
(RoomStructureUndoInstance.cs:56), off-thread readers (agent queries) read one reference atomically,
equality gives "no change, no message", tests compare values. The cell is one state record (rooms, object, sectors,
highlight, last kind), so "room change clears sectors" is one atomic transition: the room message goes first, the
sector message after it, and a recipient of the room message already reads the sectors as cleared. The handlers of
the legacy room event that read the sectors (the status bar, the trigger list) show "none" at once instead of the old
room's area for one event; Panel3D's room handler disengages the tool and invalidates, which reads no sectors.

The service checks what it can without the level (a non-empty room list without nulls or doubles, an object inside a
room). It takes its `LevelSession` (the scope resolves it) only to start with the room that the level opens with, so
a session has a selected room from its first moment: views read `SelectedRoom` while `LevelChangedEvent` is raised.
Whether an object or a room belongs to the level stays in Editor's forwarders. The room selected before (by its place in
the level) and the write of `Level.Settings.LastSelectedRoom` are the service's; the level document does not hold them.

The other picks of a level (C: the texture to apply, the chosen items, the bookmark, the palette color last used) are
`IPickService` (TombEditor.Core/Picks), scoped the same way with one message per pick; the level check of the
bookmark stays in Editor's forwarder. `HighlightedSplit` is not level state and moved with D.

Registration: in a Core extension `AddLevelSessionServices` (section 4), `services.TryAddScoped<ISelectionService,
SelectionService>()` and `TryAddScoped<IPickService, PickService>()`; `AddTombEditor` calls it. TryAdd lets a test
register its own first (the `IClipboardQuery` precedent in the same root).

Editor during the move: `SelectedSectors { get => Selection.Sectors; set => Selection.SelectSectors(value); }` where
`Selection` is the current session's service (section 4); the same for every member of A, B and C; the fields go.
The subscribers of the editor hear the messages as the legacy events. The reactions that the editor's internal handler had call the
services from where the state lives: the mode switch (`ClearSectors`) and the highlight reset run in the mode service,
the room list repair (`SelectStartRoom`) and a removed object (`Forget` on both services) in `SelectionRepair`. A new level needs no manual reset: when a session replaces another, the object and the picks that differ are
announced while the previous session still works (`SelectionHandover`, `PicksHandover`, before `LevelChangedEvent`, as
the resets did), and the opener announces the selected room right after `LevelOpenedMessage`, because views rebuild their room lists on
that message first.

Consumers:
- Session-scoped code (session view models, command cores resolved in the scope) takes `ISelectionService` by
  constructor.
- App-wide entry points (command groups, agent bridge commands, `CommandStateRelay`, Panel3D) resolve it from the
  current session at the entry point only (section 4). `NavigationServices.cs:58` becomes `SelectSectors(...)`;
  `GeometryInteractiveCommands`, `SectorSelectionArguments` and `InteractiveCommandStates` (190-197) read it.
- View models: views that do `new StatusBarViewModel(Editor.Instance)` (StatusBarView.xaml.cs:14) get the view model
  from a session view-model factory; the view model sees neither Editor nor the locator.
- Panel3D (Panel3D.cs:171-178) rebinds `_sectors` on session change; its MouseHandler partials (49 uses),
  `Panel3DLevel.cs:35-37` and `ToolHandler.cs` use it.
- The classes that change the level get what they change as a parameter; the interactive bodies read the selection
  through the Editor forward.
- Undo instances store the value at push time (already) and restore through the service.

The selection belongs to the level session, and a session has one user today. Keep it a service of its own that nothing
of the level depends on, so that a second user of the same level can get a selection of their own later.

Never add an `Editor.Instance.SomeService` accessor: that is a new path through the god object.

Tests: `Tests/TombEditor.Core.Tests/Selection/SelectionServiceTests.cs` and `Picks/PickServiceTests.cs` (Linux): one
message per change, none for an equal value; Previous/Current; `LastKind` set by an equal non-empty selection or an
equal spatial object; highlight does not send the selection message; a room change clears the sectors before its
message; a removed object leaves the selection; a handler that selects again ends at the last value.
`Tests/TombEditor.Tests/EditorForwardingTests.cs` (Windows): parity through Editor (setter changes the service and
raises the legacy event once; the order of the legacy events of a room change, a removal and a new level; mode switch
with the discard option clears the sectors).

### The way from the editor to the services

The classes that edit a level (`Rooms/`, `SectorEditing/`, `Triggers/`, `Lights/`, `Objects/`, `Texturing/`, `LevelResources/` and three of
`Commands/Objects/`) are services of the level session, registered in one file per area in `TombEditor/Composition`. A caller never makes one:

- A service of the session takes another one by constructor.
- Code that lives as long as the program takes `ICurrent<T>` (`TombEditor.Core/Sessions`), a handle that asks the open session at each
  use. It throws before the first level.
- Code that still holds the editor calls `editor.Service<T>()`. A view that outlives the level asks at each use and keeps no such
  class in a field (`SecondLevelTests`); work on a thread asks before the thread starts, because the services end with their level.

Most of these classes still take the editor by constructor. The container must not own the editor (it would dispose it with the first
level), so `AddScopedWithEditor` makes them with the editor from `EditorSlot`, which the editor binds when it takes a session. To
move a class, give it the services it uses by constructor and register it with `TryAddScoped`; no caller changes. `Service<T>()` and the
slot only lose uses (`AmbientAccessRatchetTests`) and are deleted together with the editor.

In tests, an editor that is made without services has a container of its own. `AddStateOf(editor)` shares its state with the container that
a test builds for the commands, so that both work on one session.

## 4. Level session

Tomb Editor will hold one level at a time, but an open level is treated as a session: created on new, open, import
and batch load, disposed completely on close or replace. This is hygiene: today the `Level` setter resets other
state by hand (92-133), and every cache or subscription it forgets survives into the next level.

Shape (borrowed from TombIDE): `LevelSession` (TombEditor.Core/Sessions/) owns one `IServiceScope` from
`IServiceScopeFactory`, the `Level`, an `Id`, and nothing else; services are resolved from its scope, it does not grow
typed properties (it must not become the next god object). `ILevelSessionHost` (app-wide singleton) holds `Current`
and `Open(Level)`, which replaces the current session. The caller loads the level first (a failed load never reaches
the host, so the old session stays). Replace order: build the new session, set `Current`, send
`LevelSessionChangedMessage(Previous, Current)` on the app messenger, make the services that follow the level from its
start (`AddStartedWithLevelSession<T>`), announce what differs from the previous session (`ILevelSessionHandover`; not
for the first level), then dispose the old scope.

| App-wide (root singletons) | Level session (scoped) |
|---|---|
| configuration and its watcher, themes, localization | the level, unsaved flag, level-settings file watcher (the level document) |
| command host, command catalog, key bindings, palette, the opener of levels | selection (A, B, C), flyby sequence pick, bookmark |
| agent bridge host, agent switch and guard | undo history (instances reference the level's rooms) |
| messenger, dialogs, message service | statistics, the lighting of the rooms (the preview quality they were lit at) |
| mode, tool, action and highlighted split (the tools persist through the settings) | render caches keyed by rooms/textures of the level |
| clipboard (copying between levels is a real workflow) | the "backed up" flag of the agent session backup, keyed by session Id (the backup service stays app-wide) |
| autosave timer (it saves `Current`) | |
| the state of the 3D view (fly mode, camera preview, hidden selection), the camera and shell requests, the sector coloring (no level data) | |

Rules:
- One app-wide messenger, as TombIDE. Scoped services register in their constructor and unregister in `Dispose`,
  which the scope guarantees; a disposed service sends nothing, so a late statistics or autosave callback from the old
  level is dropped at the source. Messages that matter across sessions carry the session (TombIDE does the same).
  A messenger per scope was considered: it kills stale recipients structurally, but app-wide views would need two
  messengers and a rebind of each; not worth it with one level at a time.
- No root singleton takes a scoped service by constructor (captive dependency). Build the provider with
  `ValidateScopes = true` in debug and tests.
- App-wide components resolve session services at their entry point only (one line per command run or per rebind on
  `LevelSessionChangedMessage`); everything below is constructor-injected. Long-lived views (Panel3D, dock panels)
  rebind on that message; their view models are made per session by a factory and disposed with it (TombIDE pattern).
- Editor during the move takes `EditorServices` by constructor (`ILevelSessionHost`, `IMessenger`,
  `INotificationService` and `IModeService`; Program.cs passes `EditorServices.From(provider)`, the existing
  `new Editor(sync, settings, level)` overloads build a small container (the Core registrations and the undo history of
  `AddTombEditorUndo`) over the given settings so fixtures do not change; a container that the editor takes needs the
  undo registrations too, which `AddTombEditor` makes). Such an editor holds its level and its mode in a container of
  its own: a test that pairs it with a container (`AddTombEditor(() => editor)`) and runs app-wide code that reads the
  session, the mode or posts notifications through that container must build the editor over the container's services
  instead, as the program does: register the editor's settings, build the container first, then
  `new Editor(sync, settings, level, EditorServices.From(provider))`, and dispose the editor before the container
  (`SurfaceRig` and `EditorForwardingTests` do this).
- A service of a session that needs its level takes `LevelSession` by constructor; the scope resolves it (the host
  fills the scope's slot before anything is resolved from it). The root resolves no session.
  The `Level` setter calls `Open(value)`, followed by its remaining legacy resets and events; `Level` and
  every moved member read `Current`. Each moved slice deletes its manual reset from the setter, because a new scope
  starts clean.
- Linux tests: `new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices()`, build with scope
  validation, `host.Open(Level.CreateSimpleLevel())`; assert a replace disposes the old scope's services, unregisters
  them, and that the old selection service no longer sends.

## 5. Order of slices, risks, checklist

0. Level session skeleton: `LevelSession`, `ILevelSessionHost`, `AddLevelSessionServices`, the messenger, Editor's
   `Level` forwarding to `Current`. Small, and it must come first or together with step 1: a selection service born
   as a root singleton would have to move into the scope later and migrate its consumers twice.
1. A, sector selection: unblocks the selection mask and half-sector cells; value-typed, few couplings; establishes the
   forwarding partial and the test pattern.
2. G, notifications (29 files): trivial, high fan-out; lets later services report without Editor. Can run beside 1.
3. B + C, room/object selection and other picks: moves "room change clears sectors" and "removed object deselected"
   inside the service (bus rule 4). Level-dependent validation stays in Editor's forwarders; `LastSelectedRoom` moved
   into the service with M. The trigger of "removed object deselected" was the legacy removal event in the internal
   handler, which called `Forget`; with M it is `SelectionRepair`, a recipient of the object message that J sends.
4. H, configuration (76 files, mostly reads); its reactions (1259-1299) become recipients in their own slices. Before
   D, which persists the last tool into the configuration. Done: the readers use `ISettings` and the configuration
   object is gone (section 1, row H).
5. D, mode, tool, action, `HighlightedSplit`: coupled to A, H and lighting; do it after them. Done: `IModeService`
   (section 1, row D) is app-wide, and the reactions of the internal handler (clear the message, discard the sectors,
   restore and remember the tool, end the highlight) run in it before it sends its message, so the legacy views still
   hear the switch after them.
6. E + F, camera/view and shell requests: one-way requests to Panel3D and the main window; request services
   (`ICameraRequests`, shell-owned `IShellCommands`), not bus messages. Done: the view and the window attach
   themselves to the request services (`CameraRequests`, `ShellCommands`; a request with none attached does nothing),
   the state is `IViewportService` and `ISectorColoring` (section 1, rows E and F). A request through the editor still
   raises its legacy event, for the subscribers that remain: the 3D view acts first and the flyby timeline hears the
   preview event after it, as before; the window acts after the legacy event of a shell request, as it was the last
   subscriber. Callers of the preview request stay on the editor while the timeline listens to its legacy event.
7. I, undo: `EditorUndoManager` takes Editor and is used by 26 files; move it after the state it restores. Done: the
   history is a service of the level session (section 1, row I) and ends with it, which also drops what an open
   command run collected; the steps restore through the selection service, so its messages reach the views. The apply
   of level settings comes through the level document (step 8), the pause of the 3D view through `IShellCommands`
   (its message before the window), the lighting of the rooms through the lighting of the session (K), and the steps
   announce what they changed on the level document. The history of a new level is announced after the picks (`UndoHistoryHandover`), where the clear
   of the old history was heard. The callers
   keep the forwarders (`UndoManager`, `BeginResourceChange`, `UpdateLevelSettingsWithUndo`). `AddTombEditorState`
   registers the history with the rest of the state, for the program and for the editor's own small container.
8. J + K + L in parts: document and unsaved flag, room/object change messages (replacing the marker interfaces),
   lighting, statistics, autosave, watchers. Then delete Editor, `Editor.Instance`, `EditorAccessor`, the legacy
   events and `TombEditor.Services`, and rewire the composition from the services and the session host. Done for the
   level document (section 1, row J): every replace of the level goes through `ILevelOpener`, which ends the action,
   opens the session (what differs from the old one is announced then), sends `LevelOpenedMessage`
   after the old session ended, announces the room, the room list, the camera, the resource lists
   and the file name, in that order, and marks the new document saved last, so the `NewLevel` golden keeps its order.
   The apply of level settings announces what changed before the document marks
   the level and sends the replaced settings last; the objects that the apply changed are announced right after the
   apply instead of during it. The watcher of the level files is a service of the session and ends with it. The undo
   history takes the document and pauses the 3D view through `IShellCommands`. Done for L (section 1, row L): the statistics are a
   service of the level session that counts from a snapshot taken on the UI thread, so a count of an old level is
   dropped with its session and what a compile made ends with its level, as the reset of the `Level` setter did; the
   autosave is app-wide, as it saves the level that is current when it fires. Done for the change notices (section 1,
   row J): each `*Change` of the editor is a message that the document of the session announces; the document marks
   the level first, then the message reaches the services of the session on its channel (the statistics ask for a
   count, the watcher of the level files follows a new list), then every other recipient, so
   the views hear it after the mark and the count, as
   before. The marker interfaces are gone. The
   autosave starts its timer on `UnsavedChangesChangedMessage` and reads the flag from the document of the current
   session; the program starts it once the first level is open. The callers keep the forwarders. Done for K (section 1,
   row K): the lighting of the rooms is a service of the level session that the undo history takes by constructor; the
   editor forwards its three members for the callers that still reach it (the classes of the areas, the command groups over
   `EditorAccessor`, the dialogs and the ambient light editor). The rooms that wait for the lighting mode are lit
   before the views hear the mode, and the preview quality is followed after the views heard the settings.
9. M, the events. Done (section 1, row M, and section 2): there is no hub between the messages and the subscribers any more. The
   reactions of the internal handler moved into the services that own the state, each before the views as before:
   `SelectionRepair` (a service of the session) hears the room list and the removal of an object on the channel of the
   session, repairs the selected rooms (the camera frames the new selected room through `ICameraRequests`, whose
   `CameraResetMessage` is the `ResetCameraEvent` that the goldens record), and forgets a removed
   object in the selection and then in the bookmark, in one method; the mode service and the statistics hear
   `SettingsAppliedMessage`, and the statistics are handed a compile. The room selected before and the write of `LastSelectedRoom` moved
   into the selection service. Editor holds no state: its fields are the
   services it was given (the settings, the thread, the session host, the opener, the messenger, the
   notifications, the modes, the viewport, the camera and shell requests, the coloring) and the services of the session
   it took (the document, the watcher of the files, the selection, the picks, the undo history, the statistics, the
   lighting). Left: the list below.

What is left in Editor, and why it is there still:
- **The subscribers of the legacy events**, 41 files (Panel3D, the 2D map, the panels, the main window, the command states). They move
  to the messages one file at a time: a view registers where its `+=` stood, which keeps its place among the others (section 2). The
  start of the window and the flight of the camera have no message; the views read their first state when they are attached instead.
- **The classes of the events** (`Editor.<Name>Event`) go with their last subscriber. They are not moved to files of their own before, as
  that would touch every subscriber twice.
- **The forwarders** (`Editor.Forwarding.cs`) go with their last callers. Each has one; only tests read `HiddenSelection`.
- **`SelectRoom`, `SelectRooms`, `SelectRoomsAndResetCamera` and `ShowObject`** forward to `RoomNavigation`
  (`TombEditor.Core/Navigation`, a service of the session), which joins the selection, a setting and the camera.
- **`Service<T>()`**, the way from the editor to a service of the open level, for the callers that hold the editor (section 3). It
  goes with them.
- **`GetFirstWadObject`** forwards to an extension of `IPickService`, and **`IsSelectedRoomEvent`** is a question of a few views about an
  event, which goes with these views. The search for the room of the camera needs no editor and is `RoomAtPosition` in TombEditor.Core.
- **The walls of the first room** in the constructor (the option of a grid in new rooms) are the same step as in
  `LevelFileServices.CreateLevel`; it can go when the program opens its first level through that service.
- **The singleton** (N), with about 80 uses of `Editor.Instance`.

Risks:
- Threading: statistics read `SelectedRoom` off the UI thread (~1500); done: a request counts the objects and
  reads the geometry on the UI thread, and only the meshes, which no edit changes, are counted on the pool; setters
  stay UI-only.
- Order and re-entrancy: with the bus the internal handler no longer runs first; move dependent reactions into
  services first. With the atomic selection state, handlers of the legacy room event see the sectors already cleared
  (they used to see the old ones); Panel3D and the status bar were checked (section 3).
- Undo: restore through services so messages are sent; history dies with the session.
- Initialization: the container exists before Editor; moved services must not need Editor at construction. The
  Editor ctor sets `Level`, so the session host must exist first. Batch mode and a second instance build the container
  but never open a session: keep registrations lazy.
- Echo between hubs; legacy subscribers that cache selection in fields; stale session references kept by app-wide
  code (review every field of a session type in an app-wide class).
- Scale: Panel3D holds most uses; migrate them per file.

Checklist for moving one slice:
1. Only this slice (AGENTS.md: do not move unrelated slices). List its members, setter side effects, internal-handler
   reactions, undo instances and readers (tables above).
2. Decide app-wide or session-scoped (section 4). Write the interface, immutable state and messages in
   `TombEditor.Core/<Slice>/`; no WPF, no Editor, no locator. Move side effects that others rely on into the service.
3. Unit-test it in `Tests/TombEditor.Core.Tests/<Slice>/` on Linux, with a real messenger and scope validation.
4. Register it (TryAdd, right lifetime) in `AddLevelSessionServices` or the slice of `AddTombEditor` it belongs to.
5. Make Editor forward (members, a line in `EditorEventTranslations` for its message); remove the fields. Add a parity test in TombEditor.Tests.
6. Migrate the call sites the change touches (all of them if few); no new `Editor.Instance` or Editor accessors.
7. Comments state behaviour, not plans (RepositoryHygieneTests). Build the solution and run both test projects.
8. Delete a forwarder in a later change once its last caller moved.

## 6. Rule for new code (paste into agent instructions)

New code never reads or writes editor state through `Editor`, `Editor.Instance` or a new `EditorAccessor` use when a
service for that state exists: it takes the service by constructor injection (inside the level session scope for
per-level state; an app-wide class takes `ICurrent<T>` and reads it for each piece of work) and listens to its typed
messages on the injected `IMessenger`. If the state has not moved yet and the change reworks it, move that slice
first, following the checklist, and leave `Editor` forwarding. If the change only reads it, use the narrowest existing
seam (`ISelection`, `IEditorMode`, ... through the existing `EditorAccessor`, read at call time) in one place, and to
hear a change, add the slice's future typed message to Editor's forwarding table instead of subscribing to
`EditorEventRaised`. Add no other state, events, members or `Editor.Instance` uses to Editor, and send no commands or
queries on the bus.
